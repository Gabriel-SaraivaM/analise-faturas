using Faturas.Api.Dados;
using Faturas.Shared;
using Microsoft.EntityFrameworkCore;

namespace Faturas.Api.Endpoints;

/// <summary>Receitas e gastos fixos usam o mesmo código; só muda o "tipo".</summary>
public static class LancamentosEndpoints
{
    public static void MapearLancamentos(this IEndpointRouteBuilder app)
    {
        Mapear(app, "/api/receitas", TipoLancamento.Receita);
        Mapear(app, "/api/gastos-fixos", TipoLancamento.GastoFixo);
    }

    private static void Mapear(IEndpointRouteBuilder app, string rota, TipoLancamento tipo)
    {
        var grupo = app.MapGroup(rota).RequireAuthorization();

        grupo.MapGet("/", async (string mes, BancoContexto db) =>
            (await db.Lancamentos.Where(l => l.Tipo == tipo && l.Mes == mes).ToListAsync())
                .OrderByDescending(l => l.Valor).Select(l => l.ParaDto()));

        grupo.MapPost("/", async (LancamentoNovo novo, BancoContexto db) =>
        {
            if (Validar(novo) is { } erro) return Results.BadRequest(erro);
            var l = new Lancamento { Tipo = tipo };
            Preencher(l, novo);
            db.Lancamentos.Add(l);
            await db.SaveChangesAsync();
            return Results.Ok(l.ParaDto());
        });

        grupo.MapPut("/{id:int}", async (int id, LancamentoNovo novo, BancoContexto db) =>
        {
            if (Validar(novo) is { } erro) return Results.BadRequest(erro);
            var l = await db.Lancamentos.FirstOrDefaultAsync(x => x.Id == id && x.Tipo == tipo);
            if (l is null) return Results.NotFound();
            Preencher(l, novo);
            await db.SaveChangesAsync();
            return Results.Ok(l.ParaDto());
        });

        // Marca/desmarca "já paguei" sem precisar mandar o resto dos dados.
        grupo.MapPatch("/{id:int}/pago", async (int id, bool valor, BancoContexto db) =>
        {
            var l = await db.Lancamentos.FirstOrDefaultAsync(x => x.Id == id && x.Tipo == tipo);
            if (l is null) return Results.NotFound();
            l.Pago = valor;
            await db.SaveChangesAsync();
            return Results.Ok(l.ParaDto());
        });

        grupo.MapDelete("/{id:int}", async (int id, BancoContexto db) =>
            await db.Lancamentos.Where(x => x.Id == id && x.Tipo == tipo).ExecuteDeleteAsync() > 0
                ? Results.NoContent() : Results.NotFound());

        // Copia os lançamentos de um mês para outro (ex.: aluguel e salário se repetem todo mês).
        grupo.MapPost("/copiar", async (string de, string para, BancoContexto db) =>
        {
            if (!Comum.MesValido(de) || !Comum.MesValido(para)) return Results.BadRequest("Mês inválido.");
            var origem = await db.Lancamentos.Where(l => l.Tipo == tipo && l.Mes == de).ToListAsync();
            var copias = origem.Select(l => new Lancamento
            {
                Tipo = tipo, Mes = para, Descricao = l.Descricao, Valor = l.Valor, Categoria = l.Categoria,
                Pago = false // no mês novo ainda não foi pago
            }).ToList();
            db.Lancamentos.AddRange(copias);
            await db.SaveChangesAsync();
            return Results.Ok(copias.Select(c => c.ParaDto()));
        });
    }

    private static string? Validar(LancamentoNovo n) =>
        !Comum.MesValido(n.Mes) ? "Mês inválido."
        : string.IsNullOrWhiteSpace(n.Descricao) ? "Informe a descrição."
        : n.Valor <= 0 ? "O valor precisa ser maior que zero."
        : null;

    private static void Preencher(Lancamento l, LancamentoNovo n)
    {
        l.Mes = n.Mes;
        l.Descricao = n.Descricao.Trim();
        l.Valor = n.Valor;
        l.Categoria = string.IsNullOrWhiteSpace(n.Categoria) ? "Outros" : n.Categoria;
        l.Pago = n.Pago;
    }
}
