using Faturas.Api.Dados;
using Faturas.Shared;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Faturas.Api.Tests;

public class BancoTests
{
    [Theory]
    [InlineData("Nubank_2026-11.csv", "Nubank")]
    [InlineData("fatura-itau-novembro.csv", "Itaú")]
    [InlineData("extrato_c6.csv", "C6 Bank")]
    [InlineData("fatura.csv", "fatura")]
    public void Adivinha_banco_pelo_nome_do_arquivo(string arquivo, string esperado) =>
        Assert.Equal(esperado, NomesDeBanco.Adivinhar(arquivo));

    [Fact]
    public void Atualizador_adiciona_colunas_novas_em_banco_antigo()
    {
        var arquivo = Path.Combine(Path.GetTempPath(), $"antigo-{Guid.NewGuid()}.db");
        try
        {
            // Simula o banco da versão anterior: tabelas sem as colunas Banco e Pago.
            using (var conexao = new SqliteConnection($"Data Source={arquivo}"))
            {
                conexao.Open();
                using var cmd = conexao.CreateCommand();
                cmd.CommandText = """
                    CREATE TABLE "Faturas" ("Id" INTEGER PRIMARY KEY AUTOINCREMENT, "Mes" TEXT NOT NULL, "NomeArquivo" TEXT NOT NULL, "ImportadaEm" TEXT NOT NULL);
                    CREATE TABLE "Regras" ("Id" INTEGER PRIMARY KEY AUTOINCREMENT, "Chave" TEXT NOT NULL, "Descricao" TEXT NULL, "Categoria" TEXT NULL);
                    CREATE UNIQUE INDEX "IX_Regras_Chave" ON "Regras" ("Chave");
                    CREATE TABLE "Lancamentos" ("Id" INTEGER PRIMARY KEY AUTOINCREMENT, "Tipo" INTEGER NOT NULL, "Mes" TEXT NOT NULL, "Descricao" TEXT NOT NULL, "Valor" TEXT NOT NULL, "Categoria" TEXT NOT NULL);
                    INSERT INTO "Lancamentos" ("Tipo","Mes","Descricao","Valor","Categoria") VALUES (2,'2026-01','Aluguel','1000','Moradia');
                    """;
                cmd.ExecuteNonQuery();
            }

            var opcoes = new DbContextOptionsBuilder<BancoContexto>().UseSqlite($"Data Source={arquivo}").Options;
            using var db = new BancoContexto(opcoes);
            var admin = new global::Faturas.Api.Auth.AuthOptions { Usuario = "Gabriel", SenhaHash = "x" };
            AtualizadorBanco.Atualizar(db, admin, TimeProvider.System);
            AtualizadorBanco.Atualizar(db, admin, TimeProvider.System); // rodar duas vezes não pode quebrar

            var gabriel = db.Usuarios.Single();
            Assert.Equal(Papeis.Admin, gabriel.Papel);

            // O dado antigo passou a ser do admin (IgnoreQueryFilters porque aqui não há usuário logado).
            var aluguel = db.Lancamentos.IgnoreQueryFilters().Single();
            Assert.False(aluguel.Pago);
            Assert.Equal(gabriel.Id, aluguel.UsuarioId);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            File.Delete(arquivo);
        }
    }
}
