using Faturas.Shared;
using Microsoft.JSInterop;

namespace Faturas.Web.Services;

/// <summary>
/// Guarda o login (token, nome e tipo do usuário) no sessionStorage do navegador:
/// some quando você fecha a aba, o que é mais seguro que o localStorage.
/// Para o admin, guarda também DE QUEM são os dados que ele está vendo.
/// </summary>
public class Sessao(IJSRuntime js)
{
    private const string Chave = "faturas.token";
    private LoginResponse? _login;
    private bool _carregado;

    /// <summary>Login ou logout.</summary>
    public event Action? Mudou;
    /// <summary>O admin trocou o usuário que está vendo.</summary>
    public event Action? VisaoMudou;

    public string? Token => _login is { } l && l.ExpiraEm > DateTimeOffset.UtcNow ? l.Token : null;
    public bool Logado => Token is not null;
    public string Nome => _login?.Nome ?? "";
    public int UsuarioId => _login?.UsuarioId ?? 0;
    public bool EhAdmin => _login?.Papel == Papeis.Admin;

    /// <summary>Usuário cujos dados estão na tela (null = os meus).</summary>
    public UsuarioDto? Vendo { get; private set; }
    public bool VendoOutro => Vendo is not null && Vendo.Id != UsuarioId;

    public async Task CarregarAsync()
    {
        if (_carregado) return;
        _carregado = true;
        var salvo = await js.InvokeAsync<string?>("sessionStorage.getItem", Chave);
        if (salvo is not null)
            _login = System.Text.Json.JsonSerializer.Deserialize<LoginResponse>(salvo);
    }

    public async Task EntrarAsync(LoginResponse login)
    {
        _login = login;
        Vendo = null;
        await js.InvokeVoidAsync("sessionStorage.setItem", Chave, System.Text.Json.JsonSerializer.Serialize(login));
        Mudou?.Invoke();
    }

    public async Task SairAsync()
    {
        _login = null;
        Vendo = null;
        await js.InvokeVoidAsync("sessionStorage.removeItem", Chave);
        Mudou?.Invoke();
    }

    /// <summary>Só o admin usa: escolhe de quem ver os dados (null = voltar para os meus).</summary>
    public void Ver(UsuarioDto? usuario)
    {
        if (!EhAdmin) return;
        Vendo = usuario is null || usuario.Id == UsuarioId ? null : usuario;
        VisaoMudou?.Invoke();
    }
}
