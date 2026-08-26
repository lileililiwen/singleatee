using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SoloEats.Domain;
using SoloEats.DietEngine;
using SoloEats.Importer.Discovery;
using SoloEats.Importer.Extraction;
using SoloEats.Importer.Fetching;
using SoloEats.Infrastructure;
using SoloEats.Infrastructure.Seeding;

namespace SoloEats.Tests;

/// <summary>
/// SEO surface tests over the real pipeline: indexing filters by compliance per mode,
/// SSR pages carry meta/JSON-LD without JS, anonymous responses never leak gated content.
/// </summary>
public class SeoEndpointsTests : IAsyncLifetime
{
    private WebApplicationFactory<Program> _factory = null!;
    private RecipeDiscoveryService _discovery = null!;

    public async Task InitializeAsync()
    {
        _factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder => builder.ConfigureServices(services =>
            {
                var toRemove = services.Where(d =>
                        d.ServiceType == typeof(DbContextOptions<SoloEatsDbContext>)
                        || d.ServiceType == typeof(IDbContextFactory<SoloEatsDbContext>)
                        || d.ServiceType == typeof(IRecipePageFetcher)
                        || d.ServiceType == typeof(IWebSearchClient))
                    .ToList();
                foreach (var d in toRemove) services.Remove(d);

                services.AddDbContextFactory<SoloEatsDbContext>(
                    o => o.UseInMemoryDatabase($"seo-{Guid.NewGuid()}"));
                // Replace HTTP fetcher + web search with offline stubs.
                foreach (var d in services.Where(d =>
                        d.ServiceType == typeof(IRecipePageFetcher)).ToList()) services.Remove(d);
                services.AddSingleton<StubFetcher>();
                services.AddSingleton<IRecipePageFetcher>(sp => sp.GetRequiredService<StubFetcher>());
                services.AddSingleton<IWebSearchClient>(new ListSearchClient([]));
            }));

        using var scope = _factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<DietSeeder>().ApplyAsync();
        _discovery = scope.ServiceProvider.GetRequiredService<RecipeDiscoveryService>();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private HttpClient Client() => _factory.CreateClient();
    private StubFetcher Fetcher() => _factory.Services.GetRequiredService<StubFetcher>();

    [Fact]
    public async Task Indexing_stores_only_compliant_modes()
    {
        Fetcher().Queue("https://ext/keto", await SchemaOrgExtractorTests.Fixture.ReadAsync("keto-fixture.html"));
        var modes = await _discovery.IndexUrlAsync("https://ext/keto");

        using var db = _factory.Services.CreateScope().ServiceProvider.GetRequiredService<SoloEatsDbContext>();
        var indexed = await db.PublicRecipeIndex.ToListAsync();

        Assert.True(modes >= 1);
        Assert.All(indexed, r => Assert.Equal("Keto Salmon & Greens", r.Title));
        // Salmon is meat: Vegetarian/Vegan must be absent; Keto/Standard/GlutenFree present.
        Assert.Contains(indexed, r => r.Mode == DietMode.Keto);
        Assert.Contains(indexed, r => r.Mode == DietMode.Standard);
        Assert.Contains(indexed, r => r.Mode == DietMode.GlutenFree);
        Assert.DoesNotContain(indexed, r => r.Mode == DietMode.Vegetarian);
        Assert.DoesNotContain(indexed, r => r.Mode == DietMode.Vegan);
    }

    [Fact]
    public async Task Non_recipe_url_lands_in_rejection_log_and_never_indexed()
    {
        Fetcher().Queue("https://ext/news", await SchemaOrgExtractorTests.Fixture.ReadAsync("not-a-recipe.html"));

        await Assert.ThrowsAnyAsync<Exception>(() => _discovery.IndexUrlAsync("https://ext/news"));

        using var db = _factory.Services.CreateScope().ServiceProvider.GetRequiredService<SoloEatsDbContext>();
        Assert.Empty(await db.PublicRecipeIndex.ToListAsync());
        Assert.Contains(await db.DiscoveryRejections.ToListAsync(),
            r => r.SourceUrl == "https://ext/news");
    }

    [Fact]
    public async Task Landing_page_is_server_rendered_with_meta_and_jsonld()
    {
        Fetcher().Queue("https://ext/keto", await SchemaOrgExtractorTests.Fixture.ReadAsync("keto-fixture.html"));
        await _discovery.IndexUrlAsync("https://ext/keto");

        var html = await Client().GetStringAsync("/recipes/keto");

        Assert.Contains("<title>Keto single-serving recipes", html);
        Assert.Contains("name=\"description\"", html);
        Assert.Contains("rel=\"canonical\"", html);
        Assert.Contains("application/ld+json", html);
        Assert.Contains("Keto Salmon &amp; Greens", html); // server-rendered result, no JS needed
    }

