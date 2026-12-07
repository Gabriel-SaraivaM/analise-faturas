using Faturas.Api.Faturas;

namespace Faturas.Api.Tests;

public class LeitorCsvTests
{
    [Fact]
    public void Le_csv_brasileiro_com_ponto_e_virgula_e_cabecalho()
    {
        var csv = """
            Data;Descrição;Valor
            05/11/2026;IFOOD *Restaurante;R$ 45,90
            06/11/2026;"Loja; Centro";1.234,56
            07/11/2026;Pagamento recebido;-500,00
            """;

        var t = LeitorCsv.Ler(csv);

        Assert.Equal(3, t.Count);
        Assert.Equal(new DateOnly(2026, 11, 5), t[0].Data);
        Assert.Equal(45.90m, t[0].Valor);
        Assert.Equal("Loja; Centro", t[1].Descricao);
        Assert.Equal(1234.56m, t[1].Valor);
        Assert.Equal(-500m, t[2].Valor);
    }

    [Fact]
    public void Le_csv_com_virgula_e_data_iso()
    {
        var csv = "date,title,amount\n2026-11-05,Uber Trip,23.45\n2026-11-06,Netflix.com,55.9";

        var t = LeitorCsv.Ler(csv);

        Assert.Equal(2, t.Count);
        Assert.Equal("Uber Trip", t[0].Descricao);
        Assert.Equal(23.45m, t[0].Valor);
    }

    [Theory]
    [InlineData("1.234,56", 1234.56)]
    [InlineData("1,234.56", 1234.56)]
    [InlineData("R$ 10,00", 10.00)]
    [InlineData("-7,5", -7.5)]
    public void Le_valores_em_varios_formatos(string texto, double esperado)
    {
        Assert.True(LeitorCsv.TentarLerValor(texto, out var valor));
        Assert.Equal((decimal)esperado, valor);
    }
}
