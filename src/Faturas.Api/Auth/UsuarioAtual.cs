using System.Security.Claims;
using Faturas.Shared;

namespace Faturas.Api.Auth;

/// <summary>
/// Diz de QUAL usuário são os dados desta requisição.
/// - Usuário comum: sempre ele mesmo.
/// - Admin: ele mesmo, ou outro usuário escolhido no topo do site (cabeçalho "X-Ver-Usuario").
/// O banco usa isso para filtrar tudo automaticamente (veja BancoContexto).
/// </summary>
public interface IUsuarioAtual
{
    int? Id { get; }          // dono dos dados que estamos vendo/alterando
    int? IdLogado { get; }    // quem fez login
    bool EhAdmin { get; }
}

public class UsuarioAtual(IHttpContextAccessor acessor) : IUsuarioAtual
{
    public const string CabecalhoVerUsuario = "X-Ver-Usuario";

    private ClaimsPrincipal? Usuario => acessor.HttpContext?.User;

    public int? IdLogado =>
        int.TryParse(Usuario?.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

    public bool EhAdmin => Usuario?.IsInRole(Papeis.Admin) == true;

    public int? Id
    {
        get
        {
            if (EhAdmin
                && acessor.HttpContext!.Request.Headers.TryGetValue(CabecalhoVerUsuario, out var valor)
                && int.TryParse(valor, out var outro))
                return outro;
            return IdLogado;
        }
    }
}
