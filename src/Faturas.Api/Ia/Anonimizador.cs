using System.Text.RegularExpressions;

namespace Faturas.Api.Ia;

/// <summary>
/// Limpa a descrição antes de mandar para a IA: remove sequências longas de números
/// (cartão, CPF, códigos de autorização) e e-mails. Só vai "nome da loja + valor".
/// </summary>
public static partial class Anonimizador
{
    [GeneratedRegex(@"\d[\d.\-/ ]{3,}\d")]
    private static partial Regex NumerosLongos();

    [GeneratedRegex(@"\S+@\S+")]
    private static partial Regex Emails();

    public static string Limpar(string descricao)
    {
        var texto = Emails().Replace(descricao, "");
        texto = NumerosLongos().Replace(texto, "");
        return Regex.Replace(texto, @"\s+", " ").Trim();
    }
}
