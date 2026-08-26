namespace SoloEats.Importer.Fetching;

public sealed record RecipePage(string Url, string Html);

/// <summary>Fetches a recipe page's HTML for parsing.</summary>
public interface IRecipePageFetcher
{
    Task<RecipePage> FetchAsync(string url, CancellationToken ct = default);
}

public sealed class PageFetchException(string message) : Exception(message);

/// <summary>
/// HTTP fetcher with rotating user agents, a hard timeout, and block/paywall detection.
/// </summary>
public sealed class HttpRecipePageFetcher(HttpClient http) : IRecipePageFetcher
{
    private static readonly string[] UserAgents =
    [
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/124.0 Safari/537.36",
        "Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/17.4 Safari/605.1.15",
        "Mozilla/5.0 (X11; Linux x86_64; rv:125.0) Gecko/20100101 Firefox/125.0",
    ];

    private static readonly string[] BlockMarkers =
    [
        "access denied", "captcha", "are you a robot", "verify you are human",
        "subscribe to continue", "subscription required", "paywall", "create an account to continue reading",
    ];

    public async Task<RecipePage> FetchAsync(string url, CancellationToken ct = default)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(TimeSpan.FromSeconds(15));

        HttpResponseMessage response;
        try
        {
            var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.UserAgent.ParseAdd(UserAgents[Random.Shared.Next(UserAgents.Length)]);
            request.Headers.Accept.ParseAdd("text/html,application/xhtml+xml");
            response = await http.SendAsync(request, cts.Token);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new PageFetchException("The site took too long to respond.");
        }
        catch (HttpRequestException e)
        {
            throw new PageFetchException($"Could not reach the site: {e.Message}");
        }

        if ((int)response.StatusCode is 403 or 429 or 401)
            throw new PageFetchException("The site blocked automated access. Try the paste-recipe-text option instead.");

        if (!response.IsSuccessStatusCode)
            throw new PageFetchException($"The site returned {(int)response.StatusCode} {response.StatusCode}.");

        var html = await response.Content.ReadAsStringAsync(ct);
        if (LooksBlocked(html))
            throw new PageFetchException("The page looks like a paywall or bot check. Try the paste-recipe-text option instead.");

        return new RecipePage(url, html);
    }

    internal static bool LooksBlocked(string html)
    {
        if (html.Length < 512) return true;
        return BlockMarkers.Any(m => html.Contains(m, StringComparison.OrdinalIgnoreCase));
    }
}
