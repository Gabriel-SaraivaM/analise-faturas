using Faturas.Shared;

namespace Faturas.Api.Faturas;

public static class Resumo
{
    /// <summary>Soma os gastos por categoria. Valores negativos (pagamentos e estornos) ficam de fora.</summary>
    public static IReadOnlyList<ResumoCategoria> PorCategoria(IEnumerable<Transacao> transacoes)
    {
        var gastos = transacoes.Where(t => t.Valor > 0).ToList();
        var total = gastos.Sum(t => t.Valor);
        if (total == 0) return [];

        return gastos
            .GroupBy(t => t.Categoria)
            .Select(g => new ResumoCategoria(
                g.Key,
                g.Sum(t => t.Valor),
                Math.Round(g.Sum(t => t.Valor) / total * 100, 1),
                g.Count()))
            .OrderByDescending(r => r.Total)
            .ToList();
    }
}
