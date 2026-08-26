using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SoloEats.Domain;
using SoloEats.DietEngine;
using SoloEats.Importer.Extraction;
using SoloEats.Importer.Fetching;

namespace SoloEats.Tests;

/// <summary>
/// API-level import flow: register → profile → POST /api/imports/ → poll → library.
/// The HTTP fetcher is stubbed so no network access happens.
/// </summary>
public class ImportApiTests
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    [Fact]
    public async Task Full_import_flow_via_api()
    {
        await using var factory = new TestAppFactory();
        var client = factory.CreateClient();

        // Register + complete profile.
        var email = $"u{Guid.NewGuid():N}@test.dev";
        var token = ((await (await client.PostAsJsonAsync("/api/auth/register", new { email, password = "test-password-1" }))
            .Content.ReadFromJsonAsync<JsonElement>(Json)).GetProperty("token")).GetString()!;
        client.DefaultRequestHeaders.Authorization = new("Bearer", token);
        (await client.PutAsJsonAsync("/api/me/profile", new { mode = "Vegan", preference = "None", dailyCalorieTarget = (int?)null }))
            .EnsureSuccessStatusCode();

        // Import a compliant vegan recipe.
        var html = await SchemaOrgExtractorTests.Fixture.ReadAsync("microdata-recipe.html");
        factory.Fetcher.Queue("https://test/pasta", html);

        var accepted = await client.PostAsJsonAsync("/api/imports/", new { url = "https://test/pasta" });
        Assert.True(accepted.StatusCode == HttpStatusCode.Accepted,
            $"{(int)accepted.StatusCode}: {await accepted.Content.ReadAsStringAsync()}");
        var job = await accepted.Content.ReadFromJsonAsync<JsonElement>(Json);
        var jobId = job.GetProperty("id").GetString()!;

        // Inline queue completes synchronously; status is already Done.
        var status = await (await client.GetAsync($"/api/imports/{jobId}")).Content.ReadFromJsonAsync<JsonElement>(Json);
        Assert.Equal("Done", status.GetProperty("status").GetString());
        var recipeId = status.GetProperty("recipeId").GetInt32();

        // Library contains the recipe with verdict.
        var recipe = await (await client.GetAsync($"/api/recipes/{recipeId}")).Content.ReadFromJsonAsync<JsonElement>(Json);
        Assert.Equal("One-Pan Tomato Pasta", recipe.GetProperty("title").GetString());
        Assert.Equal("Compliant", recipe.GetProperty("verdict").GetString());

        // Dedupe: re-import updates instead of duplicating.
        factory.Fetcher.Queue("https://test/pasta", html);
        var second = await client.PostAsJsonAsync("/api/imports/", new { url = "https://test/pasta" });
        var secondJob = await second.Content.ReadFromJsonAsync<JsonElement>(Json);
        var secondRecipeId = (await (await client.GetAsync($"/api/imports/{secondJob.GetProperty("id").GetString()}"))
            .Content.ReadFromJsonAsync<JsonElement>(Json)).GetProperty("recipeId").GetInt32();
        Assert.Equal(recipeId, secondRecipeId);

        // Library list shows exactly one entry.
        var library = await (await client.GetAsync("/api/recipes")).Content.ReadFromJsonAsync<JsonElement[]>(Json) ?? [];
        Assert.Single(library);

        // Delete works.
        var delete = await client.DeleteAsync($"/api/recipes/{recipeId}");
        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
    }

    [Fact]
    public async Task Rejected_import_surfaces_reason_and_no_library_entry()
    {
        await using var factory = new TestAppFactory();
        var client = factory.CreateClient();

        var email = $"u{Guid.NewGuid():N}@test.dev";
        var token = ((await (await client.PostAsJsonAsync("/api/auth/register", new { email, password = "test-password-1" }))
            .Content.ReadFromJsonAsync<JsonElement>(Json)).GetProperty("token")).GetString()!;
        client.DefaultRequestHeaders.Authorization = new("Bearer", token);
        (await client.PutAsJsonAsync("/api/me/profile", new { mode = "Keto", preference = "None", dailyCalorieTarget = (int?)null }))
            .EnsureSuccessStatusCode();

        // Pasta-heavy recipe violates Keto.
        var html = await SchemaOrgExtractorTests.Fixture.ReadAsync("microdata-recipe.html");
        factory.Fetcher.Queue("https://test/pasta-keto", html);

        var accepted = await client.PostAsJsonAsync("/api/imports/", new { url = "https://test/pasta-keto" });
        var job = await accepted.Content.ReadFromJsonAsync<JsonElement>(Json);
        var status = await (await client.GetAsync($"/api/imports/{job.GetProperty("id").GetString()}"))
            .Content.ReadFromJsonAsync<JsonElement>(Json);

        Assert.Equal("Rejected", status.GetProperty("status").GetString());
        Assert.Contains("pasta", status.GetProperty("error").GetString(), StringComparison.OrdinalIgnoreCase);

        var library = await (await client.GetAsync("/api/recipes")).Content.ReadFromJsonAsync<JsonElement[]>(Json) ?? [];
        Assert.Empty(library);
    }

    [Fact]
    public async Task Servings_endpoint_scales_linear_and_seasoning_differently()
    {
        await using var factory = new TestAppFactory();
        var client = factory.CreateClient();

        var email = $"u{Guid.NewGuid():N}@test.dev";
        var token = ((await (await client.PostAsJsonAsync("/api/auth/register", new { email, password = "test-password-1" }))
            .Content.ReadFromJsonAsync<JsonElement>(Json)).GetProperty("token")).GetString()!;
        client.DefaultRequestHeaders.Authorization = new("Bearer", token);
        (await client.PutAsJsonAsync("/api/me/profile", new { mode = "Standard", preference = "None", dailyCalorieTarget = (int?)null }))
            .EnsureSuccessStatusCode();

        // 200 g pasta + 1 tbsp olive oil at 2 original servings.
        factory.Fetcher.Queue("https://test/pasta", await SchemaOrgExtractorTests.Fixture.ReadAsync("microdata-recipe.html"));
        var job = await (await client.PostAsJsonAsync("/api/imports/", new { url = "https://test/pasta" }))
            .Content.ReadFromJsonAsync<JsonElement>(Json);
        var recipeId = (await (await client.GetAsync($"/api/imports/{job.GetProperty("id").GetString()}"))
            .Content.ReadFromJsonAsync<JsonElement>(Json)).GetProperty("recipeId").GetInt32();

        // n=1: pasta halves exactly; olive oil sub-linear (more than half of 13.5 g).
        var one = await (await client.GetAsync($"/api/recipes/{recipeId}/servings?n=1"))
            .Content.ReadFromJsonAsync<JsonElement>(Json);
        Assert.Equal(1, one.GetProperty("targetServings").GetInt32());
        var items = one.GetProperty("ingredients").EnumerateArray().ToList();
        // Pasta (staple) halves exactly.
        var pasta = items.Single(i => i.GetProperty("rawLine").GetString()!.Contains("pasta"));
        Assert.Equal(100, pasta.GetProperty("scaledGrams").GetDouble(), precision: 0);
        // Olive oil (fat) scales linearly: 13.5 g / 2.
        var oil = items.Single(i => i.GetProperty("rawLine").GetString()!.Contains("olive oil"));
        Assert.Equal(6.75, oil.GetProperty("scaledGrams").GetDouble(), precision: 1);
        // "Salt to taste" carries no gram weight through scaling.
        var salt = items.Single(i => i.GetProperty("rawLine").GetString()!.Contains("Salt"));
        Assert.Equal(JsonValueKind.Null, salt.GetProperty("scaledGrams").ValueKind);

        // Out-of-range rejected.
        Assert.Equal(HttpStatusCode.BadRequest,
            (await client.GetAsync($"/api/recipes/{recipeId}/servings?n=9")).StatusCode);
    }

    /// <summary>WAF host with the HTTP fetcher replaced by an in-memory stub.</summary>
    internal sealed class TestAppFactory : WebApplicationFactory<Program>
    {
        public StubFetcher Fetcher { get; } = new();

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.ConfigureServices(services =>
            {
                var toRemove = services.Where(d =>
                        d.ServiceType == typeof(Microsoft.EntityFrameworkCore.DbContextOptions<SoloEats.Infrastructure.SoloEatsDbContext>)
                        || d.ServiceType == typeof(Microsoft.EntityFrameworkCore.IDbContextFactory<SoloEats.Infrastructure.SoloEatsDbContext>)
                        || d.ServiceType == typeof(IRecipePageFetcher))
                    .ToList();
                foreach (var d in toRemove) services.Remove(d);

                services.AddDbContextFactory<SoloEats.Infrastructure.SoloEatsDbContext>(
                    o => o.UseInMemoryDatabase($"import-api-{Guid.NewGuid()}"));
                services.AddSingleton(Fetcher);
                services.AddSingleton<IRecipePageFetcher>(sp => sp.GetRequiredService<StubFetcher>());
            });
        }
    }

    internal sealed class StubFetcher : IRecipePageFetcher
    {
        private readonly Dictionary<string, string> _pages = [];

        public void Queue(string url, string html) => _pages[url] = html;

        public Task<RecipePage> FetchAsync(string url, CancellationToken ct = default) =>
            _pages.TryGetValue(url, out var html)
                ? Task.FromResult(new RecipePage(url, html))
                : throw new PageFetchException($"No fixture queued for {url}");
    }
}
