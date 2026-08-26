using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace SoloEats.Tests;

/// <summary>
/// Integration tests over the real API pipeline (auth, profile CRUD, blacklist, gate)
/// backed by an in-memory database with the real seed data applied at startup.
/// </summary>
public class ProfileApiTests
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private static HttpClient CreateClient()
    {
        var factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder => builder.ConfigureServices(services =>
            {
                // Swap PostgreSQL for an isolated in-memory database.
                var toRemove = services.Where(d =>
                        d.ServiceType == typeof(Microsoft.EntityFrameworkCore.DbContextOptions<SoloEats.Infrastructure.SoloEatsDbContext>)
                        || d.ServiceType == typeof(Microsoft.EntityFrameworkCore.IDbContextFactory<SoloEats.Infrastructure.SoloEatsDbContext>))
                    .ToList();
                foreach (var d in toRemove) services.Remove(d);
                services.AddDbContextFactory<SoloEats.Infrastructure.SoloEatsDbContext>(
                    o => o.UseInMemoryDatabase($"profile-api-{Guid.NewGuid()}"));
            }));
        return factory.CreateClient();
    }

    private static async Task<HttpResponseMessage> AssertOkAsync(HttpResponseMessage res)
    {
        if (!res.IsSuccessStatusCode)
            throw new HttpRequestException($"{(int)res.StatusCode} {res.StatusCode}: {await res.Content.ReadAsStringAsync()}");
        return res;
    }

    private static async Task<string> RegisterAndLoginAsync(HttpClient client, string email)
    {
        var res = await client.PostAsJsonAsync("/api/auth/register", new { email, password = "test-password-1" });
        res.EnsureSuccessStatusCode();
        var body = await res.Content.ReadFromJsonAsync<JsonElement>(Json);
        return body.GetProperty("token").GetString()!;
    }

    private static HttpClient Authorize(HttpClient client, string token)
    {
        client.DefaultRequestHeaders.Authorization = new("Bearer", token);
        return client;
    }

    [Fact]
    public async Task Register_then_login_returns_tokens()
    {
        var client = CreateClient();
        var email = $"u{Guid.NewGuid():N}@test.dev";

        var register = await client.PostAsJsonAsync("/api/auth/register", new { email, password = "test-password-1" });
        Assert.Equal(HttpStatusCode.OK, register.StatusCode);

        var login = await client.PostAsJsonAsync("/api/auth/login", new { email, password = "test-password-1" });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
    }

    [Fact]
    public async Task Profile_flow_onboarding_gate_and_switch_limit()
    {
        var client = CreateClient();
        var token = await RegisterAndLoginAsync(client, $"u{Guid.NewGuid():N}@test.dev");
        Authorize(client, token);

        // No profile yet: GET returns 404 setup_required payload.
        var before = await client.GetAsync("/api/me/profile");
        Assert.Equal(HttpStatusCode.NotFound, before.StatusCode);
        Assert.Contains("setup_required", await before.Content.ReadAsStringAsync());

        // First save creates the profile.
        var put = await client.PutAsJsonAsync("/api/me/profile",
            new { mode = "Keto", preference = "FatLoss", dailyCalorieTarget = 1800 });
        await AssertOkAsync(put);

        var get = await client.GetFromJsonAsync<JsonElement>("/api/me/profile", Json);
        Assert.Equal("Keto", get.GetProperty("mode").GetString());
        Assert.Equal(1800, get.GetProperty("dailyCalorieTarget").GetInt32());

        // Free-tier stub allows one switch per window...
        var switchOnce = await client.PutAsJsonAsync("/api/me/profile",
            new { mode = "Vegan", preference = "None", dailyCalorieTarget = (int?)null });
        Assert.Equal(HttpStatusCode.OK, switchOnce.StatusCode);

        // ...then blocks further switches with 402 upgrade prompt.
        var switchTwice = await client.PutAsJsonAsync("/api/me/profile",
            new { mode = "Keto", preference = "None", dailyCalorieTarget = (int?)null });
        Assert.Equal(HttpStatusCode.PaymentRequired, switchTwice.StatusCode);
        Assert.Contains("upgrade_required", await switchTwice.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Blacklist_crud_with_alias_resolution_and_gate()
    {
        var client = CreateClient();
        var token = await RegisterAndLoginAsync(client, $"u{Guid.NewGuid():N}@test.dev");
        Authorize(client, token);

        // Gate: blacklist endpoints are blocked until the profile exists.
        var gated = await client.PostAsJsonAsync("/api/me/blacklist", new { ingredientName = "peanuts" });
        Assert.Equal(HttpStatusCode.Conflict, gated.StatusCode);
        Assert.Contains("setup_required", await gated.Content.ReadAsStringAsync());

        await client.PutAsJsonAsync("/api/me/profile", new { mode = "Standard", preference = "None", dailyCalorieTarget = (int?)null });

        // Alias resolution: "green onion" resolves to canonical scallion.
        var add = await client.PostAsJsonAsync("/api/me/blacklist", new { ingredientName = "green onion" });
        Assert.Equal(HttpStatusCode.Created, add.StatusCode);
        var added = await add.Content.ReadFromJsonAsync<JsonElement>(Json);
        Assert.Equal("scallion", added.GetProperty("canonicalName").GetString());
        var itemId = added.GetProperty("id").GetInt32();

        // Duplicate rejected.
        var duplicate = await client.PostAsJsonAsync("/api/me/blacklist", new { ingredientName = "spring onion" });
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);

        // Unknown ingredient returns 422 + suggestions.
        var unknown = await client.PostAsJsonAsync("/api/me/blacklist", new { ingredientName = "zzznotaningredient" });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, unknown.StatusCode);
        Assert.Contains("suggestions", await unknown.Content.ReadAsStringAsync());

        // List and delete.
        var list = await client.GetFromJsonAsync<JsonElement[]>("/api/me/blacklist", Json) ?? [];
        Assert.Single(list);
        var delete = await client.DeleteAsync($"/api/me/blacklist/{itemId}");
        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
    }

    [Fact]
    public async Task Ingredient_search_requires_auth_and_matches_taxonomy()
    {
        var client = CreateClient();

        var anonymous = await client.GetAsync("/api/ingredients/search?q=chick");
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);

        var token = await RegisterAndLoginAsync(client, $"u{Guid.NewGuid():N}@test.dev");
        var results = await Authorize(client, token).GetFromJsonAsync<string[]>("/api/ingredients/search?q=chick", Json) ?? [];

        Assert.Contains("chicken breast", results);
        Assert.Contains("chickpeas", results);
    }
}
