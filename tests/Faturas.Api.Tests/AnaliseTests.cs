using Faturas.Api.Auth;
using Faturas.Api.Faturas;
using Faturas.Api.Ia;
using Faturas.Shared;

namespace Faturas.Api.Tests;

public class AnaliseTests
{
    [Fact]
    public void Hash_de_senha_confere_so_com_a_senha_certa()
    {
        var hash = HashSenha.Gerar("SenhaForte!123");

        Assert.True(HashSenha.Verificar("SenhaForte!123", hash));
        Assert.False(HashSenha.Verificar("senhaforte!123", hash));
        Assert.False(HashSenha.Verificar("qualquer", "texto-invalido"));
    }

    [Theory]
    [InlineData("IFOOD *RESTAURANTE", "Alimentação")]
    [InlineData("UBER *TRIP", "Transporte")]
    [InlineData("NETFLIX.COM", "Assinaturas")]
    [InlineData("DROGASIL 123", "Saúde")]
    [InlineData("MERCADO LIVRE", "Compras")]
    [InlineData("AMAZON PRIME", "Assinaturas")]
    [InlineData("LOJA DESCONHECIDA", "Outros")]
    public void Regras_categorizam_lojas_conhecidas(string descricao, string esperado) =>
        Assert.Equal(esperado, AnalisadorPorRegras.Categorizar(descricao));

    [Fact]
    public void Resumo_ignora_estornos_e_calcula_percentual()
    {
        Transacao[] t =
        [
            new(new DateOnly(2026, 11, 1), "a", 75m, "Mercado"),
            new(new DateOnly(2026, 11, 2), "b", 25m, "Lazer"),
            new(new DateOnly(2026, 11, 3), "estorno", -50m, "Outros"),
        ];

        var resumo = Resumo.PorCategoria(t);

        Assert.Equal(2, resumo.Count);
        Assert.Equal("Mercado", resumo[0].Categoria);
        Assert.Equal(75m, resumo[0].Percentual);
    }

    [Fact]
    public void Anonimizador_remove_numeros_longos_e_emails()
    {
        var limpo = Anonimizador.Limpar("PIX 123.456.789-00 joao@email.com MERCADO 4111 1111 1111 1111");
        Assert.Equal("PIX MERCADO", limpo);
    }

    [Fact]
    public void Le_resposta_json_da_ia()
    {
        var r = AnalisadorGemini.LerResposta("""{"categorias":[{"i":0,"c":"Mercado"},{"i":1,"c":"Lazer"}],"sugestoes":["Dica"]}""");

        Assert.Equal("Mercado", r.Categorias[0]);
        Assert.Equal("Lazer", r.Categorias[1]);
        Assert.Single(r.Sugestoes);
    }
}

public class ChatEBancoTests
{
    [Fact]
    public void Chat_descarta_acoes_invalidas()
    {
        var json = """
            {"resposta":"Ok","acoes":[
              {"tipo":"categoria","compraId":1,"novoValor":"Lazer","explicacao":"cinema"},
              {"tipo":"categoria","compraId":99,"novoValor":"Lazer"},
              {"tipo":"categoria","compraId":1,"novoValor":"Inventada"},
              {"tipo":"nome","compraId":2,"novoValor":"Barbeiro"},
              {"tipo":"apagar","compraId":2,"novoValor":"x"}]}
            """;

        var r = ChatIa.LerResposta(json, new HashSet<int> { 1, 2 });

        Assert.Equal("Ok", r.Texto);
        Assert.Equal(2, r.Acoes.Count);
    }

    [Fact]
    public void Converte_url_do_neon_para_formato_do_npgsql()
    {
        var c = global::Faturas.Api.Dados.ConfiguracaoBanco.ConverterUrlPostgres(
            "postgresql://usuario:s%40nha@ep-abc.sa-east-1.aws.neon.tech/neondb?sslmode=require");

        Assert.Contains("Host=ep-abc.sa-east-1.aws.neon.tech", c);
        Assert.Contains("Database=neondb", c);
        Assert.Contains("Username=usuario", c);
        Assert.Contains("Password=s@nha", c);
        Assert.Contains("SSL Mode=Require", c);
    }
}
