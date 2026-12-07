using Faturas.Web;
using Faturas.Web.Services;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

// Endereço da API: wwwroot/appsettings.json (local) e appsettings.Production.json (GitHub Pages).
var apiBaseUrl = builder.Configuration["ApiBaseUrl"]
    ?? throw new InvalidOperationException("Configure ApiBaseUrl em wwwroot/appsettings.json");

builder.Services.AddScoped<Sessao>();
builder.Services.AddScoped(_ => new HttpClient { BaseAddress = new Uri(apiBaseUrl.TrimEnd('/') + "/") });
builder.Services.AddScoped<ApiCliente>();

await builder.Build().RunAsync();
