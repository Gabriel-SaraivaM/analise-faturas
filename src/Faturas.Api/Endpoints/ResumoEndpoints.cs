using System.Globalization;
using Faturas.Api.Dados;
using Faturas.Api.Faturas;
using Faturas.Api.Ia;
using Faturas.Shared;
using Microsoft.EntityFrameworkCore;

namespace Faturas.Api.Endpoints;

public static class ResumoEndpoints
{
    public static void MapearResumo(this IEndpointRouteBuilder app)
    {
        var grupo = app.MapGroup("/api").RequireAuthorization();

        grupo.MapGet("/resumo/{mes}", async (string mes, BancoContexto db) =>
            Comum.MesValido(mes) ? Results.Ok(await MontarAsync(mes, db)) : Results.BadRequest("Mês inválido."));

        // Meses que têm algum dado, para o seletor do site.
        grupo.MapGet("/meses", async (BancoContexto db) =>
        {
            var meses = await db.Faturas.Select(f => f.Mes)
                .Union(db.Lancamentos.Select(l => l.Mes))
                .ToListAsync();
            return meses.Distinct().OrderDescending();
        });
    }

    public static async Task<ResumoMes> MontarAsync(string mes, BancoContexto db)
    {
        // Os dados de um mês são poucos: carregamos tudo e somamos em memória (funciona igual no SQLite e no Postgres).
        var faturas = await db.Faturas.Include(f => f.Compras).Where(f => f.Mes == mes).ToListAsync();
        var lancamentos = await db.Lancamentos.Where(l => l.Mes == mes).ToListAsync();

        var compras = faturas.SelectMany(f => f.Compras).ToList();
        var receitas = lancamentos.Where(l => l.Tipo == TipoLancamento.Receita).Sum(l => l.Valor);
        var fixos = lancamentos.Where(l => l.Tipo == TipoLancamento.GastoFixo).ToList();

        var totalFaturas = compras.Where(c => c.Valor > 0).Sum(c => c.Valor);
        var totalFixos = fixos.Sum(f => f.Valor);
        var fixosPagos = fixos.Where(f => f.Pago).Sum(f => f.Valor);

        // Uma linha por banco: faturas com o mesmo nome de banco se somam.
        var bancos = faturas
            .GroupBy(Comum.NomeBanco, StringComparer.OrdinalIgnoreCase)
            .Select(g => new ResumoBanco(
                g.Key,
                g.SelectMany(f => f.Compras).Where(c => c.Valor > 0).Sum(c => c.Valor),
                g.Count(),
                g.Sum(f => f.Compras.Count)))
            .OrderByDescending(b => b.Total)
            .ToList();
        var saldo = receitas - totalFaturas - totalFixos;

        // O gráfico junta compras do cartão e gastos fixos.
        var tudo = compras.Select(c => new Transacao(c.Data, c.Descricao, c.Valor, c.Categoria))
            .Concat(fixos.Select(f => new Transacao(DateOnly.MinValue, f.Descricao, f.Valor, f.Categoria)))
            .ToList();

        var sugestoes = AnalisadorPorRegras.GerarSugestoes(tudo).ToList();
        var br = CultureInfo.GetCultureInfo("pt-BR");
        if (receitas > 0 && saldo < 0)
            sugestoes.Insert(0, $"Atenção: os gastos passaram as receitas em {(-saldo).ToString("C", br)} neste mês.");
        else if (receitas > 0)
            sugestoes.Insert(0, $"Sobraram {saldo.ToString("C", br)} ({Math.Round(saldo / receitas * 100)}% das receitas). Que tal separar uma parte para a reserva?");

        return new ResumoMes(mes, receitas, totalFaturas, totalFixos, fixosPagos, totalFixos - fixosPagos, saldo,
            bancos, Resumo.PorCategoria(tudo), sugestoes,
            faturas.OrderBy(f => f.ImportadaEm).Select(f => f.ParaDto()).ToList());
    }
}
