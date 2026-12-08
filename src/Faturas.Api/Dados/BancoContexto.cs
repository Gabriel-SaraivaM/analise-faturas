using Faturas.Api.Auth;
using Microsoft.EntityFrameworkCore;

namespace Faturas.Api.Dados;

/// <summary>
/// O "DbContext" é a porta de entrada para o banco: cada DbSet é uma tabela.
/// Ele também separa os dados por usuário com "filtros globais": toda consulta em Faturas,
/// Compras, Lançamentos e Regras ganha automaticamente um "WHERE UsuarioId = (usuário atual)".
/// Assim nenhum endpoint precisa lembrar de filtrar, e um usuário nunca vê dados de outro.
/// </summary>
public class BancoContexto(DbContextOptions<BancoContexto> opcoes, IUsuarioAtual? usuarioAtual = null) : DbContext(opcoes)
{
    /// <summary>Dono dos dados desta requisição (0 = ninguém, ex.: na inicialização).</summary>
    public int UsuarioIdAtual => usuarioAtual?.Id ?? 0;

    public DbSet<Usuario> Usuarios => Set<Usuario>();
    public DbSet<Fatura> Faturas => Set<Fatura>();
    public DbSet<Compra> Compras => Set<Compra>();
    public DbSet<Lancamento> Lancamentos => Set<Lancamento>();
    public DbSet<RegraUsuario> Regras => Set<RegraUsuario>();

    protected override void OnModelCreating(ModelBuilder modelo)
    {
        modelo.Entity<Fatura>().HasIndex(f => f.Mes);
        modelo.Entity<Fatura>().Property(f => f.Mes).HasMaxLength(7);
        modelo.Entity<Fatura>()
            .HasMany(f => f.Compras).WithOne(c => c.Fatura!)
            .HasForeignKey(c => c.FaturaId)
            .OnDelete(DeleteBehavior.Cascade); // apagar a fatura apaga as compras dela

        modelo.Entity<Compra>().Property(c => c.Valor).HasPrecision(12, 2);
        modelo.Entity<Lancamento>().Property(l => l.Valor).HasPrecision(12, 2);
        modelo.Entity<Lancamento>().HasIndex(l => new { l.Tipo, l.Mes });
        modelo.Entity<RegraUsuario>().HasIndex(r => new { r.UsuarioId, r.Chave }).IsUnique();
        modelo.Entity<Usuario>().HasIndex(u => u.Nome).IsUnique();
        modelo.Entity<Fatura>().HasIndex(f => f.UsuarioId);
        modelo.Entity<Lancamento>().HasIndex(l => l.UsuarioId);

        // Filtros globais: o EF lê UsuarioIdAtual a cada consulta.
        modelo.Entity<Fatura>().HasQueryFilter(f => f.UsuarioId == UsuarioIdAtual);
        modelo.Entity<Compra>().HasQueryFilter(c => c.Fatura!.UsuarioId == UsuarioIdAtual);
        modelo.Entity<Lancamento>().HasQueryFilter(l => l.UsuarioId == UsuarioIdAtual);
        modelo.Entity<RegraUsuario>().HasQueryFilter(r => r.UsuarioId == UsuarioIdAtual);
    }

    /// <summary>Ao salvar algo novo, já preenche o dono com o usuário atual.</summary>
    public override Task<int> SaveChangesAsync(CancellationToken ct = default)
    {
        foreach (var entrada in ChangeTracker.Entries().Where(e => e.State == EntityState.Added))
        {
            switch (entrada.Entity)
            {
                case Fatura f when f.UsuarioId == 0: f.UsuarioId = UsuarioIdAtual; break;
                case Lancamento l when l.UsuarioId == 0: l.UsuarioId = UsuarioIdAtual; break;
                case RegraUsuario r when r.UsuarioId == 0: r.UsuarioId = UsuarioIdAtual; break;
            }
        }
        return base.SaveChangesAsync(ct);
    }
}

public static class ConfiguracaoBanco
{
    /// <summary>
    /// Sem connection string: usa um arquivo SQLite local (bom para estudar no seu PC).
    /// Com connection string do Neon: usa PostgreSQL.
    /// </summary>
    public static void UsarBanco(this DbContextOptionsBuilder opcoes, string? conexao)
    {
        if (string.IsNullOrWhiteSpace(conexao))
            opcoes.UseSqlite("Data Source=faturas-local.db");
        else if (conexao.StartsWith("Data Source=", StringComparison.OrdinalIgnoreCase))
            opcoes.UseSqlite(conexao);
        else
            opcoes.UseNpgsql(ConverterUrlPostgres(conexao));
    }

    /// <summary>
    /// O Neon mostra a conexão como URL (postgresql://usuario:senha@host/banco?sslmode=require).
    /// O driver do .NET (Npgsql) espera "Host=...;Username=...". Aqui convertemos.
    /// </summary>
    public static string ConverterUrlPostgres(string conexao)
    {
        if (!conexao.StartsWith("postgres://") && !conexao.StartsWith("postgresql://"))
            return conexao;

        var uri = new Uri(conexao);
        var usuarioSenha = uri.UserInfo.Split(':', 2);
        var partes = new List<string>
        {
            $"Host={uri.Host}",
            $"Database={uri.AbsolutePath.TrimStart('/')}",
            $"Username={Uri.UnescapeDataString(usuarioSenha[0])}",
            $"Password={(usuarioSenha.Length > 1 ? Uri.UnescapeDataString(usuarioSenha[1]) : "")}",
            "SSL Mode=Require"
        };
        if (uri.Port > 0) partes.Add($"Port={uri.Port}");
        return string.Join(';', partes);
    }
}
