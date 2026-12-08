using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Faturas.Api.Dados;
using Faturas.Shared;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Faturas.Api.Auth;

/// <summary>Confere usuário e senha na tabela Usuarios e, se estiverem certos, emite um token JWT.</summary>
public class TokenService(IOptions<AuthOptions> opcoes, TimeProvider relogio, BancoContexto db)
{
    public const string Emissor = "analise-faturas";

    // Hash de uma senha qualquer: usado quando o usuário não existe, para o tempo de resposta ser igual.
    private static readonly string HashFalso = HashSenha.Gerar(Guid.NewGuid().ToString());

    private readonly AuthOptions _opcoes = opcoes.Value;

    public LoginResponse? Login(LoginRequest pedido)
    {
        var usuario = db.Usuarios.AsEnumerable()
            .FirstOrDefault(u => string.Equals(u.Nome, pedido.Usuario?.Trim(), StringComparison.OrdinalIgnoreCase));

        // Verificamos a senha mesmo com usuário errado, para o tempo de resposta não denunciar nada.
        var senhaOk = HashSenha.Verificar(pedido.Senha ?? "", usuario?.SenhaHash ?? HashFalso);
        if (usuario is null || !senhaOk)
            return null;

        var expiraEm = relogio.GetUtcNow().AddHours(_opcoes.TokenHoras);
        var credenciais = new SigningCredentials(CriarChave(_opcoes.JwtChave), SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(
            issuer: Emissor,
            audience: Emissor,
            claims:
            [
                new Claim(ClaimTypes.NameIdentifier, usuario.Id.ToString()),
                new Claim(ClaimTypes.Name, usuario.Nome),
                new Claim(ClaimTypes.Role, usuario.Papel)
            ],
            expires: expiraEm.UtcDateTime,
            signingCredentials: credenciais);

        return new LoginResponse(new JwtSecurityTokenHandler().WriteToken(token), expiraEm, usuario.Id, usuario.Nome, usuario.Papel);
    }

    public static SymmetricSecurityKey CriarChave(string segredo) => new(Encoding.UTF8.GetBytes(segredo));
}
