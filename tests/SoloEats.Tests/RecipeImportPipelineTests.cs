using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using SoloEats.Domain;
using SoloEats.DietEngine;
using SoloEats.Importer;
using SoloEats.Importer.Conversions;
using SoloEats.Importer.Extraction;
using SoloEats.Importer.Fetching;
using SoloEats.Infrastructure;
using SoloEats.Infrastructure.Seeding;

namespace SoloEats.Tests;

/// <summary>
/// End-to-end pipeline tests over the real seed data: compliant / minor-conflict /
/// rejected flows, dedupe, tombstone short-circuit.
/// </summary>
public class RecipeImportPipelineTests : IAsyncLifetime
{
    private readonly SoloEatsDbContext _db;
    private readonly RecipeImportPipeline _pipeline;
    private readonly StubFetcher _fetcher = new();
    private readonly StubLlm _llm = new();
    private const string UserId = "user-1";

    public RecipeImportPipelineTests()
    {
        var options = new DbContextOptionsBuilder<SoloEatsDbContext>()
            .UseInMemoryDatabase($"import-{Guid.NewGuid()}")
            .Options;
        _db = new SoloEatsDbContext(options);
        var factory = new SingleDbContextFactory(options);

        var resolver = new AliasResolver(new EfAliasIndex(factory));
        var engine = new DietaryRuleEngine(new EfRuleSetProvider(factory), resolver);

        var conversions = new UnitConversionService();
        var evaluator = new UserComplianceEvaluator(factory, engine, new CompositeRuleSetProvider(factory));
        _pipeline = new RecipeImportPipeline(
            factory,
            _fetcher,
            new SchemaOrgExtractor(),
            new LlmRecipeExtractor(_llm),
            conversions,
            resolver,
            engine,
            new SoloEats.Importer.Scaling.ServingSnapshotService(factory, resolver, conversions, new ServingScaler()),
            evaluator);
    }

