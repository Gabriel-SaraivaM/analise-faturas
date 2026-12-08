using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Faturas.Api.Auth;
using Faturas.Shared;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Faturas.Api.Tests;

/// <summary>Sobe a API inteira em memória (com um banco SQLite temporário) e testa de ponta a ponta.</summary>
public class ApiTests : IClassFixture<ApiTests.Fabrica>
{
    private readonly HttpClient _http;

    public ApiTests(Fabrica fabrica)
    {
        _http = fabrica.CreateClient();
        _http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", fabrica.Token(_http));
    }

    public class Fabrica : WebApplicationFactory<Program>
    {
        private readonly string _arquivoBanco = Path.Combine(Path.GetTempPath(), $"faturas-teste-{Guid.NewGuid()}.db");
        private string? _token;

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseSetting("Auth:Usuario", "gabriel");
            builder.UseSetting("Auth:SenhaHash", HashSenha.Gerar("senha-de-teste"));
            builder.UseSetting("Auth:JwtChave", "chave-de-teste-com-mais-de-32-caracteres!!");
            builder.UseSetting("Gemini:ChaveApi", "");
            builder.UseSetting("TentativasLoginPorMinuto", "1000"); // os testes fazem muitos logins // sem IA nos testes: usa regras
            builder.UseSetting("ConnectionStrings:Banco", $"Data Source={_arquivoBanco}");
        }

