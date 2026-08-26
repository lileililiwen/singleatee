using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SoloEats.Domain;
using SoloEats.DietEngine;
using SoloEats.Importer.Extraction;
using SoloEats.Importer.Fetching;
using SoloEats.Infrastructure;

namespace SoloEats.Importer.Discovery;

public sealed class DiscoveryOptions
{
    /// <summary>Maximum URLs fetched per calendar day (cost control).</summary>
    public int DailyBudget { get; set; } = 200;

    /// <summary>Seed sitemaps of well-known recipe sites (polite, robots-compliant crawl).</summary>
    public string[] SeedSitemaps { get; set; } =
    [
        "https://www.bbcgoodfood.com/sitemap.xml",
        "https://www.simplyrecipes.com/sitemap.xml",
        "https://www.loveandlemons.com/sitemap.xml",
        "https://www.budgetbytes.com/sitemap_index.xml",
        "https://cookieandkate.com/sitemap_index.xml",
    ];

    /// <summary>Per-mode discovery queries for the search API path.</summary>
    public string[] Queries { get; set; } =
    [
        "easy keto dinner recipe for one",
        "mediterranean single serving dinner",
        "vegan one person meal",
        "vegetarian dinner for one",
        "gluten free single serving recipe",
        "low fodmap one person meal",
    ];
}

