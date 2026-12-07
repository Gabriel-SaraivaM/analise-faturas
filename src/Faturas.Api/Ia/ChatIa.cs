using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using Faturas.Api.Dados;
using Faturas.Api.Endpoints;
using Faturas.Shared;
using Microsoft.EntityFrameworkCore;

namespace Faturas.Api.Ia;

/// <summary>
/// Chat sobre as finanças do mês. A IA recebe o resumo do mês e a lista de compras
/// (só descrição limpa, valor e categoria) e pode SUGERIR mudanças de nome ou categoria.
/// Nada é alterado sem você clicar em "Aplicar" no site.
/// </summary>
public class ChatIa(GeminiCliente gemini, BancoContexto db, ILogger<ChatIa> log)
{
    public async Task<ChatResposta> ConversarAsync(ChatRequest pedido, CancellationToken ct = default)
    {
        if (!gemini.Configurado)
            return new ChatResposta("A IA não está configurada. Adicione a variável Gemini__ChaveApi no Render.", []);

        var resumo = await ResumoEndpoints.MontarAsync(pedido.Mes, db);
        var compras = await db.Compras.Where(c => c.Fatura!.Mes == pedido.Mes).ToListAsync(ct);
        var lancamentos = await db.Lancamentos.Where(l => l.Mes == pedido.Mes).ToListAsync(ct);

        var contexto = new
        {
            mes = pedido.Mes,
            totais = new { resumo.TotalReceitas, resumo.TotalFaturas, resumo.TotalGastosFixos, resumo.Saldo },
            categorias = resumo.Categorias.Select(c => new { c.Categoria, c.Total, c.Percentual }),
            receitas = lancamentos.Where(l => l.Tipo == TipoLancamento.Receita).Select(l => new { d = Anonimizador.Limpar(l.Descricao), v = l.Valor }),
            gastosFixos = lancamentos.Where(l => l.Tipo == TipoLancamento.GastoFixo).Select(l => new { d = Anonimizador.Limpar(l.Descricao), v = l.Valor, c = l.Categoria }),
            compras = compras.Select(c => new { id = c.Id, d = Anonimizador.Limpar(c.Descricao), v = c.Valor, c = c.Categoria })
        };

        // Mantemos só as últimas mensagens para o pedido não ficar enorme.
        var historico = string.Join("\n", pedido.Historico.TakeLast(10)
            .Select(m => $"{(m.Papel == "ia" ? "Assistente" : "Usuário")}: {m.Texto}"));

        var prompt = $$"""
            Você é um assistente de finanças pessoais no Brasil, simpático e direto. Responda em português.
            Use apenas os dados abaixo (valores em reais). Se não souber, diga.
            Você pode SUGERIR alterações nas compras:
              - "categoria": mudar a categoria (use uma destas: {{string.Join(", ", Categorias.Todas)}})
              - "nome": dar um nome mais claro a uma compra com descrição genérica
            Só sugira ações quando o usuário pedir ou quando for claramente útil. Use o "id" da compra.
            Responda SOMENTE com JSON:
            {"resposta":"texto para o usuário","acoes":[{"tipo":"categoria","compraId":1,"novoValor":"Lazer","explicacao":"..."}]}

            Dados do mês:
            {{JsonSerializer.Serialize(contexto)}}

            Conversa até agora:
            {{historico}}

            Usuário: {{pedido.Mensagem}}
            """;

        try
        {
            var texto = await gemini.GerarJsonAsync(prompt, ct);
            var ids = compras.Select(c => c.Id).ToHashSet();
            return LerResposta(texto, ids);
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or TaskCanceledException or InvalidOperationException)
        {
            log.LogWarning(ex, "Falha no chat com o Gemini.");
            return new ChatResposta("Não consegui falar com a IA agora. Tente de novo em alguns segundos.", []);
        }
    }

    /// <summary>Lê o JSON da IA e descarta ações inválidas (id inexistente, categoria fora da lista).</summary>
    public static ChatResposta LerResposta(string texto, IReadOnlySet<int> idsValidos)
    {
        var bruto = JsonSerializer.Deserialize<RespostaBruta>(texto, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
                    ?? throw new JsonException("JSON vazio.");

        var acoes = (bruto.Acoes ?? [])
            .Where(a => idsValidos.Contains(a.CompraId) && !string.IsNullOrWhiteSpace(a.NovoValor))
            .Where(a => a.Tipo == "nome" || (a.Tipo == "categoria" && Categorias.Todas.Contains(a.NovoValor)))
            .Select(a => new AcaoSugerida(a.Tipo!, a.CompraId, a.NovoValor!.Trim(), a.Explicacao ?? ""))
            .ToList();

        return new ChatResposta(bruto.Resposta ?? "", acoes);
    }

    private record RespostaBruta(
        [property: JsonPropertyName("resposta")] string? Resposta,
        [property: JsonPropertyName("acoes")] List<AcaoBruta>? Acoes);

    private record AcaoBruta(
        [property: JsonPropertyName("tipo")] string? Tipo,
        [property: JsonPropertyName("compraId")] int CompraId,
        [property: JsonPropertyName("novoValor")] string? NovoValor,
        [property: JsonPropertyName("explicacao")] string? Explicacao);
}
