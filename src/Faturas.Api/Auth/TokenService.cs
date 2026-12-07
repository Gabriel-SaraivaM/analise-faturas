using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Faturas.Shared;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Faturas.Api.Auth;

/// <summary>Confere usuário e senha e, se estiverem certos, emite um token JWT.</summary>
public class TokenService(IOptions<AuthOptions> opcoes, TimeProvider relogio)
{
    public const string Emissor = "analise-faturas";

    private readonly AuthOptions _opcoes = opcoes.Value;

    public LoginResponse? Login(LoginRequest pedido)
    {
        var usuarioOk = string.Equals(pedido.Usuario, _opcoes.Usuario, StringComparison.Ordinal);
        // Verificamos a senha mesmo com usuário errado, para o tempo de resposta não denunciar nada.
        var senhaOk = HashSenha.Verificar(pedido.Senha, _opcoes.SenhaHash);
        if (!usuarioOk || !senhaOk || string.IsNullOrEmpty(_opcoes.Usuario))
            return null;

        var expiraEm = relogio.GetUtcNow().AddHours(_opcoes.TokenHoras);
        var credenciais = new SigningCredentials(CriarChave(_opcoes.JwtChave), SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(
            issuer: Emissor,
            audience: Emissor,
            claims: [new Claim(ClaimTypes.Name, _opcoes.Usuario)],
            expires: expiraEm.UtcDateTime,
            signingCredentials: credenciais);

        return new LoginResponse(new JwtSecurityTokenHandler().WriteToken(token), expiraEm);
    }

    public static SymmetricSecurityKey CriarChave(string segredo) => new(Encoding.UTF8.GetBytes(segredo));
}
