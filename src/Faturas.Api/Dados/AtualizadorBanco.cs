using Microsoft.EntityFrameworkCore;

namespace Faturas.Api.Dados;

/// <summary>
/// EnsureCreated só cria as tabelas quando o banco está vazio: ele não acrescenta colunas novas
/// em um banco que já existe. Aqui adicionamos à mão as colunas que surgiram depois da 1ª versão.
/// (O jeito "profissional" de fazer isso são as migrations do EF Core — um bom próximo estudo.)
/// </summary>
public static class AtualizadorBanco
{
    private static readonly (string Tabela, string Coluna, string TipoPostgres, string TipoSqlite)[] ColunasNovas =
    [
        ("Faturas", "Banco", "text NOT NULL DEFAULT ''", "TEXT NOT NULL DEFAULT ''"),
        ("Lancamentos", "Pago", "boolean NOT NULL DEFAULT false", "INTEGER NOT NULL DEFAULT 0"),
    ];

    public static void Atualizar(BancoContexto db)
    {
        db.Database.EnsureCreated();

        foreach (var (tabela, coluna, tipoPg, tipoSqlite) in ColunasNovas)
        {
            if (db.Database.IsNpgsql())
            {
                db.Database.ExecuteSqlRaw($"""ALTER TABLE "{tabela}" ADD COLUMN IF NOT EXISTS "{coluna}" {tipoPg};""");
            }
            else if (db.Database.IsSqlite() && !ColunaExisteSqlite(db, tabela, coluna))
            {
                db.Database.ExecuteSqlRaw($"""ALTER TABLE "{tabela}" ADD COLUMN "{coluna}" {tipoSqlite};""");
            }
        }
    }

    private static bool ColunaExisteSqlite(BancoContexto db, string tabela, string coluna) =>
        db.Database.SqlQueryRaw<string>($"SELECT name AS Value FROM pragma_table_info('{tabela}')")
            .AsEnumerable()
            .Any(n => n == coluna);
}