    public async Task InitializeAsync()
    {
        await new DietSeeder(_db).ApplyAsync();
        _db.DietProfiles.Add(new DietProfile { UserId = UserId, Mode = DietMode.Vegetarian });
        await _db.SaveChangesAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private async Task<Guid> StartJobAsync(string url)
    {
        var job = new ImportJob { UserId = UserId, SourceUrl = url };
        _db.ImportJobs.Add(job);
        await _db.SaveChangesAsync();
        return job.Id;
    }

    [Fact]
    public async Task Compliant_recipe_is_saved_with_verdict_and_grams()
    {
        // One-Pan Tomato Pasta is fully compliant for a Vegetarian profile.
        _fetcher.Queue("https://test/pasta", await SchemaOrgExtractorTests.Fixture.ReadAsync("microdata-recipe.html"));

        var jobId = await StartJobAsync("https://test/pasta");
        await _pipeline.RunAsync(jobId);

        var job = await _db.ImportJobs.AsNoTracking().SingleAsync(j => j.Id == jobId);
        Assert.True(job.Status == ImportStatus.Done, $"Status={job.Status} Error={job.Error}");
        Assert.NotNull(job.RecipeId);

        var recipe = await _db.Recipes.Include(r => r.Ingredients).SingleAsync(r => r.Id == job.RecipeId);
        Assert.Equal("One-Pan Tomato Pasta", recipe.Title);
        Assert.Equal(VerdictType.Compliant, recipe.Verdict);
        Assert.All(recipe.Ingredients, i => Assert.True(i.Grams is > 0 or null));

        // Metric grams pass through exactly; volumetric units convert via overrides/density.
        Assert.Equal(200, recipe.Ingredients.Single(i => i.Name.Contains("pasta")).Grams!.Value, precision: 0);
        var oil = recipe.Ingredients.Single(i => i.Name.Contains("olive oil"));
        Assert.Equal(13.5, oil.Grams!.Value, precision: 0); // 1 tbsp ≈ 216 g/cup ÷ 16
    }

    [Fact]
    public async Task Noncompliant_recipe_creates_tombstone_and_short_circuits_refetch()
    {
        // Salmon is blacklisted for Vegetarian (category Meat) and primary by weight.
        _fetcher.Queue("https://test/salmon", await SchemaOrgExtractorTests.Fixture.ReadAsync("schemaorg-recipe.html"));

        var first = await StartJobAsync("https://test/salmon");
        await _pipeline.RunAsync(first);

        var rejectedJob = await _db.ImportJobs.AsNoTracking().SingleAsync(j => j.Id == first);
        Assert.Equal(ImportStatus.Rejected, rejectedJob.Status);
        Assert.Contains("salmon", rejectedJob.Error, StringComparison.OrdinalIgnoreCase);
        Assert.False(await _db.Recipes.AsNoTracking().AnyAsync(r => r.SourceUrl == "https://test/salmon"));

        // Second import of the same URL must short-circuit without fetching.
        var fetchCountBefore = _fetcher.FetchCount;
        var second = await StartJobAsync("https://test/salmon");
        await _pipeline.RunAsync(second);

        var secondJob = await _db.ImportJobs.AsNoTracking().SingleAsync(j => j.Id == second);
        Assert.Equal(ImportStatus.Rejected, secondJob.Status);
        Assert.Equal(fetchCountBefore, _fetcher.FetchCount); // no HTTP call
    }

    [Fact]
    public async Task Duplicate_import_updates_existing_entry()
    {
        _fetcher.Queue("https://test/veg", await SchemaOrgExtractorTests.Fixture.ReadAsync("microdata-recipe.html"));
        _fetcher.Queue("https://test/veg", await SchemaOrgExtractorTests.Fixture.ReadAsync("microdata-recipe.html"));

        var first = await StartJobAsync("https://test/veg");
        await _pipeline.RunAsync(first);
        var second = await StartJobAsync("https://test/veg");
        await _pipeline.RunAsync(second);

        var recipes = await _db.Recipes.AsNoTracking().Where(r => r.SourceUrl == "https://test/veg").ToListAsync();
        Assert.Single(recipes);
    }

    [Fact]
    public async Task Not_a_recipe_page_fails_with_paste_guidance()
    {
        _fetcher.Queue("https://test/news", await SchemaOrgExtractorTests.Fixture.ReadAsync("not-a-recipe.html"));

        var jobId = await StartJobAsync("https://test/news");
        await _pipeline.RunAsync(jobId);

        var job = await _db.ImportJobs.AsNoTracking().SingleAsync(j => j.Id == jobId);
        Assert.Equal(ImportStatus.Failed, job.Status);
        Assert.Contains("paste-recipe-text", job.Error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Paste_text_import_uses_llm_path()
    {
        _llm.Response = """
            {
              "title": "Chickpea Bowl",
              "servings": 1,
              "prepMinutes": 5,
              "cookMinutes": 10,
              "steps": ["Rinse chickpeas.", "Roast for 10 minutes."],
              "ingredients": [
                { "rawLine": "200 g chickpeas", "name": "chickpeas", "amount": 200, "unit": "g" },
                { "rawLine": "2 tbsp olive oil", "name": "olive oil", "amount": 2, "unit": "tbsp" }
              ]
            }
            """;

        var jobId = await StartJobAsync($"manual://{Guid.NewGuid():N}");
        await _pipeline.RunTextImportAsync(jobId, "some pasted text");

        var job = await _db.ImportJobs.AsNoTracking().SingleAsync(j => j.Id == jobId);
        Assert.Equal(ImportStatus.Done, job.Status);
        var recipe = await _db.Recipes.Include(r => r.Ingredients).SingleAsync(r => r.Id == job.RecipeId);
        Assert.Equal("Chickpea Bowl", recipe.Title);
        Assert.Equal(200, recipe.Ingredients.First(i => i.Name == "chickpeas").Grams);
    }

    private sealed class StubFetcher : IRecipePageFetcher
    {
        private readonly Queue<(string Url, string Html)> _pages = new();

        public int FetchCount { get; private set; }

        public void Queue(string url, string html) => _pages.Enqueue((url, html));

        public Task<RecipePage> FetchAsync(string url, CancellationToken ct = default)
        {
            FetchCount++;
            var page = _pages.Dequeue();
            Assert.Equal(page.Url, url);
            return Task.FromResult(new RecipePage(page.Url, page.Html));
        }
    }

    private sealed class StubLlm : ILlmClient
    {
        public string? Response { get; set; }

        public bool IsConfigured => true;

        public Task<string?> CompleteJsonAsync(string systemPrompt, string userPrompt, CancellationToken ct = default) =>
            Task.FromResult(Response);
    }


}
