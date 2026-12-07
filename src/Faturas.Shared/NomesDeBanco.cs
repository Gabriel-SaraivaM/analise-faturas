namespace Faturas.Shared;

/// <summary>Usado pelo site (para sugerir o nome ao importar) e pela API. Tenta descobrir o banco pelo nome do arquivo (ex.: "Nubank_2026-11.csv" -> "Nubank").</summary>
public static class NomesDeBanco
{
    private static readonly (string Trecho, string Nome)[] Conhecidos =
    [
        ("nubank", "Nubank"), ("itau", "Itaú"), ("itaú", "Itaú"), ("bradesco", "Bradesco"),
        ("santander", "Santander"), ("inter", "Inter"), ("c6", "C6 Bank"), ("caixa", "Caixa"),
        ("bb", "Banco do Brasil"), ("brasil", "Banco do Brasil"), ("xp", "XP"), ("btg", "BTG"),
        ("picpay", "PicPay"), ("mercadopago", "Mercado Pago"), ("mercado pago", "Mercado Pago"),
        ("neon", "Neon"), ("next", "Next"), ("sicoob", "Sicoob"), ("sicredi", "Sicredi"), ("porto", "Porto"),
    ];

    public static string Adivinhar(string nomeArquivo)
    {
        var nome = Path.GetFileNameWithoutExtension(nomeArquivo);
        var minusculo = nome.ToLowerInvariant();
        foreach (var (trecho, banco) in Conhecidos)
        {
            // "bb", "c6", "xp" são curtos: exigimos que apareçam como palavra separada.
            var curto = trecho.Length <= 3;
            var partes = minusculo.Split([' ', '_', '-', '.'], StringSplitOptions.RemoveEmptyEntries);
            if (curto ? partes.Contains(trecho) : minusculo.Contains(trecho))
                return banco;
        }
        return nome;
    }
}
