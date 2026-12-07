namespace Faturas.Shared;

// "Contratos" são as classes que viajam entre o frontend (Blazor) e a API.
// Como os dois projetos referenciam este, o formato fica igual dos dois lados.
// "record" é um tipo imutável do C#, ótimo para transportar dados.

public record LoginRequest(string Usuario, string Senha);

public record LoginResponse(string Token, DateTimeOffset ExpiraEm);

/// <summary>Uma linha da fatura (uma compra).</summary>
public record Transacao(DateOnly Data, string Descricao, decimal Valor, string Categoria = "Outros");

/// <summary>Total gasto em uma categoria.</summary>
public record ResumoCategoria(string Categoria, decimal Total, decimal Percentual, int Quantidade);

/// <summary>Resultado completo que a API devolve para o site.</summary>
public record AnaliseResultado(
    decimal Total,
    IReadOnlyList<ResumoCategoria> Categorias,
    IReadOnlyList<Transacao> Transacoes,
    IReadOnlyList<string> Sugestoes,
    string Fonte); // "IA" ou "Regras" — mostra quem categorizou
