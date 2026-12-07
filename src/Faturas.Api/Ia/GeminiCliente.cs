using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace Faturas.Api.Ia;

public class GeminiOptions
{
    /// <summary>Chave da API do Google AI Studio. Fica só no servidor (variável Gemini__ChaveApi).</summary>
    public string ChaveApi { get; set; } = "";
    /// <summary>Modelo a usar. Veja os disponíveis em https://ai.google.dev/gemini-api/docs/models</summary>
    public string Modelo { get; set; } = "gemini-flash-latest";
}

/// <summary>
/// Fala com a API do Gemini. Recebe um texto (prompt) e devolve o JSON que a IA respondeu.
/// Usado pelo analisador de faturas e pelo chat.
/// </summary>
public class GeminiCliente(HttpClient http, IOptions<GeminiOptions> opcoes)
{
    private readonly GeminiOptions _opcoes = opcoes.Value;

    public bool Configurado => !string.IsNullOrWhiteSpace(_opcoes.ChaveApi);

    public async Task<string> GerarJsonAsync(string prompt, CancellationToken ct = default)
    {
        if (!Configurado)
            throw new InvalidOperationException("Chave do Gemini não configurada.");

        var corpo = new
        {
            contents = new[] { new { parts = new[] { new { text = prompt } } } },
            generationConfig = new { responseMimeType = "application/json", temperature = 0.2 }
        };

        using var pedido = new HttpRequestMessage(HttpMethod.Post,
            $"https://generativelanguage.googleapis.com/v1beta/models/{_opcoes.Modelo}:generateContent")
        {
            Content = JsonContent.Create(corpo)
        };
        pedido.Headers.Add("x-goog-api-key", _opcoes.ChaveApi);

        using var resposta = await http.SendAsync(pedido, ct);
        resposta.EnsureSuccessStatusCode();

        using var json = await JsonDocument.ParseAsync(await resposta.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
        return json.RootElement.GetProperty("candidates")[0]
                   .GetProperty("content").GetProperty("parts")[0].GetProperty("text").GetString()
               ?? throw new InvalidOperationException("Resposta vazia da IA.");
    }
}
