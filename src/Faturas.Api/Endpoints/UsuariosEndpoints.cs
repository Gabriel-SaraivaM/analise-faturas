using Faturas.Api.Auth;
using Faturas.Api.Dados;
using Faturas.Shared;
using Microsoft.EntityFrameworkCore;

namespace Faturas.Api.Endpoints;

/// <summary>Cadastro de usuários (só o admin) e troca da própria senha (qualquer um).</summary>
public static class UsuariosEndpoints
{
    public static void MapearUsuarios(this IEndpointRouteBuilder app)
    {
        var admin = app.MapGroup("/api/usuarios").RequireAuthorization(p => p.RequireRole(Papeis.Admin));

        admin.MapGet("/", async (BancoContexto db) =>
        {
            var usuarios = await db.Usuarios.OrderBy(u => u.Id).ToListAsync();
            // IgnoreQueryFilters: aqui o admin precisa contar os dados de TODOS os usuários.
            var faturas = await db.Faturas.IgnoreQueryFilters().GroupBy(f => f.UsuarioId)
                .Select(g => new { g.Key, Qtd = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Qtd);
            var lancamentos = await db.Lancamentos.IgnoreQueryFilters().GroupBy(l => l.UsuarioId)
                .Select(g => new { g.Key, Qtd = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Qtd);
            return usuarios.Select(u => new UsuarioDto(u.Id, u.Nome, u.Papel, u.CriadoEm,
                faturas.GetValueOrDefault(u.Id), lancamentos.GetValueOrDefault(u.Id)));
        });

        admin.MapPost("/", async (UsuarioNovo novo, BancoContexto db, TimeProvider relogio) =>
        {
            var nome = novo.Nome?.Trim() ?? "";
            if (nome.Length < 3) return Results.BadRequest("O nome precisa ter pelo menos 3 letras.");
            if (SenhaFraca(novo.Senha) is { } erro) return Results.BadRequest(erro);
            if (novo.Papel is not (Papeis.Admin or Papeis.Usuario)) return Results.BadRequest("Tipo de usuário inválido.");
            if ((await db.Usuarios.ToListAsync()).Any(u => string.Equals(u.Nome, nome, StringComparison.OrdinalIgnoreCase)))
                return Results.BadRequest("Já existe um usuário com esse nome.");

            var u = new Usuario { Nome = nome, SenhaHash = HashSenha.Gerar(novo.Senha), Papel = novo.Papel, CriadoEm = relogio.GetUtcNow() };
            db.Usuarios.Add(u);
            await db.SaveChangesAsync();
            return Results.Ok(new UsuarioDto(u.Id, u.Nome, u.Papel, u.CriadoEm, 0, 0));
        });

        admin.MapPut("/{id:int}/senha", async (int id, RedefinirSenha pedido, BancoContexto db) =>
        {
            if (SenhaFraca(pedido.NovaSenha) is { } erro) return Results.BadRequest(erro);
            var u = await db.Usuarios.FirstOrDefaultAsync(x => x.Id == id);
            if (u is null) return Results.NotFound();
            u.SenhaHash = HashSenha.Gerar(pedido.NovaSenha);
            await db.SaveChangesAsync();
            return Results.NoContent();
        });

        // Apaga o usuário e TODOS os dados dele.
        admin.MapDelete("/{id:int}", async (int id, BancoContexto db, IUsuarioAtual atual) =>
        {
            if (id == atual.IdLogado) return Results.BadRequest("Você não pode apagar o seu próprio usuário.");
            var u = await db.Usuarios.FirstOrDefaultAsync(x => x.Id == id);
            if (u is null) return Results.NotFound();
            await db.Faturas.IgnoreQueryFilters().Where(f => f.UsuarioId == id).ExecuteDeleteAsync();
            await db.Lancamentos.IgnoreQueryFilters().Where(l => l.UsuarioId == id).ExecuteDeleteAsync();
            await db.Regras.IgnoreQueryFilters().Where(r => r.UsuarioId == id).ExecuteDeleteAsync();
            db.Usuarios.Remove(u);
            await db.SaveChangesAsync();
            return Results.NoContent();
        });

        // Trocar a senha direto na tela de login: pede usuário + senha atual (por isso não precisa estar logado).
        // Usa o mesmo limite de tentativas do login para evitar "chutes".
        app.MapPost("/api/conta/alterar-senha", async (AlterarSenhaPedido pedido, BancoContexto db) =>
        {
            var u = (await db.Usuarios.ToListAsync())
                .FirstOrDefault(x => string.Equals(x.Nome, pedido.Usuario?.Trim(), StringComparison.OrdinalIgnoreCase));
            if (u is null || !HashSenha.Verificar(pedido.SenhaAtual ?? "", u.SenhaHash))
                return Results.BadRequest("Usuário ou senha atual incorretos.");
            if (SenhaFraca(pedido.NovaSenha) is { } erro) return Results.BadRequest(erro);
            u.SenhaHash = HashSenha.Gerar(pedido.NovaSenha);
            await db.SaveChangesAsync();
            return Results.NoContent();
        }).RequireRateLimiting("login");
    }

    private static string? SenhaFraca(string? senha) =>
        senha is null || senha.Length < 8 ? "A senha precisa ter pelo menos 8 caracteres." : null;
}
