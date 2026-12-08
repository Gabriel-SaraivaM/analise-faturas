using Faturas.Api.Dados;
using Faturas.Api.Faturas;
using Faturas.Api.Ia;
using Faturas.Shared;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Faturas.Api.Endpoints;

public static class FaturasEndpoints
{
    private const long TamanhoMaximo = 2 * 1024 * 1024; // 2 MB por arquivo

    public static void MapearFaturas(this IEndpointRouteBuilder app)
    {
        var grupo = app.MapGroup("/api").RequireAuthorization();

        // Importa um ou vários CSVs para o mesmo mês. Os valores se somam no resumo.
        grupo.MapPost("/faturas/importar", ImportarAsync).DisableAntiforgery();

        grupo.MapGet("/faturas", async (string mes, BancoContexto db) =>
            (await db.Faturas.Include(f => f.Compras).Where(f => f.Mes == mes).ToListAsync())
                .OrderBy(f => f.ImportadaEm).Select(f => f.ParaDto()));

        // Renomear a fatura para o nome do banco (ex.: "Nubank").
        grupo.MapPatch("/faturas/{id:int}", async (int id, FaturaAlteracao alteracao, BancoContexto db) =>
        {
            if (string.IsNullOrWhiteSpace(alteracao.Banco)) return Results.BadRequest("Informe o nome do banco.");
            var fatura = await db.Faturas.Include(f => f.Compras).FirstOrDefaultAsync(f => f.Id == id);
            if (fatura is null) return Results.NotFound();
            fatura.Banco = alteracao.Banco.Trim();
            await db.SaveChangesAsync();
            return Results.Ok(fatura.ParaDto());
        });

        grupo.MapDelete("/faturas/{id:int}", async (int id, BancoContexto db) =>
            await db.Faturas.Where(f => f.Id == id).ExecuteDeleteAsync() > 0 ? Results.NoContent() : Results.NotFound());

        grupo.MapGet("/compras", async (string mes, BancoContexto db) =>
            (await db.Compras.Where(c => c.Fatura!.Mes == mes).ToListAsync())
                .OrderByDescending(c => c.Valor).Select(c => c.ParaDto()));

        grupo.MapPatch("/compras/{id:int}", AlterarCompraAsync);

        grupo.MapGet("/categorias", () => Categorias.Todas);
    }

    private static async Task<IResult> ImportarAsync(
        [FromForm] string mes, IFormFileCollection arquivos, HttpRequest requisicao,
        BancoContexto db, IAnalisador analisador, TimeProvider relogio, CancellationToken ct)
    {
        if (!Comum.MesValido(mes)) return Results.BadRequest("Mês inválido. Use o formato 2026-11.");
        if (arquivos.Count == 0) return Results.BadRequest("Envie pelo menos um arquivo CSV.");

        // Um campo "bancos" para cada arquivo, na mesma ordem (o formulário já foi lido acima).
        var bancos = requisicao.Form["bancos"].ToArray();
        var regras = await db.Regras.ToDictionaryAsync(r => r.Chave, ct);
        var faturas = new List<Fatura>();
        var erros = new List<string>();
        var fonte = "Regras";

        for (var n = 0; n < arquivos.Count; n++)
        {
            var arquivo = arquivos[n];
            // "bancos" vem na mesma ordem dos arquivos. Sem nome, usamos um palpite pelo nome do arquivo.
            var banco = n < bancos.Length && !string.IsNullOrWhiteSpace(bancos[n])
                ? bancos[n].Trim()
                : NomesDeBanco.Adivinhar(arquivo.FileName);

            if (arquivo.Length is 0 or > TamanhoMaximo)
            {
                erros.Add($"{arquivo.FileName}: arquivo vazio ou maior que 2 MB.");
                continue;
            }

            using var leitor = new StreamReader(arquivo.OpenReadStream());
            var transacoes = LeitorCsv.Ler(await leitor.ReadToEndAsync(ct));
            if (transacoes.Count == 0)
            {
                erros.Add($"{arquivo.FileName}: não encontrei compras (colunas esperadas: data, descrição, valor).");
                continue;
            }

            var analise = await analisador.AnalisarAsync(transacoes, ct);
            if (analise.Fonte == "IA") fonte = "IA";

            var fatura = new Fatura { Mes = mes, Banco = banco, NomeArquivo = arquivo.FileName, ImportadaEm = relogio.GetUtcNow() };
            foreach (var t in analise.Transacoes)
            {
                var compra = new Compra
                {
                    Data = t.Data, DescricaoOriginal = t.Descricao, Descricao = t.Descricao,
                    Valor = t.Valor, Categoria = t.Categoria
                };
                // Suas regras têm prioridade sobre a IA.
                if (regras.TryGetValue(RegraUsuario.Normalizar(t.Descricao), out var regra))
                {
                    compra.Descricao = regra.Descricao ?? compra.Descricao;
                    compra.Categoria = regra.Categoria ?? compra.Categoria;
                }
                fatura.Compras.Add(compra);
            }
            faturas.Add(fatura);
        }

        db.Faturas.AddRange(faturas);
        await db.SaveChangesAsync(ct);

        return Results.Ok(new ImportacaoResultado(
            faturas.Select(f => f.ParaDto()).ToList(), faturas.Sum(f => f.Compras.Count), fonte, erros));
    }

    private static async Task<IResult> AlterarCompraAsync(int id, CompraAlteracao alteracao, BancoContexto db)
    {
        var compra = await db.Compras.FirstOrDefaultAsync(c => c.Id == id);
        if (compra is null) return Results.NotFound();

        var descricao = string.IsNullOrWhiteSpace(alteracao.Descricao) ? null : alteracao.Descricao.Trim();
        var categoria = alteracao.Categoria;
        if (categoria is not null && !Categorias.Todas.Contains(categoria))
            return Results.BadRequest("Categoria inválida.");

        if (alteracao.LembrarRegra)
        {
            // Guarda a regra e aplica em todas as compras com a mesma descrição original.
            var chave = RegraUsuario.Normalizar(compra.DescricaoOriginal);
            var regra = await db.Regras.FirstOrDefaultAsync(r => r.Chave == chave);
            if (regra is null) db.Regras.Add(regra = new RegraUsuario { Chave = chave });
            regra.Descricao = descricao ?? regra.Descricao;
            regra.Categoria = categoria ?? regra.Categoria;

            var iguais = (await db.Compras.ToListAsync())
                .Where(c => RegraUsuario.Normalizar(c.DescricaoOriginal) == chave);
            foreach (var c in iguais)
            {
                c.Descricao = descricao ?? c.Descricao;
                c.Categoria = categoria ?? c.Categoria;
            }
        }
        else
        {
            compra.Descricao = descricao ?? compra.Descricao;
            compra.Categoria = categoria ?? compra.Categoria;
        }

        await db.SaveChangesAsync();
        return Results.Ok(compra.ParaDto());
    }
}
