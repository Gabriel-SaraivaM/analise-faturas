using System.Text.RegularExpressions;
using Faturas.Api.Dados;
using Faturas.Shared;

namespace Faturas.Api.Endpoints;

public static partial class Comum
{
    [GeneratedRegex(@"^\d{4}-(0[1-9]|1[0-2])$")]
    private static partial Regex FormatoMes();

    /// <summary>Confere se o mês está no formato "2026-11".</summary>
    public static bool MesValido(string? mes) => mes is not null && FormatoMes().IsMatch(mes);

    /// <summary>Faturas antigas (sem banco) usam o nome do arquivo sem ".csv".</summary>
    public static string NomeBanco(Fatura f) =>
        string.IsNullOrWhiteSpace(f.Banco) ? Path.GetFileNameWithoutExtension(f.NomeArquivo) : f.Banco;

    // Conversões entidade (banco) -> DTO (o que vai para o site).
    public static CompraDto ParaDto(this Compra c) =>
        new(c.Id, c.FaturaId, c.Data, c.Descricao, c.DescricaoOriginal, c.Valor, c.Categoria);

    public static LancamentoDto ParaDto(this Lancamento l) => new(l.Id, l.Mes, l.Descricao, l.Valor, l.Categoria, l.Pago);

    public static FaturaDto ParaDto(this Fatura f) =>
        new(f.Id, f.Mes, NomeBanco(f), f.NomeArquivo, f.ImportadaEm, f.Compras.Count, f.Compras.Where(c => c.Valor > 0).Sum(c => c.Valor));
}
