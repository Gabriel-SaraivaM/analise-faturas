using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using Faturas.Shared;

namespace Faturas.Api.Ia;

/// <summary>
/// Pede ao Gemini para categorizar as compras e sugerir economias.
/// Só enviamos descrição (anonimizada) e valor, nunca nome, cartão ou datas.
/// Se a chamada falhar, cai no analisador por regras.
/// </summary>
public class AnalisadorGemini(GeminiCliente gemini, AnalisadorPorRegras planoB, ILogger<AnalisadorGemini> log)
    : IAnalisador
{
    public async Task<Analise> AnalisarAsync(IReadOnlyList<Transacao> transacoes, CancellationToken ct = default)
    {
        if (!gemini.Configurado || transacoes.Count == 0)
            return await planoB.AnalisarAsync(transacoes, ct);

        try
        {
            var resposta = await PerguntarAsync(transacoes, ct);
            var categorizadas = transacoes
                .Select((t, i) => t with { Categoria = Validar(resposta.Categorias.GetValueOrDefault(i)) })
                .ToList();
            var sugestoes = resposta.Sugestoes.Count > 0 ? resposta.Sugestoes : AnalisadorPorRegras.GerarSugestoes(categorizadas);
            return new Analise(categorizadas, sugestoes, "IA");
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or TaskCanceledException or InvalidOperationException)
        {
            log.LogWarning(ex, "Falha ao chamar o Gemini; usando regras.");
            return await planoB.AnalisarAsync(transacoes, ct);
        }
    }

    private async Task<RespostaIa> PerguntarAsync(IReadOnlyList<Transacao> transacoes, CancellationToken ct)
    {
        var itens = transacoes.Select((t, i) => new
        {
            i,
            d = Anonimizador.Limpar(t.Descricao),
            v = t.Valor.ToString(CultureInfo.InvariantCulture)
        });

        var prompt = $$"""
            Você é um assistente de finanças pessoais no Brasil.
            Abaixo estão compras de uma fatura de cartão (i = índice, d = descrição, v = valor em reais; negativos são estornos/pagamentos).
            1) Classifique cada compra em UMA destas categorias: {{string.Join(", ", Categorias.Todas)}}.
            2) Escreva de 3 a 5 sugestões curtas e práticas, em português, de onde dá para economizar, citando valores.
            Responda SOMENTE com JSON no formato:
            {"categorias":[{"i":0,"c":"Mercado"}],"sugestoes":["..."]}

            Compras:
            {{JsonSerializer.Serialize(itens)}}
            """;

        var texto = await gemini.GerarJsonAsync(prompt, ct);
        return LerResposta(texto);
    }

    /// <summary>Converte o JSON devolvido pela IA. Público para poder ser testado.</summary>
    public static RespostaIa LerResposta(string texto)
    {
        var bruto = JsonSerializer.Deserialize<RespostaBruta>(texto, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
            ?? throw new InvalidOperationException("JSON inválido da IA.");
        var mapa = new Dictionary<int, string>();
        foreach (var item in bruto.Categorias ?? []) mapa[item.I] = item.C ?? "Outros";
        return new RespostaIa(mapa, bruto.Sugestoes ?? []);
    }

    private static string Validar(string? categoria) =>
        Categorias.Todas.FirstOrDefault(c => string.Equals(c, categoria, StringComparison.OrdinalIgnoreCase)) ?? "Outros";

    public record RespostaIa(Dictionary<int, string> Categorias, List<string> Sugestoes);

    private record RespostaBruta(
        [property: JsonPropertyName("categorias")] List<ItemBruto>? Categorias,
        [property: JsonPropertyName("sugestoes")] List<string>? Sugestoes);

    private record ItemBruto(
        [property: JsonPropertyName("i")] int I,
        [property: JsonPropertyName("c")] string? C);
}
