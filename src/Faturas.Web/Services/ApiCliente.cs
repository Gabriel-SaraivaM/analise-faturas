using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Faturas.Shared;
using Microsoft.AspNetCore.Components.Forms;

namespace Faturas.Web.Services;

/// <summary>Erro com uma mensagem amigável para mostrar na tela.</summary>
public class ErroApi(string mensagem) : Exception(mensagem);

/// <summary>Todas as chamadas do site para a API ficam aqui.</summary>
public class ApiCliente(HttpClient http, Sessao sessao)
{
    public const long TamanhoMaximo = 2 * 1024 * 1024;

    /// <summary>O plano grátis do Render "dorme". Esta chamada o acorda logo ao abrir o site.</summary>
    public async Task AcordarAsync()
    {
        try { await http.GetAsync(""); } catch (HttpRequestException) { /* tudo bem, é só para acordar */ }
    }

    public async Task<(LoginResponse? Login, string? Erro)> LoginAsync(string usuario, string senha)
    {
        var resposta = await http.PostAsJsonAsync("api/auth/login", new LoginRequest(usuario, senha));
        return resposta.StatusCode switch
        {
            HttpStatusCode.OK => (await resposta.Content.ReadFromJsonAsync<LoginResponse>(), null),
            HttpStatusCode.TooManyRequests => (null, "Muitas tentativas. Espere um minuto."),
            _ => (null, "Usuário ou senha incorretos.")
        };
    }

    // ---------- Resumo ----------
    public Task<ResumoMes> ResumoAsync(string mes) => GetAsync<ResumoMes>($"api/resumo/{mes}");

    // ---------- Faturas e compras ----------
    /// <summary>Envia os CSVs. Cada arquivo vai com o nome do banco que você digitou.</summary>
    public async Task<ImportacaoResultado> ImportarAsync(string mes, IReadOnlyList<(IBrowserFile Arquivo, string Banco)> itens)
    {
        using var form = new MultipartFormDataContent { { new StringContent(mes), "mes" } };
        foreach (var (arquivo, banco) in itens)
        {
            form.Add(new StringContent(banco), "bancos");
            var corpo = new StreamContent(arquivo.OpenReadStream(TamanhoMaximo));
            corpo.Headers.ContentType = new MediaTypeHeaderValue("text/csv");
            form.Add(corpo, "arquivos", arquivo.Name);
        }
        return await EnviarAsync<ImportacaoResultado>(HttpMethod.Post, "api/faturas/importar", form);
    }

    public Task<FaturaDto> RenomearFaturaAsync(int id, string banco) =>
        EnviarAsync<FaturaDto>(HttpMethod.Patch, $"api/faturas/{id}", JsonContent.Create(new FaturaAlteracao(banco)));

    public Task ApagarFaturaAsync(int id) => EnviarAsync<object>(HttpMethod.Delete, $"api/faturas/{id}");

    public Task<CompraDto[]> ComprasAsync(string mes) => GetAsync<CompraDto[]>($"api/compras?mes={mes}");

    public Task<CompraDto> AlterarCompraAsync(int id, CompraAlteracao alteracao) =>
        EnviarAsync<CompraDto>(HttpMethod.Patch, $"api/compras/{id}", JsonContent.Create(alteracao));

    // ---------- Receitas e gastos fixos (rota = "receitas" ou "gastos-fixos") ----------
    public Task<LancamentoDto[]> LancamentosAsync(string rota, string mes) => GetAsync<LancamentoDto[]>($"api/{rota}?mes={mes}");

    public Task<LancamentoDto> CriarLancamentoAsync(string rota, LancamentoNovo novo) =>
        EnviarAsync<LancamentoDto>(HttpMethod.Post, $"api/{rota}", JsonContent.Create(novo));

    public Task<LancamentoDto> AtualizarLancamentoAsync(string rota, int id, LancamentoNovo novo) =>
        EnviarAsync<LancamentoDto>(HttpMethod.Put, $"api/{rota}/{id}", JsonContent.Create(novo));

