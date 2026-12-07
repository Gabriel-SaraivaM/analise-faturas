using Faturas.Shared;
using Microsoft.JSInterop;

namespace Faturas.Web.Services;

/// <summary>
/// Guarda o token de login. Fica no sessionStorage do navegador:
/// some quando você fecha a aba, o que é mais seguro que o localStorage.
/// </summary>
public class Sessao(IJSRuntime js)
{
    private const string Chave = "faturas.token";
    private LoginResponse? _login;
    private bool _carregado;

    public event Action? Mudou;

    public string? Token => _login is { } l && l.ExpiraEm > DateTimeOffset.UtcNow ? l.Token : null;
    public bool Logado => Token is not null;

    /// <summary>Lê o token salvo (se houver) na primeira vez que a página abre.</summary>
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
        await js.InvokeVoidAsync("sessionStorage.setItem", Chave, System.Text.Json.JsonSerializer.Serialize(login));
        Mudou?.Invoke();
    }

    public async Task SairAsync()
    {
        _login = null;
        await js.InvokeVoidAsync("sessionStorage.removeItem", Chave);
        Mudou?.Invoke();
    }
}
