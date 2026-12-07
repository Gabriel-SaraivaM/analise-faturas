using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Faturas.Api.Auth;
using Faturas.Shared;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Faturas.Api.Tests;

/// <summary>Sobe a API inteira em memória e testa login + análise de ponta a ponta.</summary>
public class ApiTests : IClassFixture<ApiTests.Fabrica>
{
    private readonly HttpClient _http;

    public ApiTests(Fabrica fabrica) => _http = fabrica.CreateClient();

    public class Fabrica : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseSetting("Auth:Usuario", "gabriel");
            builder.UseSetting("Auth:SenhaHash", HashSenha.Gerar("senha-de-teste"));
            builder.UseSetting("Auth:JwtChave", "chave-de-teste-com-mais-de-32-caracteres!!");
            builder.UseSetting("Gemini:ChaveApi", ""); // sem IA nos testes: usa regras
        }
    }

    [Fact]
    public async Task Analisar_sem_login_retorna_401()
    {
        var resposta = await _http.PostAsync("api/faturas/analisar", new MultipartFormDataContent());
        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
    }

    [Fact]
    public async Task Login_com_senha_errada_retorna_401()
    {
        var resposta = await _http.PostAsJsonAsync("api/auth/login", new LoginRequest("gabriel", "errada"));
        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
    }

    [Fact]
    public async Task Login_e_analise_de_ponta_a_ponta()
    {
        var login = await _http.PostAsJsonAsync("api/auth/login", new LoginRequest("gabriel", "senha-de-teste"));
        login.EnsureSuccessStatusCode();
        var token = (await login.Content.ReadFromJsonAsync<LoginResponse>())!.Token;

        var csv = "Data;Descrição;Valor\n01/11/2026;IFOOD;50,00\n02/11/2026;NETFLIX.COM;50,00\n";
        using var form = new MultipartFormDataContent { { new StringContent(csv), "arquivo", "fatura.csv" } };
        using var pedido = new HttpRequestMessage(HttpMethod.Post, "api/faturas/analisar") { Content = form };
        pedido.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var resposta = await _http.SendAsync(pedido);
        resposta.EnsureSuccessStatusCode();
        var resultado = await resposta.Content.ReadFromJsonAsync<AnaliseResultado>();

        Assert.Equal(100m, resultado!.Total);
        Assert.Equal("Regras", resultado.Fonte);
        Assert.Contains(resultado.Categorias, c => c.Categoria == "Assinaturas" && c.Percentual == 50m);
        Assert.NotEmpty(resultado.Sugestoes);
    }
}
