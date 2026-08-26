using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace SoloEats.Importer.Extraction;

/// <summary>OpenAI-compatible chat-completions client returning JSON object content.</summary>
public sealed class OpenAiCompatibleLlmClient(HttpClient http, LlmOptions options, ILogger<OpenAiCompatibleLlmClient>? logger = null) : ILlmClient
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public bool IsConfigured => !string.IsNullOrWhiteSpace(options.ApiKey);

    public async Task<string?> CompleteJsonAsync(string systemPrompt, string userPrompt, CancellationToken ct = default)
    {
        if (!IsConfigured)
            throw new InvalidOperationException("LLM is not configured (Llm:ApiKey missing).");

        var payload = new
        {
            model = options.Model,
            messages = new object[]
            {
                new { role = "system", content = systemPrompt },
                new { role = "user", content = userPrompt },
            },
            response_format = new { type = "json_object" },
            temperature = 0.2,
        };

        using var request = new HttpRequestMessage(HttpMethod.Post, $"{options.BaseUrl.TrimEnd('/')}/chat/completions")
        {
            Content = new StringContent(JsonSerializer.Serialize(payload, JsonOptions), Encoding.UTF8, "application/json"),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", options.ApiKey);

        var response = await http.SendAsync(request, ct);
        if (!response.IsSuccessStatusCode)
        {
            logger?.LogWarning("LLM call failed: {Status}", response.StatusCode);
            return null;
        }

        var body = await response.Content.ReadFromJsonAsync<LlmResponse>(JsonOptions, ct);
        return body?.Choices?.FirstOrDefault()?.Message?.Content;
    }

    private sealed record LlmResponse(LlmChoice[]? Choices);
    private sealed record LlmChoice(LlmMessage? Message);
    private sealed record LlmMessage(string? Content);
}

public sealed class LlmOptions
{
    public string? ApiKey { get; set; }
    public string BaseUrl { get; set; } = "https://api.openai.com/v1";
    public string Model { get; set; } = "gpt-4o-mini";
}
