namespace Faturas.Api.Auth;

/// <summary>
/// Valores lidos da seção "Auth" da configuração.
/// No Render eles viram variáveis de ambiente: Auth__Usuario, Auth__SenhaHash, Auth__JwtChave.
/// </summary>
public class AuthOptions
{
    public string Usuario { get; set; } = "";
    public string SenhaHash { get; set; } = "";
    /// <summary>Chave secreta para assinar o token. Pelo menos 32 caracteres aleatórios.</summary>
    public string JwtChave { get; set; } = "";
    public int TokenHoras { get; set; } = 8;
    /// <summary>true = sobrescreve a senha do admin com Auth__SenhaHash ao subir (para quando você esquecer a senha).</summary>
    public bool RedefinirSenhaAdmin { get; set; }
}
