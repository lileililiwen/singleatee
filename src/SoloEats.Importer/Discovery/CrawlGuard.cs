using System.Net;
using System.Text.RegularExpressions;

namespace SoloEats.Importer.Discovery;

/// <summary>
/// Polite crawling guardrails: robots.txt compliance and per-host rate limiting.
/// robots.txt is fetched once per host and cached for the process lifetime.
/// </summary>
public sealed class CrawlGuard(IHttpClientFactory httpClientFactory)
{
    private const string UserAgentToken = "SoloEatsBot";

    private readonly Dictionary<string, IReadOnlyList<(string Path, bool Disallow)>> _robots = new();
    private readonly Dictionary<string, DateTimeOffset> _nextAllowedAt = new();
    private static readonly TimeSpan HostInterval = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan RobotsLifetime = TimeSpan.FromHours(12);

    public async Task<bool> IsAllowedAsync(Uri url, CancellationToken ct = default)
    {
        var rules = await GetRobotsAsync(new Uri(url.GetLeftPart(UriPartial.Authority)), ct);
        var path = url.AbsolutePath;

        // Most-specific (longest) matching rule wins, per robots spec convention.
        (string Path, bool Disallow)? best = null;
        foreach (var rule in rules)
        {
            if (!path.StartsWith(rule.Path, StringComparison.OrdinalIgnoreCase)) continue;
            if (best is null || rule.Path.Length > best.Value.Path.Length) best = rule;
        }
        return best is not { Disallow: true };
    }

    /// <summary>Waits until the host's rate-limit window allows the next request.</summary>
    public async Task WaitForSlotAsync(Uri url, CancellationToken ct = default)
    {
        var host = url.Host;
        while (_nextAllowedAt.TryGetValue(host, out var next) && next > DateTimeOffset.UtcNow)
            await Task.Delay(next - DateTimeOffset.UtcNow, ct);
        _nextAllowedAt[host] = DateTimeOffset.UtcNow + HostInterval;
    }

    private async Task<IReadOnlyList<(string Path, bool Disallow)>> GetRobotsAsync(Uri origin, CancellationToken ct)
    {
        if (_robots.TryGetValue(origin.Host, out var cached)) return cached;

        var rules = new List<(string, bool)>();
        try
        {
            using var http = httpClientFactory.CreateClient("crawl");
            http.DefaultRequestHeaders.UserAgent.ParseAdd(UserAgentToken);
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(5));

            var text = await http.GetStringAsync($"{origin}/robots.txt", cts.Token);
            var appliesToUs = false;
            foreach (var rawLine in text.Split('\n'))
            {
                var line = rawLine.Split('#')[0].Trim();
                if (line.Length == 0) continue;
                var idx = line.IndexOf(':');
                if (idx <= 0) continue;
                var key = line[..idx].Trim().ToLowerInvariant();
                var value = line[(idx + 1)..].Trim();

                if (key == "user-agent") appliesToUs = value == "*" || value.Equals(UserAgentToken, StringComparison.OrdinalIgnoreCase);
                else if (appliesToUs && key == "disallow" && value.Length > 0)
                    rules.Add((value, true));
            }
        }
        catch
        {
            // Unreachable/absent robots.txt → crawl allowed by convention.
        }

        // Normalize wildcard-free prefixes only; ignore patterns we cannot honor exactly.
        var normalized = rules
            .Where(r => !r.Item1.Contains('*'))
            .Select(r => (r.Item1.EndsWith('/') ? r.Item1 : r.Item1, true))
            .ToList();

        _robots[origin.Host] = normalized;
        _ = Task.Delay(RobotsLifetime).ContinueWith(_ => _robots.Remove(origin.Host));
        return normalized;
    }
}

public static partial class SlugGenerator
{
    [GeneratedRegex(@"[^a-z0-9\s-]")]
    private static partial Regex BadCharsRegex();

    [GeneratedRegex(@"\s+")]
    private static partial Regex SpacesRegex();

    public static string FromTitle(string title)
    {
        var slug = SpacesRegex().Replace(BadCharsRegex().Replace(title.ToLowerInvariant(), " "), " ").Trim();
        slug = slug.Replace(' ', '-');
        return slug.Length <= 80 ? slug : slug[..80].TrimEnd('-');
    }
}
