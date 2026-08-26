using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SoloEats.Importer.Fetching;

namespace SoloEats.Tests;

/// <summary>
/// Full plan flow through the API: import a small Keto library, generate within the
/// free-tier horizon, inspect macros/shopping list, swap a meal, mark it cooked.
/// </summary>
public class PlanApiTests
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    [Fact]
    public async Task Generate_swap_and_mark_cooked_end_to_end()
    {
        await using var factory = new TestApp();
        var client = factory.CreateClient();

        // Register + Keto profile.
        var email = $"u{Guid.NewGuid():N}@test.dev";
        var token = ((await (await client.PostAsJsonAsync("/api/auth/register", new { email, password = "test-password-1" }))
            .Content.ReadFromJsonAsync<JsonElement>(Json)).GetProperty("token")).GetString()!;
        client.DefaultRequestHeaders.Authorization = new("Bearer", token);
        (await client.PutAsJsonAsync("/api/me/profile", new { mode = "Keto", preference = "None", dailyCalorieTarget = (int?)null }))
            .EnsureSuccessStatusCode();

        // Import three compliant Keto recipes through the stubbed fetcher.
        foreach (var url in new[] { "https://t/a", "https://t/b", "https://t/c" })
            factory.Fetcher.Queue(url, await SchemaOrgExtractorTests.Fixture.ReadAsync("keto-fixture.html"));
        foreach (var url in new[] { "https://t/a", "https://t/b", "https://t/c" })
        {
            var job = await (await client.PostAsJsonAsync("/api/imports/", new { url }))
                .Content.ReadFromJsonAsync<JsonElement>(Json);
            var status = await (await client.GetAsync($"/api/imports/{job.GetProperty("id").GetString()}"))
                .Content.ReadFromJsonAsync<JsonElement>(Json);
            Assert.Equal("Done", status.GetProperty("status").GetString());
        }

        // Stock the fridge with salmon so the shopping list nets it out.
        (await client.PostAsJsonAsync("/api/fridge",
            new { ingredientName = "salmon", quantityGrams = 5000.0, expiresOn = (string?)null, location = "Fridge" }))
            .EnsureSuccessStatusCode();

        // Generate: request 7 days but free tier clamps to 3.
        var generated = await client.PostAsJsonAsync("/api/plans/generate", new { days = 7 });
        Assert.True(generated.IsSuccessStatusCode, await generated.Content.ReadAsStringAsync());
        var plan = await generated.Content.ReadFromJsonAsync<JsonElement>(Json);
        Assert.Equal(3, plan.GetProperty("days").GetInt32());
        Assert.Equal(9, plan.GetProperty("meals").GetArrayLength());

        // All meals fit the diet.
        foreach (var meal in plan.GetProperty("meals").EnumerateArray())
            Assert.Equal("Compliant", meal.GetProperty("verdict").GetString());

        // Salmon fully covered by stock → absent from the shopping list.
        var listText = await (await client.GetAsync($"/api/plans/{plan.GetProperty("id").GetInt32()}/shopping-list"))
            .Content.ReadAsStringAsync();
        Assert.DoesNotContain("salmon", listText, StringComparison.OrdinalIgnoreCase);

        // Swap the first meal, then mark it cooked (fridge decrements).
        var firstMealId = plan.GetProperty("meals").EnumerateArray().First().GetProperty("id").GetInt32();
        var swapped = await client.PostAsJsonAsync($"/api/plans/{plan.GetProperty("id").GetInt32()}/swap",
            new { plannedMealId = firstMealId });
        Assert.True(swapped.IsSuccessStatusCode, await swapped.Content.ReadAsStringAsync());

        var cooked = await client.PostAsJsonAsync($"/api/plans/{plan.GetProperty("id").GetInt32()}/mark-cooked",
            new { plannedMealId = firstMealId });
        Assert.True(cooked.IsSuccessStatusCode, $"status={(int)cooked.StatusCode} body={await cooked.Content.ReadAsStringAsync()}");
        var cookedBody = await cooked.Content.ReadFromJsonAsync<JsonElement>(Json);
        Assert.True(cookedBody.GetProperty("consumed").GetDouble() > 0);
    }

    internal sealed class TestApp : WebApplicationFactory<Program>
    {
        public StubFetcher Fetcher { get; } = new();

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.ConfigureServices(services =>
            {
                var toRemove = services.Where(d =>
                        d.ServiceType == typeof(DbContextOptions<SoloEats.Infrastructure.SoloEatsDbContext>)
                        || d.ServiceType == typeof(IDbContextFactory<SoloEats.Infrastructure.SoloEatsDbContext>)
                        || d.ServiceType == typeof(IRecipePageFetcher))
                    .ToList();
                foreach (var d in toRemove) services.Remove(d);

                services.AddDbContextFactory<SoloEats.Infrastructure.SoloEatsDbContext>(
                    o => o.UseInMemoryDatabase($"plan-api-{Guid.NewGuid()}"));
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
