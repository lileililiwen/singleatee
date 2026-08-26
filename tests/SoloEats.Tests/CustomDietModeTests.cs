using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SoloEats.Domain;
using SoloEats.DietEngine;
using SoloEats.Infrastructure;
using SoloEats.Infrastructure.Seeding;

namespace SoloEats.Tests;

/// <summary>
/// End-to-end coverage of custom diet modes: projection, versioning,
/// quota, contradiction validation, ownership, Pro gating, and live integration.
/// </summary>
public class CustomDietModeTests
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private static DbContextOptions<SoloEatsDbContext> MemDb() =>
        new DbContextOptionsBuilder<SoloEatsDbContext>()
            .UseInMemoryDatabase($"custom-{Guid.NewGuid()}").Options;

    [Fact]
    public void Projection_produces_a_valid_rule_set_with_neutral_macros()
    {
        var mode = new CustomDietMode
        {
            Id = 7, UserId = "u", Name = "Pescatarian", Version = "1.0.0",
            Rules = new()
            {
                new() { Kind = RuleKind.Blacklist, Category = IngredientCategory.Meat, Reason = "no mammals" },
                new() { Kind = RuleKind.Whitelist, IngredientId = 42, Reason = "fish ok" },
            },
        };
        var rs = CompositeRuleSetProvider.Project(mode);

        Assert.Equal($"{CompositeRuleSetProvider.CustomPrefix}7:v1.0.0", rs.Version);
        Assert.Equal(2, rs.Rules.Count);
        Assert.NotNull(rs.Macro);
        Assert.Equal(0, rs.Macro!.CarbsMinPct);
        Assert.Equal(100, rs.Macro.CarbsMaxPct);
        Assert.Equal(100, rs.Macro.FatMaxPct);
        Assert.Equal(100, rs.Macro.ProteinMaxPct);
    }

    [Fact]
    public async Task Engine_rejects_blacklisted_ingredient_via_custom_rule_set()
    {
        var factory = new SingleDbContextFactory(MemDb());
        using var db = factory.CreateDbContext();
        await new DietSeeder(db).ApplyAsync();
        var resolver = new AliasResolver(new EfAliasIndex(factory));
        var engine = new DietaryRuleEngine(new CompositeRuleSetProvider(factory), resolver);

        var mode = new CustomDietMode
        {
            UserId = "u", Name = "Pescatarian", Version = "1.0.0",
            Rules = new() { new() { Kind = RuleKind.Blacklist, Category = IngredientCategory.Meat, Reason = "no" } },
        };
        var ruleSet = CompositeRuleSetProvider.Project(mode);
        var verdict = await engine.EvaluateRuleSetAsync(ruleSet,
            [new ParsedIngredient("chicken breast", 200)], personalBlacklistIngredientIds: null);

        Assert.Equal(VerdictType.NonCompliant, verdict.Type);
        Assert.Contains(verdict.OffendingIngredients, o => o.Name == "chicken breast");
    }

    [Fact]
    public async Task Free_user_create_returns_402_and_pro_succeeds()
    {
        await using var factory = (TestApp)BuildFactory();
        var client = await RegisterAsync(factory, factory.CreateClient(), pro: false);
        var blocked = await client.PostAsJsonAsync("/api/diets/custom", new { name = "Pescatarian" });
        Assert.Equal(HttpStatusCode.PaymentRequired, blocked.StatusCode);

        var proClient = await RegisterAsync(factory, factory.CreateClient(), pro: true);
        var ok = await proClient.PostAsJsonAsync("/api/diets/custom", new { name = "Pescatarian" });
        Assert.Equal(HttpStatusCode.Created, ok.StatusCode);
    }

    [Fact]
    public async Task Five_mode_quota_blocks_sixth_create()
    {
        await using var factory = (TestApp)BuildFactory();
        var client = await RegisterAsync(factory, factory.CreateClient(), pro: true);
        for (var i = 0; i < 5; i++)
        {
            var r = await client.PostAsJsonAsync("/api/diets/custom", new { name = $"mode{i}" });
            Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        }
        var sixth = await client.PostAsJsonAsync("/api/diets/custom", new { name = "overflow" });
        Assert.Equal(HttpStatusCode.Conflict, sixth.StatusCode);
    }

    [Fact]
    public async Task Whitelist_contradicts_existing_blacklist_and_is_rejected()
    {
        await using var factory = (TestApp)BuildFactory();
        var client = await RegisterAsync(factory, factory.CreateClient(), pro: true);
        var create = await client.PostAsJsonAsync("/api/diets/custom", new { name = "Test" });
        var modeId = (await create.Content.ReadFromJsonAsync<JsonElement>(Json)).GetProperty("id").GetInt32();

        var blacklist = await client.PostAsJsonAsync($"/api/diets/custom/{modeId}/rules",
            new { kind = "Blacklist", ingredientName = "chicken breast", reason = "no" });
        Assert.Equal(HttpStatusCode.Created, blacklist.StatusCode);

        var whitelist = await client.PostAsJsonAsync($"/api/diets/custom/{modeId}/rules",
            new { kind = "Whitelist", ingredientName = "chicken breast", reason = "yes" });
        Assert.Equal(HttpStatusCode.Conflict, whitelist.StatusCode);
        Assert.Contains("contradiction", await whitelist.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Foreign_user_cannot_view_or_modify_someone_elses_mode()
    {
        await using var factory = (TestApp)BuildFactory();
        var owner = await RegisterAsync(factory, factory.CreateClient(), pro: true);
        var create = await owner.PostAsJsonAsync("/api/diets/custom", new { name = "Mine" });
        var modeId = (await create.Content.ReadFromJsonAsync<JsonElement>(Json)).GetProperty("id").GetInt32();

        var intruder = await RegisterAsync(factory, factory.CreateClient(), pro: true);
        Assert.Equal(HttpStatusCode.NotFound, (await intruder.GetAsync($"/api/diets/custom/{modeId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await intruder.DeleteAsync($"/api/diets/custom/{modeId}")).StatusCode);
        var ruleAttempt = await intruder.PostAsJsonAsync($"/api/diets/custom/{modeId}/rules",
            new { kind = "Blacklist", ingredientName = "spinach", reason = "x" });
        Assert.Equal(HttpStatusCode.NotFound, ruleAttempt.StatusCode);
    }

    [Fact]
    public async Task Active_custom_mode_blocks_import_of_chicken_under_meat_blacklist()
    {
        await using var factory = (TestApp)BuildFactory();
        var client = await RegisterAsync(factory, factory.CreateClient(), pro: true);

        var create = await client.PostAsJsonAsync("/api/diets/custom", new { name = "Poultry-free" });
        var modeId = (await create.Content.ReadFromJsonAsync<JsonElement>(Json)).GetProperty("id").GetInt32();
        var ruleResp = await client.PostAsJsonAsync($"/api/diets/custom/{modeId}/rules",
            new { kind = "Blacklist", category = "Meat", reason = "no" });
        Assert.True(ruleResp.IsSuccessStatusCode, $"rule add: {ruleResp.StatusCode} {await ruleResp.Content.ReadAsStringAsync()}");
        var actResp = await client.PostAsJsonAsync($"/api/diets/custom/{modeId}/activate", new { });
        Assert.True(actResp.IsSuccessStatusCode, $"activate: {actResp.StatusCode} {await actResp.Content.ReadAsStringAsync()}");

        var html = await Tests.SchemaOrgExtractorTests.Fixture.ReadAsync("keto-fixture.html");
        ((TestApp)factory).Fetcher.Queue("https://test/poultry", html);
        var importResp = await client.PostAsJsonAsync("/api/imports/", new { url = "https://test/poultry" });
        importResp.EnsureSuccessStatusCode();
        var job = await importResp.Content.ReadFromJsonAsync<JsonElement>(Json);
        var status = await (await client.GetAsync($"/api/imports/{job.GetProperty("id").GetString()}"))
            .Content.ReadFromJsonAsync<JsonElement>(Json);
        Assert.Equal("Rejected", status.GetProperty("status").GetString());
    }

    // ---- infrastructure ----

    private static WebApplicationFactory<Program> BuildFactory() => new TestApp();

    private static async Task<HttpClient> RegisterAsync(WebApplicationFactory<Program> factory, HttpClient client, bool pro)
    {
        var email = $"u{Guid.NewGuid():N}@test.dev";
        var registerResp = await client.PostAsJsonAsync("/api/auth/register", new { email, password = "test-password-1" });
        registerResp.EnsureSuccessStatusCode();
        var body = await registerResp.Content.ReadFromJsonAsync<JsonElement>(Json);
        var token = body.GetProperty("token").GetString()!;
        client.DefaultRequestHeaders.Authorization = new("Bearer", token);
        (await client.PutAsJsonAsync("/api/me/profile", new { mode = "Standard", preference = "None", dailyCalorieTarget = (int?)null })).EnsureSuccessStatusCode();
        if (pro)
        {
            using var scope = factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<SoloEatsDbContext>();
            var userId = await db.Users.Where(u => u.Email == email).Select(u => u.Id).SingleAsync();
            db.Subscriptions.Add(new Subscription { UserId = userId, StripeCustomerId = "cus", StripeSubscriptionId = "sub", Plan = PlanNames.ProYearly, Status = "active" });
            await db.SaveChangesAsync();
        }
        return client;
    }

    internal sealed class TestApp : WebApplicationFactory<Program>
    {
        public ImportApiTests.StubFetcher Fetcher { get; } = new();

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.ConfigureServices(services =>
            {
                foreach (var d in services.Where(d =>
                        d.ServiceType == typeof(DbContextOptions<SoloEatsDbContext>)
                        || d.ServiceType == typeof(IDbContextFactory<SoloEatsDbContext>)
                        || d.ServiceType == typeof(SoloEats.Importer.Fetching.IRecipePageFetcher)).ToList())
                    services.Remove(d);
                services.AddDbContextFactory<SoloEatsDbContext>(
                    o => o.UseInMemoryDatabase($"custom-{Guid.NewGuid()}"));
                services.AddSingleton(Fetcher);
                services.AddSingleton<SoloEats.Importer.Fetching.IRecipePageFetcher>(sp => sp.GetRequiredService<SoloEats.Tests.ImportApiTests.StubFetcher>());
            });
        }
    }
}