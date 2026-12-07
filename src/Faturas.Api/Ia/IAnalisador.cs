using Faturas.Shared;

namespace Faturas.Api.Ia;

/// <summary>Resultado de uma análise: transações já com categoria + dicas de economia.</summary>
public record Analise(IReadOnlyList<Transacao> Transacoes, IReadOnlyList<string> Sugestoes, string Fonte);

/// <summary>
/// Interface: define "o que" um analisador faz, sem dizer "como".
/// Temos duas implementações: por regras (sem IA) e com o Gemini.
/// </summary>
public interface IAnalisador
{
    Task<Analise> AnalisarAsync(IReadOnlyList<Transacao> transacoes, CancellationToken ct = default);
}

public static class Categorias
{
    public static readonly string[] Todas =
    [
        "Alimentação", "Mercado", "Transporte", "Moradia", "Saúde", "Educação",
        "Lazer", "Assinaturas", "Compras", "Viagem", "Serviços", "Outros"
    ];
}
