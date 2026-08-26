using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SoloEats.Domain;
using SoloEats.Infrastructure;

namespace SoloEats.Tests;

/// <summary>
/// Fridge API integration tests: CRUD, gate, conflict alerts (diet-mode + blacklist),
/// multi-item consume decrement, and the IInventoryProvider planner contract.
/// </summary>
public class FridgeApiTests
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private static async Task<(HttpClient Client, WebApplicationFactory<Program> Factory)> CreateAsync()
    {
        var factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder => builder.ConfigureServices(services =>
            {
                var toRemove = services.Where(d =>
                        d.ServiceType == typeof(DbContextOptions<SoloEats.Infrastructure.SoloEatsDbContext>)
                        || d.ServiceType == typeof(IDbContextFactory<SoloEats.Infrastructure.SoloEatsDbContext>))
                    .ToList();
                foreach (var d in toRemove) services.Remove(d);
                services.AddDbContextFactory<SoloEats.Infrastructure.SoloEatsDbContext>(
                    o => o.UseInMemoryDatabase($"fridge-{Guid.NewGuid()}"));
            }));
        var client = factory.CreateClient();

        var email = $"u{Guid.NewGuid():N}@test.dev";
        var token = ((await (await client.PostAsJsonAsync("/api/auth/register", new { email, password = "test-password-1" }))
            .Content.ReadFromJsonAsync<JsonElement>(Json)).GetProperty("token")).GetString()!;
        client.DefaultRequestHeaders.Authorization = new("Bearer", token);
        return (client, factory);
    }

    [Fact]
    public async Task Gate_blocks_fridge_until_profile_exists()
    {
        var (client, factory) = await CreateAsync();
        using var _ = factory;

        var res = await client.GetAsync("/api/fridge");
        Assert.Equal(HttpStatusCode.Conflict, res.StatusCode);
    }

    [Fact]
    public async Task Add_list_and_delete_stock_items()
    {
        var (client, factory) = await CreateAsync();
        using var _ = factory;
        await client.PutAsJsonAsync("/api/me/profile", new { mode = "Standard", preference = "None", dailyCalorieTarget = (int?)null });

        // Alias resolution: "green onion" → scallion.
        var add = await client.PostAsJsonAsync("/api/fridge",
            new { ingredientName = "green onion", quantityGrams = 150.0, expiresOn = "2026-09-01", location = "Fridge" });
        Assert.Equal(HttpStatusCode.Created, add.StatusCode);
        var created = await add.Content.ReadFromJsonAsync<JsonElement>(Json);
        Assert.Equal("scallion", created.GetProperty("canonicalName").GetString());
        Assert.Equal("Soon", created.GetProperty("expiryBucket").GetString());

        var list = await (await client.GetAsync("/api/fridge")).Content.ReadFromJsonAsync<JsonElement>(Json);
        Assert.Equal(1, list.GetProperty("items").GetArrayLength());

        var id = created.GetProperty("id").GetInt32();
        var update = await client.PutAsJsonAsync($"/api/fridge/{id}",
            new { quantityGrams = 90.0, expiresOn = (string?)"2026-10-15", location = "Freezer" });
        Assert.Equal(HttpStatusCode.NoContent, update.StatusCode);

        var after = await (await client.GetAsync("/api/fridge")).Content.ReadFromJsonAsync<JsonElement>(Json);
        var item = after.GetProperty("items").EnumerateArray().First();
        Assert.Equal(90, item.GetProperty("quantityGrams").GetDouble(), precision: 0);
        Assert.Equal("Ok", item.GetProperty("expiryBucket").GetString());

        var delete = await client.DeleteAsync($"/api/fridge/{id}");
        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
    }

    [Fact]
    public async Task Conflict_alerts_flag_diet_violations_and_blacklist()
    {
        var (client, factory) = await CreateAsync();
        using var _ = factory;
        await client.PutAsJsonAsync("/api/me/profile", new { mode = "Keto", preference = "None", dailyCalorieTarget = (int?)null });

        // Potato: Keto blacklist (category-level via ingredient rule). Spinach: fine.
        await client.PostAsJsonAsync("/api/fridge", new { ingredientName = "potato", quantityGrams = 1000.0, expiresOn = (string?)null, location = "Pantry" });
        await client.PostAsJsonAsync("/api/fridge", new { ingredientName = "spinach", quantityGrams = 200.0, expiresOn = (string?)null, location = "Fridge" });
        // Personal blacklist: peanuts.
        await client.PostAsJsonAsync("/api/me/blacklist", new { ingredientName = "peanuts" });
        await client.PostAsJsonAsync("/api/fridge", new { ingredientName = "peanuts", quantityGrams = 300.0, expiresOn = (string?)null, location = "Pantry" });

        var alerts = await (await client.GetAsync("/api/fridge/conflicts")).Content.ReadFromJsonAsync<JsonElement[]>(Json) ?? [];

        Assert.Equal(2, alerts.Length); // potato + peanuts; spinach silent

        var peanutAlert = alerts.First(a => a.GetProperty("canonicalName").GetString() == "peanuts");
        Assert.Equal("NonCompliant", peanutAlert.GetProperty("severity").GetString());
        Assert.Contains("personal blacklist", peanutAlert.GetProperty("reason").GetString());

        var potatoAlert = alerts.First(a => a.GetProperty("canonicalName").GetString() == "potato");
        Assert.Equal("NonCompliant", potatoAlert.GetProperty("severity").GetString());
        Assert.True(potatoAlert.GetProperty("guidance").GetString()!.Length > 0);

        // Highest severity first: peanuts before potato.
        Assert.True(alerts.ToList().FindIndex(a => a.GetProperty("canonicalName").GetString() == "peanuts")
                  < alerts.ToList().FindIndex(a => a.GetProperty("canonicalName").GetString() == "potato"));
    }

    [Fact]
    public async Task Consume_decrements_across_items_fifo_by_expiry_and_removes_empty()
    {
        var (client, factory) = await CreateAsync();
        using var _ = factory;
        await client.PutAsJsonAsync("/api/me/profile", new { mode = "Standard", preference = "None", dailyCalorieTarget = (int?)null });

        // Two chicken entries: older expiry first in consumption order.
        await client.PostAsJsonAsync("/api/fridge", new { ingredientName = "chicken breast", quantityGrams = 300.0, expiresOn = "2026-09-05", location = "Fridge" });
        await client.PostAsJsonAsync("/api/fridge", new { ingredientName = "chicken breast", quantityGrams = 400.0, expiresOn = "2026-08-28", location = "Fridge" });

        var search = await (await client.GetAsync("/api/ingredients/search?q=chicken breast")).Content.ReadFromJsonAsync<string[]>(Json);
        var listBefore = await (await client.GetAsync("/api/fridge")).Content.ReadFromJsonAsync<JsonElement>(Json);
        var ingredientId = listBefore.GetProperty("items")[0].GetProperty("ingredientId").GetInt32();

        // Consume 500 g across both entries: 400 from the soon-expiring + 100 from the other.
        var consume = await client.PostAsJsonAsync("/api/fridge/consume", new { ingredientId, grams = 500.0 });
        consume.EnsureSuccessStatusCode();
        var result = await consume.Content.ReadFromJsonAsync<JsonElement>(Json);
        Assert.Equal(500, result.GetProperty("consumed").GetDouble(), precision: 0);
        Assert.Equal(0, result.GetProperty("shortfall").GetDouble(), precision: 0);

        var listAfter = await (await client.GetAsync("/api/fridge")).Content.ReadFromJsonAsync<JsonElement>(Json);
        var items = listAfter.GetProperty("items").EnumerateArray().ToList();
        Assert.Single(items); // empty entry removed
        Assert.Equal(200, items[0].GetProperty("quantityGrams").GetDouble(), precision: 0);
        Assert.Equal("2026-09-05", items[0].GetProperty("expiresOn").GetString()); // survivor is the later-expiring one

        // Over-consumption reports shortfall without going negative.
        var over = await client.PostAsJsonAsync("/api/fridge/consume", new { ingredientId, grams = 9999.0 });
        var overResult = await over.Content.ReadFromJsonAsync<JsonElement>(Json);
        Assert.Equal(200, overResult.GetProperty("consumed").GetDouble(), precision: 0);
        Assert.Equal(9799, overResult.GetProperty("shortfall").GetDouble(), precision: 0);
        Assert.Empty((await (await client.GetAsync("/api/fridge")).Content.ReadFromJsonAsync<JsonElement>(Json)).GetProperty("items").EnumerateArray());
    }

    [Fact]
    public async Task InventoryProvider_orders_by_expiry_and_flags_conflicts()
    {
        var (client, factory) = await CreateAsync();
        using var _ = factory;
        using var scope = factory.Services.CreateScope();
        var provider = scope.ServiceProvider.GetRequiredService<IInventoryProvider>();
        await client.PutAsJsonAsync("/api/me/profile", new { mode = "Keto", preference = "None", dailyCalorieTarget = (int?)null });

        await client.PostAsJsonAsync("/api/fridge", new { ingredientName = "spinach", quantityGrams = 200.0, expiresOn = "2099-01-01", location = "Fridge" });
        await client.PostAsJsonAsync("/api/fridge", new { ingredientName = "potato", quantityGrams = 800.0, expiresOn = "2099-01-02", location = "Pantry" });

        // Resolve the test user's id from the identity store.
        var db = scope.ServiceProvider.GetRequiredService<SoloEats.Infrastructure.SoloEatsDbContext>();
        var userId = await db.Users.Select(u => u.Id).SingleAsync();

        var stock = await provider.GetStockAsync(userId);

        Assert.Equal(2, stock.Count);
        // Expiring-first ordering: potato (Jan 2) before spinach (Jan 1)? No — spinach expires first.
        Assert.Equal("spinach", stock[0].CanonicalName);
        Assert.False(stock[0].IsConflicting);
        // Potato conflicts with Keto.
        Assert.Equal("potato", stock[1].CanonicalName);
        Assert.True(stock[1].IsConflicting);
    }
}