/// <summary>
/// Discovery + indexing pipeline: find candidate URLs (search API + seed sitemaps),
/// fetch politely within the daily budget, parse, validate against every diet mode,
/// and index only compliant results. Everything else lands in the rejection log.
/// </summary>
public sealed partial class RecipeDiscoveryService(
    IDbContextFactory<SoloEatsDbContext> factory,
    IRecipePageFetcher fetcher,
    IRecipeExtractor extractor,
    IWebSearchClient search,
    CrawlGuard guard,
    IIngredientResolver resolver,
    SoloEats.Importer.Conversions.UnitConversionService conversions,
    IDietaryRuleEngine engine,
    DiscoveryOptions options,
    ILogger<RecipeDiscoveryService>? logger = null)
{
    private static readonly DietMode[] AllModes = Enum.GetValues<DietMode>();

    /// <summary>Runs one discovery batch. Returns the number of URLs fetched.</summary>
    public async Task<int> RunDailyBatchAsync(CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        // Budget accounting: one row per day.
        var log = await db.DiscoveryRunLogs.FirstOrDefaultAsync(l => l.Day == today, ct);
        if (log is null)
        {
            log = new DiscoveryRunLog { Day = today };
            db.DiscoveryRunLogs.Add(log);
            await db.SaveChangesAsync(ct);
        }
        var remainingBudget = options.DailyBudget - log.UrlsFetched;
        if (remainingBudget <= 0) return 0;

        // 1. Gather candidate URLs.
        var candidates = new List<string>();
        foreach (var query in options.Queries.Take(3))
        {
            candidates.AddRange(await search.FindRecipeUrlsAsync(query, count: 5, ct));
            if (candidates.Count >= remainingBudget) break;
        }
        foreach (var seed in options.SeedSitemaps.Take(2))
        {
            candidates.AddRange(await SitemapUrlsAsync(seed, remainingBudget, ct));
            if (candidates.Count >= remainingBudget) break;
        }

        // 2. Fetch + index within budget.
        var fetched = 0;
        foreach (var url in candidates.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (fetched >= remainingBudget) break;
            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)) continue;
            if (!await guard.IsAllowedAsync(uri, ct)) continue;

            await guard.WaitForSlotAsync(uri, ct);
            try
            {
                await IndexUrlAsync(url, ct);
                fetched++;
                log.UrlsFetched++;
            }
            catch (Exception e) when (e is PageFetchException or ExtractionException or InvalidOperationException)
            {
                await RecordRejectionAsync(db, url, e.Message, ct);
                fetched++;
                log.UrlsFetched++;
            }
        }

        await db.SaveChangesAsync(ct);
        logger?.LogInformation("Discovery batch: {Fetched} URLs fetched, budget {Remaining} left today", fetched, remainingBudget - fetched);
        return fetched;
    }

    /// <summary>Fetches one URL and indexes it under every diet mode it complies with.</summary>
    public async Task<int> IndexUrlAsync(string url, CancellationToken ct = default)
    {
        try
        {
            return await IndexUrlCoreAsync(url, ct);
        }
        catch (Exception e) when (e is PageFetchException or ExtractionException)
        {
            await using var db = await factory.CreateDbContextAsync(ct);
            await RecordRejectionAsync(db, url, e.Message, ct);
            throw;
        }
    }

    private async Task<int> IndexUrlCoreAsync(string url, CancellationToken ct)
    {
        var page = await fetcher.FetchAsync(url, ct);
        var extracted = await extractor.ExtractAsync(page, ct)
                         ?? throw new ExtractionException("not a recipe");

        // Convert ingredient lines to grams once.
        var ingredients = extracted.Ingredients
            .Select(i =>
            {
                var resolution = resolver.Resolve(i.Name);
                return (
                    Name: resolution.CanonicalName ?? i.Name.Trim(),
                    Grams: conversions.ToGrams(i.Amount, i.Unit, resolution.CanonicalName ?? i.Name, resolution.Category),
                    Category: resolution.Category);
            })
            .Where(i => i.Grams is > 0)
            .ToList();

        var parsed = ingredients.Select(i => new ParsedIngredient(i.Name, i.Grams!.Value)).ToList();
        var totalMinutes = (extracted.PrepMinutes ?? 10) + (extracted.CookMinutes ?? 20);
        var slug = SlugGenerator.FromTitle(extracted.Title);

        await using var db = await factory.CreateDbContextAsync(ct);
        var indexedModes = 0;
        foreach (var mode in AllModes)
        {
            var verdict = await engine.EvaluateAsync(mode, parsed, personalBlacklistIngredientIds: null, ct);
            if (verdict.Type != VerdictType.Compliant) continue;

            var existing = await db.PublicRecipeIndex
                .FirstOrDefaultAsync(r => r.Mode == mode && r.SourceUrl == url, ct);

            var summary = BuildSummary(extracted.Title, ingredients.Count, totalMinutes, mode);
            if (existing is null)
            {
                db.PublicRecipeIndex.Add(new PublicRecipeIndex
                {
                    SourceUrl = url,
                    Mode = mode,
                    Slug = $"{slug}-{indexedModes}", // disambiguate multi-mode duplicates
                    Title = extracted.Title,
                    Summary = summary,
                    IngredientCount = ingredients.Count,
                    TotalMinutes = totalMinutes,
                    StepsJson = JsonSerializer.Serialize(extracted.Steps),
                    IngredientsJson = JsonSerializer.Serialize(
                        ingredients.Select(i => new { name = i.Name, grams = Math.Round(i.Grams!.Value, 1) })),
                    RelevanceScore = 1.0 + (ingredients.Count >= 4 ? 0.2 : 0),
                });
            }
            else
            {
                existing.Title = extracted.Title;
                existing.Summary = summary;
                existing.IngredientCount = ingredients.Count;
                existing.TotalMinutes = totalMinutes;
                existing.StepsJson = JsonSerializer.Serialize(extracted.Steps);
                existing.IngredientsJson = JsonSerializer.Serialize(
                    ingredients.Select(i => new { name = i.Name, grams = Math.Round(i.Grams!.Value, 1) }));
                existing.IndexedAtUtc = DateTimeOffset.UtcNow;
            }
            indexedModes++;
        }
        await db.SaveChangesAsync(ct);
        return indexedModes;
    }

    internal static string BuildSummary(string title, int ingredientCount, int minutes, DietMode mode) =>
        $"A {mode.ToString().ToLowerInvariant()}-friendly single-serving take on {title}: " +
        $"{ingredientCount} ingredients, ready in about {minutes} minutes.";

    private static async Task RecordRejectionAsync(SoloEatsDbContext db, string url, string reason, CancellationToken ct)
    {
        db.DiscoveryRejections.Add(new DiscoveryRejection { SourceUrl = url, Reason = reason[..Math.Min(reason.Length, 512)] });
        await db.SaveChangesAsync(ct);
    }

    private async Task<List<string>> SitemapUrlsAsync(string sitemapUrl, int take, CancellationToken ct)
    {
        var urls = new List<string>();
        try
        {
            using var http = CreateRawClient();
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(10));

            var xml = await http.GetStringAsync(sitemapUrl, cts.Token);
            foreach (Match m in LocRegex().Matches(xml))
            {
                var loc = WebUtility.HtmlDecode(m.Groups[1].Value);
                if (loc.Contains("/recipe", StringComparison.OrdinalIgnoreCase) &&
                    !loc.Contains("sitemap", StringComparison.OrdinalIgnoreCase))
                    urls.Add(loc);
                if (urls.Count >= take) break;
            }
        }
        catch
        {
            // Seed sites are best-effort.
        }
        return urls;
    }

    private HttpClient CreateRawClient()
    {
        var http = new HttpClient(new SocketsHttpHandler { AutomaticDecompression = DecompressionMethods.All });
        http.DefaultRequestHeaders.UserAgent.ParseAdd("SoloEatsBot (+https://soloates.example/bot)");
        http.Timeout = TimeSpan.FromSeconds(15);
        return http;
    }

    [GeneratedRegex(@"<loc>\s*(.*?)\s*</loc>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex LocRegex();
}
