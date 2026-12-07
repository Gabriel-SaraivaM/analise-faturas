using System.Globalization;
using Faturas.Web;
using Faturas.Web.Services;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;

// Datas, números e moeda sempre no padrão brasileiro.
CultureInfo.DefaultThreadCurrentCulture = CultureInfo.DefaultThreadCurrentUICulture = new CultureInfo("pt-BR");

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

// Endereço da API: wwwroot/appsettings.json (local) e appsettings.Production.json (GitHub Pages).
var apiBaseUrl = builder.Configuration["ApiBaseUrl"]
    ?? throw new InvalidOperationException("Configure ApiBaseUrl em wwwroot/appsettings.json");

builder.Services.AddScoped<Sessao>();
builder.Services.AddScoped(_ => new HttpClient { BaseAddress = new Uri(apiBaseUrl.TrimEnd('/') + "/") });
builder.Services.AddScoped<ApiCliente>();
builder.Services.AddScoped<EstadoMes>();
builder.Services.AddScoped<ChatEstado>();

await builder.Build().RunAsync();
