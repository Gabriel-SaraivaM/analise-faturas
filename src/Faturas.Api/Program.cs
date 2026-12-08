using System.Text;
using System.Threading.RateLimiting;
using Faturas.Api.Auth;
using Faturas.Api.Dados;
using Faturas.Api.Endpoints;
using Faturas.Api.Ia;
using Faturas.Shared;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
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
builder.Services.AddScoped<TokenService>();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<IUsuarioAtual, UsuarioAtual>();
builder.Services.AddSingleton<AnalisadorPorRegras>();
builder.Services.AddHttpClient<GeminiCliente>(c => c.Timeout = TimeSpan.FromSeconds(60));
builder.Services.AddScoped<IAnalisador, AnalisadorGemini>();
builder.Services.AddScoped<ChatIa>();

// ---------- Banco de dados (Neon/Postgres em produção, SQLite no seu PC) ----------
var conexaoBanco = builder.Configuration.GetConnectionString("Banco") ?? builder.Configuration["DATABASE_URL"];
if (string.IsNullOrWhiteSpace(conexaoBanco) && !builder.Environment.IsDevelopment())
    throw new InvalidOperationException(
        "Banco não configurado: crie a variável de ambiente ConnectionStrings__Banco (dois sublinhados) " +
        "com a connection string do Neon. O SQLite local só é usado no seu PC.");
builder.Services.AddDbContext<BancoContexto>(o => o.UsarBanco(conexaoBanco));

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
    p.WithOrigins(origensPermitidas).AllowAnyHeader().WithMethods("GET", "POST", "PUT", "PATCH", "DELETE")));

// ---------- Limite de tentativas de login (padrão: 5 por minuto por IP) ----------
var tentativasPorMinuto = builder.Configuration.GetValue("TentativasLoginPorMinuto", 5);
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.AddPolicy("login", ctx => RateLimitPartition.GetFixedWindowLimiter(
        ctx.Connection.RemoteIpAddress?.ToString() ?? "?",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = tentativasPorMinuto, Window = TimeSpan.FromMinutes(1) }));
});

var app = builder.Build();

// Cria as tabelas na primeira vez e acrescenta colunas novas em bancos que já existem.
using (var escopo = app.Services.CreateScope())
    AtualizadorBanco.Atualizar(escopo.ServiceProvider.GetRequiredService<BancoContexto>(), auth, TimeProvider.System);

app.UseCors();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

// ---------- Endpoints ----------
app.MapGet("/", () => Results.Ok(new { status = "ok" })); // usado para "acordar" o Render

app.MapPost("/api/auth/login", (LoginRequest pedido, TokenService tokens) =>
        tokens.Login(pedido) is { } resposta ? Results.Ok(resposta) : Results.Unauthorized())
    .RequireRateLimiting("login");

app.MapearFaturas();
app.MapearLancamentos();
app.MapearResumo();
app.MapearUsuarios();

app.MapPost("/api/chat", async (ChatRequest pedido, ChatIa chat, CancellationToken ct) =>
        Comum.MesValido(pedido.Mes) && !string.IsNullOrWhiteSpace(pedido.Mensagem)
            ? Results.Ok(await chat.ConversarAsync(pedido, ct))
            : Results.BadRequest("Mês ou mensagem inválidos."))
    .RequireAuthorization();

app.Run();

public partial class Program; // permite testes de integração
