using System.Text;
using System.Threading.RateLimiting;
using Faturas.Api.Auth;
using Faturas.Api.Faturas;
using Faturas.Api.Ia;
using Faturas.Shared;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;

// Atalho para gerar o hash da sua senha:
//   dotnet run --project src/Faturas.Api -- hash-senha "MinhaSenhaForte"
if (args is ["hash-senha", var senhaParaHash])
{
    Console.WriteLine(HashSenha.Gerar(senhaParaHash));
    return;
}

var builder = WebApplication.CreateBuilder(args);

// ---------- Configuração ----------
var auth = builder.Configuration.GetSection("Auth").Get<AuthOptions>() ?? new AuthOptions();
if (Encoding.UTF8.GetByteCount(auth.JwtChave) < 32)
    throw new InvalidOperationException("Configure Auth:JwtChave com pelo menos 32 caracteres (veja o README).");

builder.Services.Configure<AuthOptions>(builder.Configuration.GetSection("Auth"));
builder.Services.Configure<GeminiOptions>(builder.Configuration.GetSection("Gemini"));
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<TokenService>();
builder.Services.AddSingleton<AnalisadorPorRegras>();
builder.Services.AddHttpClient<IAnalisador, AnalisadorGemini>(c => c.Timeout = TimeSpan.FromSeconds(60));

// ---------- Login com JWT ----------
builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(o => o.TokenValidationParameters = new TokenValidationParameters
    {
        ValidIssuer = TokenService.Emissor,
        ValidAudience = TokenService.Emissor,
        IssuerSigningKey = TokenService.CriarChave(auth.JwtChave),
        ClockSkew = TimeSpan.FromMinutes(1)
    });
builder.Services.AddAuthorization();

// ---------- CORS: só o seu site no GitHub Pages pode chamar a API ----------
var origensPermitidas = builder.Configuration.GetSection("OrigensPermitidas").Get<string[]>() ?? [];
builder.Services.AddCors(o => o.AddDefaultPolicy(p =>
    p.WithOrigins(origensPermitidas).AllowAnyHeader().WithMethods("GET", "POST")));

// ---------- Limite de tentativas de login (5 por minuto por IP) ----------
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.AddPolicy("login", ctx => RateLimitPartition.GetFixedWindowLimiter(
        ctx.Connection.RemoteIpAddress?.ToString() ?? "?",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 5, Window = TimeSpan.FromMinutes(1) }));
});

var app = builder.Build();

app.UseCors();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

// ---------- Endpoints ----------
app.MapGet("/", () => Results.Ok(new { status = "ok" })); // usado para "acordar" o Render

app.MapPost("/api/auth/login", (LoginRequest pedido, TokenService tokens) =>
        tokens.Login(pedido) is { } resposta ? Results.Ok(resposta) : Results.Unauthorized())
    .RequireRateLimiting("login");

const long TamanhoMaximo = 2 * 1024 * 1024; // 2 MB

app.MapPost("/api/faturas/analisar", async (IFormFile arquivo, IAnalisador analisador, CancellationToken ct) =>
    {
        if (arquivo.Length is 0 or > TamanhoMaximo)
            return Results.BadRequest("Envie um arquivo CSV de até 2 MB.");

        using var leitor = new StreamReader(arquivo.OpenReadStream());
        var transacoes = LeitorCsv.Ler(await leitor.ReadToEndAsync(ct));
        if (transacoes.Count == 0)
            return Results.BadRequest("Não encontrei compras no arquivo. O CSV precisa ter as colunas data, descrição e valor.");

        var analise = await analisador.AnalisarAsync(transacoes, ct);
        var total = analise.Transacoes.Where(t => t.Valor > 0).Sum(t => t.Valor);

        return Results.Ok(new AnaliseResultado(
            total,
            Resumo.PorCategoria(analise.Transacoes),
            analise.Transacoes,
            analise.Sugestoes,
            analise.Fonte));
    })
    .RequireAuthorization()
    .DisableAntiforgery(); // a API usa token no cabeçalho, não cookies

app.Run();

public partial class Program; // permite testes de integração