    public Task ApagarLancamentoAsync(string rota, int id) => EnviarAsync<object>(HttpMethod.Delete, $"api/{rota}/{id}");

    public Task<LancamentoDto> MarcarPagoAsync(string rota, int id, bool pago) =>
        EnviarAsync<LancamentoDto>(HttpMethod.Patch, $"api/{rota}/{id}/pago?valor={(pago ? "true" : "false")}");

    public Task<LancamentoDto[]> CopiarLancamentosAsync(string rota, string de, string para) =>
        EnviarAsync<LancamentoDto[]>(HttpMethod.Post, $"api/{rota}/copiar?de={de}&para={para}");

    // ---------- Usuários (só admin) ----------
    public Task<UsuarioDto[]> UsuariosAsync() => GetAsync<UsuarioDto[]>("api/usuarios");

    public Task<UsuarioDto> CriarUsuarioAsync(UsuarioNovo novo) =>
        EnviarAsync<UsuarioDto>(HttpMethod.Post, "api/usuarios", JsonContent.Create(novo));

    public Task RedefinirSenhaAsync(int id, string novaSenha) =>
        EnviarAsync<object>(HttpMethod.Put, $"api/usuarios/{id}/senha", JsonContent.Create(new RedefinirSenha(novaSenha)));

    public Task ApagarUsuarioAsync(int id) => EnviarAsync<object>(HttpMethod.Delete, $"api/usuarios/{id}");

    /// <summary>Usado na tela de login (não precisa estar logado).</summary>
    public async Task<string?> AlterarSenhaAsync(AlterarSenhaPedido pedido)
    {
        var resposta = await http.PostAsJsonAsync("api/conta/alterar-senha", pedido);
        if (resposta.IsSuccessStatusCode) return null;
        if (resposta.StatusCode == HttpStatusCode.TooManyRequests) return "Muitas tentativas. Espere um minuto.";
        return (await resposta.Content.ReadAsStringAsync()).Trim('"');
    }

    // ---------- Chat ----------
    public Task<ChatResposta> ChatAsync(ChatRequest pedido) =>
        EnviarAsync<ChatResposta>(HttpMethod.Post, "api/chat", JsonContent.Create(pedido));

    // ---------- Base: coloca o token e trata erros num lugar só ----------
    private Task<T> GetAsync<T>(string url) => EnviarAsync<T>(HttpMethod.Get, url);

    private async Task<T> EnviarAsync<T>(HttpMethod metodo, string url, HttpContent? conteudo = null)
    {
        using var pedido = new HttpRequestMessage(metodo, url) { Content = conteudo };
        pedido.Headers.Authorization = new AuthenticationHeaderValue("Bearer", sessao.Token);
        // Admin vendo os dados de outro usuário: a API só aceita este cabeçalho de quem é admin.
        if (sessao.VendoOutro)
            pedido.Headers.Add("X-Ver-Usuario", sessao.Vendo!.Id.ToString());

        HttpResponseMessage resposta;
        try
        {
            resposta = await http.SendAsync(pedido);
        }
        catch (HttpRequestException)
        {
            throw new ErroApi("Não consegui falar com a API. Ela pode estar acordando; tente de novo em alguns segundos.");
        }

        if (resposta.StatusCode == HttpStatusCode.Unauthorized)
        {
            await sessao.SairAsync();
            throw new ErroApi("Sua sessão expirou. Entre novamente.");
        }
        if (!resposta.IsSuccessStatusCode)
            throw new ErroApi((await resposta.Content.ReadAsStringAsync()).Trim('"') is { Length: > 0 } msg ? msg : "Algo deu errado.");

        if (resposta.StatusCode == HttpStatusCode.NoContent || typeof(T) == typeof(object))
            return default!;
        return (await resposta.Content.ReadFromJsonAsync<T>())!;
    }
}