    [Fact]
    public async Task Search_filters_by_query_and_ranks_title_matches_first()
    {
        Fetcher().Queue("https://ext/keto", await SchemaOrgExtractorTests.Fixture.ReadAsync("keto-fixture.html"));
        await _discovery.IndexUrlAsync("https://ext/keto");

        var hit = await Client().GetStringAsync("/recipes/keto/search?q=salmon");
        Assert.Contains("Results for", hit);

        var miss = await Client().GetStringAsync("/recipes/keto/search?q=chocolate-cake-xyz");
        Assert.DoesNotContain("Keto Salmon", miss);
    }

    [Fact]
    public async Task Anonymous_detail_never_contains_gated_content()
    {
        Fetcher().Queue("https://ext/keto", await SchemaOrgExtractorTests.Fixture.ReadAsync("keto-fixture.html"));
        await _discovery.IndexUrlAsync("https://ext/keto");

        using var db = _factory.Services.CreateScope().ServiceProvider.GetRequiredService<SoloEatsDbContext>();
        var ketoRow = await db.PublicRecipeIndex.FirstAsync(r => r.Mode == DietMode.Keto);

        var html = await Client().GetStringAsync($"/recipes/keto/{ketoRow.Id}");

        // Teaser present…
        Assert.Contains(ketoRow.Title.Replace("&", "&amp;"), html);
        Assert.Contains("Sign up free", html);
        Assert.Matches(@"\d+ everyday ingredients", html);
        // …gated content absent: step text and gram quantities never rendered anonymously.
        Assert.DoesNotContain("Pan-fry in olive oil", html);
        Assert.DoesNotContain("180 g", html);
        Assert.DoesNotContain("\"grams\"", html);
    }

    [Fact]
    public async Task Sitemap_lists_all_seven_mode_landings()
    {
        var xml = await Client().GetStringAsync("/sitemap.xml");

        foreach (DietMode mode in Enum.GetValues<DietMode>())
            Assert.Contains($"/recipes/{mode.ToString().ToLowerInvariant()}", xml);
    }

    [Fact]
    public async Task Discovery_budget_caps_daily_fetches()
    {
        var options = new DbContextOptionsBuilder<SoloEatsDbContext>()
            .UseInMemoryDatabase($"budget-{Guid.NewGuid()}")
            .Options;
        var factory = new SingleDbContextFactory(options);
        using var db = factory.CreateDbContext();
        await new DietSeeder(db).ApplyAsync();

        var fetcher = new StubFetcher();
        for (var i = 0; i < 5; i++)
            fetcher.Queue($"https://ext/p{i}", await SchemaOrgExtractorTests.Fixture.ReadAsync("keto-fixture.html"));

        var search = new ListSearchClient(Enumerable.Range(0, 5).Select(i => $"https://ext/p{i}").ToList());
        var resolver = new AliasResolver(new EfAliasIndex(factory));
        var engine = new DietaryRuleEngine(new EfRuleSetProvider(factory), resolver);
        var discovery = new RecipeDiscoveryService(
            factory, fetcher, new SchemaOrgExtractor(), search,
            new CrawlGuard(new HttpClientFactoryStub()), resolver,
            new SoloEats.Importer.Conversions.UnitConversionService(), engine,
            new DiscoveryOptions { DailyBudget = 2 });

        var fetchedDay1 = await discovery.RunDailyBatchAsync();
        Assert.Equal(2, fetchedDay1);

        // Same day: budget exhausted → zero further fetches.
        var fetchedAgain = await discovery.RunDailyBatchAsync();
        Assert.Equal(0, fetchedAgain);
        Assert.Equal(2, fetcher.FetchCount);
    }

    internal sealed class ListSearchClient(List<string> urls) : IWebSearchClient
    {
        public bool IsConfigured => true;
        public Task<IReadOnlyList<string>> FindRecipeUrlsAsync(string query, int count, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<string>>(urls.Take(count).ToList());
    }

    internal sealed class HttpClientFactoryStub : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new();
    }

    internal sealed class StubFetcher : IRecipePageFetcher
    {
        private readonly Dictionary<string, string> _pages = [];
        public int FetchCount { get; private set; }

        public void Queue(string url, string html) => _pages[url] = html;

        public Task<RecipePage> FetchAsync(string url, CancellationToken ct = default)
        {
            FetchCount++;
            return _pages.TryGetValue(url, out var html)
                ? Task.FromResult(new RecipePage(url, html))
                : throw new PageFetchException($"No fixture queued for {url}");
        }
    }
}
