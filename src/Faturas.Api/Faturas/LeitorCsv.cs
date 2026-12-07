using System.Globalization;
using System.Text;
using Faturas.Shared;

namespace Faturas.Api.Faturas;

/// <summary>
/// Lê a fatura exportada pelo banco em CSV.
/// Aceita separador ";" ou ",", com ou sem cabeçalho, e colunas na ordem: data, descrição, valor.
/// Aceita valores como "1.234,56", "R$ 10,00" ou "23.45" e datas como 05/01/2026 ou 2026-01-05.
/// </summary>
public static class LeitorCsv
{
    private static readonly string[] FormatosData = ["dd/MM/yyyy", "yyyy-MM-dd", "dd/MM/yy", "dd-MM-yyyy"];

    public static IReadOnlyList<Transacao> Ler(string conteudo)
    {
        var linhas = conteudo.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (linhas.Length == 0) return [];

        var separador = linhas[0].Count(c => c == ';') > 0 ? ';' : ',';
        var resultado = new List<Transacao>();

        foreach (var linha in linhas)
        {
            var colunas = DividirLinha(linha, separador);
            if (colunas.Count < 3) continue;

            // Linhas que não começam com uma data (ex.: o cabeçalho) são ignoradas.
            if (!TentarLerData(colunas[0], out var data)) continue;
            if (!TentarLerValor(colunas[^1], out var valor)) continue;

            // Tudo entre a data e o valor é a descrição (alguns bancos têm colunas extras).
            var descricao = string.Join(" ", colunas.Skip(1).Take(colunas.Count - 2)).Trim();
            resultado.Add(new Transacao(data, descricao, valor));
        }

        return resultado;
    }

    public static bool TentarLerData(string texto, out DateOnly data) =>
        DateOnly.TryParseExact(texto.Trim().Trim('"'), FormatosData, CultureInfo.InvariantCulture, DateTimeStyles.None, out data);

    public static bool TentarLerValor(string texto, out decimal valor)
    {
        var limpo = texto.Trim().Trim('"').Replace("R$", "").Replace(" ", "");
        var ultimaVirgula = limpo.LastIndexOf(',');
        var ultimoPonto = limpo.LastIndexOf('.');

        // O separador decimal é o que aparece por último: "1.234,56" -> vírgula; "1,234.56" -> ponto.
        if (ultimaVirgula > ultimoPonto)
            limpo = limpo.Replace(".", "").Replace(',', '.');
        else
            limpo = limpo.Replace(",", "");

        return decimal.TryParse(limpo, NumberStyles.Number, CultureInfo.InvariantCulture, out valor);
    }

    /// <summary>Divide a linha respeitando campos entre aspas (ex.: "Loja, Centro").</summary>
    private static List<string> DividirLinha(string linha, char separador)
    {
        var campos = new List<string>();
        var atual = new StringBuilder();
        var dentroDeAspas = false;

        foreach (var c in linha)
        {
            if (c == '"') dentroDeAspas = !dentroDeAspas;
            else if (c == separador && !dentroDeAspas)
            {
                campos.Add(atual.ToString());
                atual.Clear();
            }
            else atual.Append(c);
        }
        campos.Add(atual.ToString());
        return campos;
    }
}
