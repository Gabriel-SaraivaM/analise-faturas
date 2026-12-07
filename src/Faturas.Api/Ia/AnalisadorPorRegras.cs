using System.Globalization;
using Faturas.Api.Faturas;
using Faturas.Shared;

namespace Faturas.Api.Ia;

/// <summary>
/// Categoriza por palavras-chave. Funciona sem IA e serve de plano B quando a IA falha.
/// Edite o dicionário abaixo para ensinar novas lojas ao site.
/// </summary>
public class AnalisadorPorRegras : IAnalisador
{
    private static readonly (string Categoria, string[] Palavras)[] PalavrasChave =
    [
        // A ordem importa: a primeira categoria que bater vence ("mercado livre" antes de "mercado").
        ("Assinaturas", ["netflix", "spotify", "amazon prime", "disney", "hbo", "max ", "youtube", "apple.com", "google one", "icloud", "chatgpt", "claude"]),
        ("Compras", ["amazon", "mercadolivre", "mercado livre", "shopee", "magalu", "americanas", "aliexpress", "shein", "renner", "zara"]),
        ("Alimentação", ["ifood", "rappi", "restaurante", "lanchonete", "padaria", "burger", "pizza", "mcdonald", "cafe", "café", "bar "]),
        ("Mercado", ["mercado", "supermercado", "carrefour", "assai", "atacadao", "pao de acucar", "hortifruti"]),
        ("Transporte", ["uber", "99app", "99 ", "posto", "shell", "ipiranga", "estacionamento", "sem parar", "metro", "combustivel"]),
        ("Moradia", ["aluguel", "condominio", "enel", "sabesp", "light", "copel", "cemig", "gas "]),
        ("Saúde", ["farmacia", "drogaria", "droga raia", "drogasil", "hospital", "clinica", "laboratorio", "smartfit", "academia"]),
        ("Educação", ["udemy", "alura", "curso", "escola", "faculdade", "livraria"]),
        ("Lazer", ["cinema", "ingresso", "show", "steam", "playstation", "xbox"]),
        ("Viagem", ["hotel", "airbnb", "booking", "latam", "gol ", "azul ", "decolar"]),
        ("Serviços", ["vivo", "claro", "tim ", "oi ", "internet", "seguro"]),
    ];

    public Task<Analise> AnalisarAsync(IReadOnlyList<Transacao> transacoes, CancellationToken ct = default)
    {
        var categorizadas = transacoes.Select(t => t with { Categoria = Categorizar(t.Descricao) }).ToList();
        return Task.FromResult(new Analise(categorizadas, GerarSugestoes(categorizadas), "Regras"));
    }

    public static string Categorizar(string descricao)
    {
        var texto = " " + RemoverAcentos(descricao.ToLowerInvariant()) + " ";
        foreach (var (categoria, palavras) in PalavrasChave)
        {
            if (palavras.Any(p => texto.Contains(RemoverAcentos(p))))
                return categoria;
        }
        return "Outros";
    }

    /// <summary>Dicas simples calculadas a partir dos totais.</summary>
    public static IReadOnlyList<string> GerarSugestoes(IReadOnlyList<Transacao> transacoes)
    {
        var dicas = new List<string>();
        var resumo = Resumo.PorCategoria(transacoes);
        var br = CultureInfo.GetCultureInfo("pt-BR");

        var maior = resumo.FirstOrDefault();
        if (maior is not null)
            dicas.Add($"Sua maior categoria é {maior.Categoria} ({maior.Percentual.ToString("0.#", br)}% do total, {maior.Total.ToString("C", br)}). Comece revisando por ela.");

        var assinaturas = resumo.FirstOrDefault(r => r.Categoria == "Assinaturas");
        if (assinaturas is not null)
            dicas.Add($"Você tem {assinaturas.Quantidade} cobrança(s) de assinatura somando {assinaturas.Total.ToString("C", br)}. Cancele as que não usou no último mês.");

        var delivery = transacoes.Where(t => t.Categoria == "Alimentação" && t.Valor > 0).ToList();
        if (delivery.Count >= 8)
            dicas.Add($"Foram {delivery.Count} gastos com alimentação fora de casa. Trocar alguns por refeições em casa pode render uma boa economia.");

        var pequenas = transacoes.Where(t => t.Valor is > 0 and < 30).ToList();
        if (pequenas.Count >= 10)
            dicas.Add($"{pequenas.Count} compras abaixo de R$ 30 somaram {pequenas.Sum(t => t.Valor).ToString("C", br)}. Gastos pequenos e frequentes pesam no fim do mês.");

        return dicas;
    }

    private static string RemoverAcentos(string texto) =>
        new(texto.Normalize(System.Text.NormalizationForm.FormD)
            .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            .ToArray());
}
