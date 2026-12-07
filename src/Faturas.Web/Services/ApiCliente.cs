using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Faturas.Shared;
using Microsoft.AspNetCore.Components.Forms;

namespace Faturas.Web.Services;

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

    public async Task<(AnaliseResultado? Resultado, string? Erro)> AnalisarAsync(IBrowserFile arquivo)
    {
        using var conteudo = new MultipartFormDataContent();
        var corpo = new StreamContent(arquivo.OpenReadStream(TamanhoMaximo));
        corpo.Headers.ContentType = new MediaTypeHeaderValue("text/csv");
        conteudo.Add(corpo, "arquivo", arquivo.Name);

        using var pedido = new HttpRequestMessage(HttpMethod.Post, "api/faturas/analisar") { Content = conteudo };
        pedido.Headers.Authorization = new AuthenticationHeaderValue("Bearer", sessao.Token);

        var resposta = await http.SendAsync(pedido);
        if (resposta.StatusCode == HttpStatusCode.Unauthorized)
        {
            await sessao.SairAsync();
            return (null, "Sua sessão expirou. Entre novamente.");
        }
        if (!resposta.IsSuccessStatusCode)
            return (null, (await resposta.Content.ReadAsStringAsync()).Trim('"'));

        return (await resposta.Content.ReadFromJsonAsync<AnaliseResultado>(), null);
    }
}