        public string Token(HttpClient http)
        {
            if (_token is not null) return _token;
            var resposta = http.PostAsJsonAsync("api/auth/login", new LoginRequest("gabriel", "senha-de-teste")).Result;
            resposta.EnsureSuccessStatusCode();
            return _token = resposta.Content.ReadFromJsonAsync<LoginResponse>().Result!.Token;
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if (File.Exists(_arquivoBanco)) File.Delete(_arquivoBanco);
        }
    }

    private static MultipartFormDataContent Csvs(string mes, params (string Nome, string Conteudo)[] arquivos)
    {
        var form = new MultipartFormDataContent { { new StringContent(mes), "mes" } };
        foreach (var (nome, conteudo) in arquivos)
            form.Add(new StringContent(conteudo), "arquivos", nome);
        return form;
    }

    private static MultipartFormDataContent CsvsComBanco(string mes, params (string Nome, string Banco, string Conteudo)[] arquivos)
    {
        var form = new MultipartFormDataContent { { new StringContent(mes), "mes" } };
        foreach (var (nome, banco, conteudo) in arquivos)
        {
            form.Add(new StringContent(banco), "bancos");
            form.Add(new StringContent(conteudo), "arquivos", nome);
        }
        return form;
    }

    [Fact]
    public async Task Resumo_tem_uma_linha_por_banco_e_renomear_junta_faturas()
    {
        const string mes = "2026-04";
        var r = await (await _http.PostAsync("api/faturas/importar", CsvsComBanco(mes,
                ("fatura1.csv", "Nubank", "01/04/2026;A;100,00\n"),
                ("fatura2.csv", "Itaú", "02/04/2026;B;40,00\n"),
                ("extra.csv", "", "03/04/2026;C;10,00\n"))))
            .Content.ReadFromJsonAsync<ImportacaoResultado>();
        Assert.Equal(["Nubank", "Itaú", "extra"], r!.Faturas.Select(f => f.Banco));

        var resumo = await _http.GetFromJsonAsync<ResumoMes>($"api/resumo/{mes}");
        Assert.Equal(3, resumo!.Bancos.Count);
        Assert.Equal(150m, resumo.TotalFaturas);

        // Renomeia "extra" para "Nubank": as duas faturas viram uma linha só.
        (await _http.PatchAsJsonAsync($"api/faturas/{r.Faturas[2].Id}", new FaturaAlteracao("nubank"))).EnsureSuccessStatusCode();
        resumo = await _http.GetFromJsonAsync<ResumoMes>($"api/resumo/{mes}");
        Assert.Equal(2, resumo!.Bancos.Count);
        var nubank = resumo.Bancos.Single(b => b.Banco.Equals("Nubank", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(110m, nubank.Total);
        Assert.Equal(2, nubank.Faturas);
    }

    [Fact]
    public async Task Marcar_gasto_fixo_como_pago()
    {
        const string mes = "2026-03";
        var aluguel = await (await _http.PostAsJsonAsync("api/gastos-fixos", new LancamentoNovo(mes, "Aluguel", 1000m, "Moradia")))
            .Content.ReadFromJsonAsync<LancamentoDto>();
        (await _http.PostAsJsonAsync("api/gastos-fixos", new LancamentoNovo(mes, "Luz", 200m, "Contas da casa"))).EnsureSuccessStatusCode();

        var pago = await (await _http.PatchAsync($"api/gastos-fixos/{aluguel!.Id}/pago?valor=true", null))
            .Content.ReadFromJsonAsync<LancamentoDto>();
        Assert.True(pago!.Pago);

        var resumo = await _http.GetFromJsonAsync<ResumoMes>($"api/resumo/{mes}");
        Assert.Equal(1000m, resumo!.GastosFixosPagos);
        Assert.Equal(200m, resumo.GastosFixosPendentes);

        // Ao copiar para o mês seguinte, tudo volta a "não pago".
        var copias = await (await _http.PostAsync($"api/gastos-fixos/copiar?de={mes}&para=2026-02", null))
            .Content.ReadFromJsonAsync<LancamentoDto[]>();
        Assert.All(copias!, c => Assert.False(c.Pago));
    }

    [Fact]
    public async Task Sem_login_retorna_401()
    {
        var pedido = new HttpRequestMessage(HttpMethod.Get, "api/meses");
        pedido.Headers.Authorization = new AuthenticationHeaderValue("Bearer", "token-invalido");
        var anonimo = await _http.SendAsync(pedido);
        Assert.Equal(HttpStatusCode.Unauthorized, anonimo.StatusCode);
    }

    [Fact]
    public async Task Login_com_senha_errada_retorna_401()
    {
        var resposta = await _http.PostAsJsonAsync("api/auth/login", new LoginRequest("gabriel", "errada"));
        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
    }

    [Fact]
    public async Task Varios_csvs_somam_no_mes_e_saldo_desconta_receitas()
    {
        const string mes = "2026-10";
        var importar = await _http.PostAsync("api/faturas/importar", Csvs(mes,
            ("nubank.csv", "Data;Descrição;Valor\n01/10/2026;IFOOD;50,00\n02/10/2026;NETFLIX.COM;50,00\n"),
            ("itau.csv", "2026-10-03,Uber Trip,100.00\n")));
        importar.EnsureSuccessStatusCode();
        var resultado = await importar.Content.ReadFromJsonAsync<ImportacaoResultado>();
        Assert.Equal(2, resultado!.Faturas.Count);
        Assert.Equal(3, resultado.Compras);

        (await _http.PostAsJsonAsync("api/receitas", new LancamentoNovo(mes, "Salário", 1000m, "Salário"))).EnsureSuccessStatusCode();
        (await _http.PostAsJsonAsync("api/gastos-fixos", new LancamentoNovo(mes, "Aluguel", 600m, "Moradia"))).EnsureSuccessStatusCode();

        var resumo = await _http.GetFromJsonAsync<ResumoMes>($"api/resumo/{mes}");
        Assert.Equal(1000m, resumo!.TotalReceitas);
        Assert.Equal(200m, resumo.TotalFaturas);
        Assert.Equal(600m, resumo.TotalGastosFixos);
        Assert.Equal(200m, resumo.Saldo);
        Assert.Contains(resumo.Categorias, c => c.Categoria == "Moradia" && c.Total == 600m);
        Assert.Contains(mes, (await _http.GetFromJsonAsync<string[]>("api/meses"))!);
    }

    [Fact]
    public async Task Editar_compra_lembra_regra_nas_proximas_faturas()
    {
        const string csv = "05/09/2026;PAG*JOSESILVA;80,00\n";
        (await _http.PostAsync("api/faturas/importar", Csvs("2026-09", ("a.csv", csv)))).EnsureSuccessStatusCode();
        var compra = (await _http.GetFromJsonAsync<CompraDto[]>("api/compras?mes=2026-09"))!.Single();

        var patch = await _http.PatchAsJsonAsync($"api/compras/{compra.Id}", new CompraAlteracao("Barbeiro", "Serviços"));
        patch.EnsureSuccessStatusCode();

        (await _http.PostAsync("api/faturas/importar", Csvs("2026-08", ("b.csv", csv)))).EnsureSuccessStatusCode();
        var nova = (await _http.GetFromJsonAsync<CompraDto[]>("api/compras?mes=2026-08"))!.Single();
        Assert.Equal("Barbeiro", nova.Descricao);
        Assert.Equal("Serviços", nova.Categoria);
        Assert.Equal("PAG*JOSESILVA", nova.DescricaoOriginal);
    }

    [Fact]
    public async Task Copiar_gastos_fixos_para_o_proximo_mes()
    {
        (await _http.PostAsJsonAsync("api/gastos-fixos", new LancamentoNovo("2026-06", "Luz", 150m, "Contas da casa"))).EnsureSuccessStatusCode();
        (await _http.PostAsync("api/gastos-fixos/copiar?de=2026-06&para=2026-07", null)).EnsureSuccessStatusCode();

        var julho = await _http.GetFromJsonAsync<LancamentoDto[]>("api/gastos-fixos?mes=2026-07");
        Assert.Single(julho!, l => l.Descricao == "Luz" && l.Valor == 150m);
    }

    [Fact]
    public async Task Apagar_fatura_remove_as_compras()
    {
        var r = await (await _http.PostAsync("api/faturas/importar", Csvs("2026-05", ("x.csv", "01/05/2026;TESTE;10,00\n"))))
            .Content.ReadFromJsonAsync<ImportacaoResultado>();
        Assert.Equal(HttpStatusCode.NoContent, (await _http.DeleteAsync($"api/faturas/{r!.Faturas[0].Id}")).StatusCode);
        Assert.Empty((await _http.GetFromJsonAsync<CompraDto[]>("api/compras?mes=2026-05"))!);
    }

    [Fact]
    public async Task Chat_sem_chave_avisa_que_ia_nao_esta_configurada()
    {
        var resposta = await _http.PostAsJsonAsync("api/chat", new ChatRequest("2026-10", [], "Onde gastei mais?"));
        resposta.EnsureSuccessStatusCode();
        var chat = await resposta.Content.ReadFromJsonAsync<ChatResposta>();
        Assert.Contains("não está configurada", chat!.Texto);
    }
}
