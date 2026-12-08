using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Faturas.Shared;

namespace Faturas.Api.Tests;

/// <summary>Admin x usuário comum: cada um vê só o que é seu; o admin pode olhar os dados de outro.</summary>
public class UsuariosTests : IClassFixture<ApiTests.Fabrica>
{
    private readonly ApiTests.Fabrica _fabrica;
    private readonly HttpClient _admin;

    public UsuariosTests(ApiTests.Fabrica fabrica)
    {
        _fabrica = fabrica;
        _admin = fabrica.CreateClient();
        _admin.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", fabrica.Token(_admin));
    }

    private async Task<(HttpClient Http, int Id)> CriarUsuarioAsync(string nome)
    {
        var criado = await _admin.PostAsJsonAsync("api/usuarios", new UsuarioNovo(nome, "senha-do-amigo"));
        criado.EnsureSuccessStatusCode();
        var dto = await criado.Content.ReadFromJsonAsync<UsuarioDto>();

        var http = _fabrica.CreateClient();
        var login = await http.PostAsJsonAsync("api/auth/login", new LoginRequest(nome, "senha-do-amigo"));
        login.EnsureSuccessStatusCode();
        var resposta = await login.Content.ReadFromJsonAsync<LoginResponse>();
        Assert.Equal(Papeis.Usuario, resposta!.Papel);
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", resposta.Token);
        return (http, dto!.Id);
    }

    [Fact]
    public async Task Usuario_comum_ve_so_os_proprios_dados_e_admin_escolhe_quem_ver()
    {
        const string mes = "2025-01";
        var (amigo, idAmigo) = await CriarUsuarioAsync("teste1");

        (await _admin.PostAsJsonAsync("api/receitas", new LancamentoNovo(mes, "Salário Gabriel", 5000m, "Salário"))).EnsureSuccessStatusCode();
        (await amigo.PostAsJsonAsync("api/receitas", new LancamentoNovo(mes, "Salário amigo", 3000m, "Salário"))).EnsureSuccessStatusCode();

        var doAmigo = await amigo.GetFromJsonAsync<LancamentoDto[]>($"api/receitas?mes={mes}");
        Assert.Equal(["Salário amigo"], doAmigo!.Select(r => r.Descricao));

        var doAdmin = await _admin.GetFromJsonAsync<LancamentoDto[]>($"api/receitas?mes={mes}");
        Assert.Equal(["Salário Gabriel"], doAdmin!.Select(r => r.Descricao));

        // Admin escolhe "ver como" o amigo.
        var pedido = new HttpRequestMessage(HttpMethod.Get, $"api/receitas?mes={mes}");
        pedido.Headers.Add("X-Ver-Usuario", idAmigo.ToString());
        var comoAmigo = await (await _admin.SendAsync(pedido)).Content.ReadFromJsonAsync<LancamentoDto[]>();
        Assert.Equal(["Salário amigo"], comoAmigo!.Select(r => r.Descricao));

        // Usuário comum NÃO consegue usar o cabeçalho para ver o admin.
        var tentativa = new HttpRequestMessage(HttpMethod.Get, $"api/receitas?mes={mes}");
        tentativa.Headers.Add("X-Ver-Usuario", "1");
        var resultado = await (await amigo.SendAsync(tentativa)).Content.ReadFromJsonAsync<LancamentoDto[]>();
        Assert.Equal(["Salário amigo"], resultado!.Select(r => r.Descricao));

        // Nem apagar/alterar um lançamento que não é dele.
        Assert.Equal(HttpStatusCode.NotFound, (await amigo.DeleteAsync($"api/receitas/{doAdmin![0].Id}")).StatusCode);
    }

    [Fact]
    public async Task Usuario_comum_nao_gerencia_usuarios()
    {
        var (amigo, _) = await CriarUsuarioAsync("teste2");
        Assert.Equal(HttpStatusCode.Forbidden, (await amigo.GetAsync("api/usuarios")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await amigo.PostAsJsonAsync("api/usuarios", new UsuarioNovo("hacker", "12345678", Papeis.Admin))).StatusCode);
    }

    [Fact]
    public async Task Alterar_senha_na_tela_de_login()
    {
        await CriarUsuarioAsync("teste3");
        var http = _fabrica.CreateClient();

        var errada = await http.PostAsJsonAsync("api/conta/alterar-senha", new AlterarSenhaPedido("teste3", "errada", "nova-senha-123"));
        Assert.Equal(HttpStatusCode.BadRequest, errada.StatusCode);

        var ok = await http.PostAsJsonAsync("api/conta/alterar-senha", new AlterarSenhaPedido("TESTE3", "senha-do-amigo", "nova-senha-123"));
        Assert.Equal(HttpStatusCode.NoContent, ok.StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await http.PostAsJsonAsync("api/auth/login", new LoginRequest("teste3", "nova-senha-123"))).StatusCode);
    }

    [Fact]
    public async Task Apagar_usuario_apaga_os_dados_dele()
    {
        var (amigo, id) = await CriarUsuarioAsync("teste4");
        (await amigo.PostAsJsonAsync("api/gastos-fixos", new LancamentoNovo("2025-02", "Aluguel", 900m, "Moradia"))).EnsureSuccessStatusCode();

        var lista = await _admin.GetFromJsonAsync<UsuarioDto[]>("api/usuarios");
        Assert.Equal(1, lista!.Single(u => u.Id == id).Lancamentos);

        Assert.Equal(HttpStatusCode.NoContent, (await _admin.DeleteAsync($"api/usuarios/{id}")).StatusCode);
        lista = await _admin.GetFromJsonAsync<UsuarioDto[]>("api/usuarios");
        Assert.DoesNotContain(lista!, u => u.Id == id);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await _fabrica.CreateClient().PostAsJsonAsync("api/auth/login", new LoginRequest("teste4", "senha-do-amigo"))).StatusCode);
    }
}
