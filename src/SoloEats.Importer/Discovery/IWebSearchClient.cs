using System.Net;
using System.Text.Json;

namespace SoloEats.Importer.Discovery;

/// <summary>External web-search abstraction for recipe discovery (Google CSE / Bing compatible).</summary>
public interface IWebSearchClient
{
    bool IsConfigured { get; }
    Task<IReadOnlyList<string>> FindRecipeUrlsAsync(string query, int count, CancellationToken ct = default);
}

public sealed class WebSearchOptions
{
    public string? GoogleApiKey { get; set; }
    public string? GoogleCx { get; set; }
}

/// <summary>Google Programmable Search JSON API client.</summary>
public sealed class GoogleCustomSearchClient(HttpClient http, WebSearchOptions options) : IWebSearchClient
{
    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(options.GoogleApiKey) && !string.IsNullOrWhiteSpace(options.GoogleCx);

    public async Task<IReadOnlyList<string>> FindRecipeUrlsAsync(string query, int count, CancellationToken ct = default)
    {
        if (!IsConfigured) return [];

        var url = $"https://www.googleapis.com/customsearch/v1?key={options.GoogleApiKey}&cx={options.GoogleCx}" +
                  $"&q={Uri.EscapeDataString(query)}&num={Math.Clamp(count, 1, 10)}";
        using var doc = await JsonDocument.ParseAsync(await http.GetStreamAsync(url, ct), cancellationToken: ct);

        var urls = new List<string>();
        if (doc.RootElement.TryGetProperty("items", out var items) && items.ValueKind == JsonValueKind.Array)
            foreach (var item in items.EnumerateArray())
                if (item.TryGetProperty("link", out var link) && link.ValueKind == JsonValueKind.String)
                    urls.Add(link.GetString()!);
        return urls;
    }

}
