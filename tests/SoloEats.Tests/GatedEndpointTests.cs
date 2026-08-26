using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SoloEats.Domain;
using SoloEats.Importer.Fetching;

namespace SoloEats.Tests;

/// <summary>
/// Gated-endpoint enforcement: Free gets 402 + upgrade metadata; Pro passes.
/// Uses a test entitlement override via a seeded subscription row.
/// </summary>
public class GatedEndpointTests
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Pro_gates_enforce_entitlements(bool pro)
    {
        await using var factory = new TestApp();
        var client = await RegisterAsync(factory, client: factory.CreateClient(), pro);

        // AI substitutions (Pro only).
        var subs = await client.GetAsync("/api/recipes/1/substitutions?ingredientId=1");
        Assert.Equal(pro ? HttpStatusCode.NotFound : HttpStatusCode.PaymentRequired, subs.StatusCode); // 404 = allowed, no such recipe
        if (!pro) Assert.Contains("upgrade_required", await subs.Content.ReadAsStringAsync());

        // PDF export (Pro only).
        var pdf = await client.GetAsync("/api/plans/1/shopping-list.pdf");
        Assert.Equal(pro ? HttpStatusCode.NotFound : HttpStatusCode.PaymentRequired, pdf.StatusCode); // 404 = allowed but no plan

        // Archived plans (Pro only).
        var archived = await client.GetAsync("/api/plans/archived");
        Assert.Equal(pro ? HttpStatusCode.OK : HttpStatusCode.PaymentRequired, archived.StatusCode);

        // Advanced nutrition (Pro only).
        var nutrition = await client.GetAsync("/api/plans/1/nutrition");
        Assert.Equal(pro ? HttpStatusCode.NotFound : HttpStatusCode.PaymentRequired, nutrition.StatusCode);
    }

    [Fact]
    public async Task Free_import_limit_blocks_fourth_import_with_upgrade_metadata()
    {
        await using var factory = new TestApp();
        var client = await RegisterAsync(factory, factory.CreateClient(), pro: false);

        for (var i = 0; i < 3; i++)
        {
            var ok = await client.PostAsJsonAsync("/api/imports/", new { url = $"https://t/free{i}" });
            Assert.Equal(HttpStatusCode.Accepted, ok.StatusCode);
        }

        var blocked = await client.PostAsJsonAsync("/api/imports/", new { url = "https://t/fourth" });
        Assert.Equal(HttpStatusCode.PaymentRequired, blocked.StatusCode);
        var body = await blocked.Content.ReadAsStringAsync();
        Assert.Contains("unlimited_imports", body);
        Assert.Contains("3 free imports", body);
    }

    [Fact]
    public async Task Quota_reflects_tier()
    {
        await using var factory = new TestApp();
        var freeClient = await RegisterAsync(factory, factory.CreateClient(), pro: false);

        var quota = await (await freeClient.GetAsync("/api/billing/quota")).Content.ReadFromJsonAsync<JsonElement>(Json);
        Assert.False(quota.GetProperty("isPro").GetBoolean());
        Assert.Equal(3, quota.GetProperty("importsRemainingToday").GetInt32());
        Assert.Equal(3, quota.GetProperty("maxPlanDays").GetInt32());

        var proClient = await RegisterAsync(factory, factory.CreateClient(), pro: true);
        var proQuota = await (await proClient.GetAsync("/api/billing/quota")).Content.ReadFromJsonAsync<JsonElement>(Json);
        Assert.True(proQuota.GetProperty("isPro").GetBoolean());
        Assert.True(proQuota.GetProperty("importsRemainingToday").ValueKind == JsonValueKind.Null); // unlimited
        Assert.Equal(7, proQuota.GetProperty("maxPlanDays").GetInt32());
    }

    private static async Task<HttpClient> RegisterAsync(TestApp factory, HttpClient client, bool pro)
    {
        var email = $"u{Guid.NewGuid():N}@test.dev";
        return await RegisterAsync(factory, client, pro, email);
    }

    private static async Task<HttpClient> RegisterAsync(TestApp factory, HttpClient client, bool pro, string email)
    {
        var token = ((await (await client.PostAsJsonAsync("/api/auth/register", new { email, password = "test-password-1" }))
            .Content.ReadFromJsonAsync<JsonElement>(Json)).GetProperty("token")).GetString()!;
        client.DefaultRequestHeaders.Authorization = new("Bearer", token);
        (await client.PutAsJsonAsync("/api/me/profile", new { mode = "Standard", preference = "None", dailyCalorieTarget = (int?)null }))
            .EnsureSuccessStatusCode();

        if (pro)
        {
            using var scope = factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<SoloEats.Infrastructure.SoloEatsDbContext>();
            var userId = await db.Users.Where(u => u.Email == email).Select(u => u.Id).SingleAsync();
            db.Subscriptions.Add(new Subscription
            {
                UserId = userId,
                StripeCustomerId = "cus_test",
                StripeSubscriptionId = "sub_test",
                Plan = PlanNames.ProYearly,
                Status = "active",
                CurrentPeriodEnd = DateTimeOffset.UtcNow.AddYears(1),
            });
            await db.SaveChangesAsync();
        }
        return client;
    }

    internal sealed class TestApp : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.ConfigureServices(services =>
            {
                foreach (var d in services.Where(d =>
                        d.ServiceType == typeof(DbContextOptions<SoloEats.Infrastructure.SoloEatsDbContext>)
                        || d.ServiceType == typeof(IDbContextFactory<SoloEats.Infrastructure.SoloEatsDbContext>)
                        || d.ServiceType == typeof(IRecipePageFetcher)).ToList())
                    services.Remove(d);

                services.AddDbContextFactory<SoloEats.Infrastructure.SoloEatsDbContext>(
                    o => o.UseInMemoryDatabase($"gated-{Guid.NewGuid()}"));
                services.AddSingleton(new SeoEndpointsTests.StubFetcher());
                services.AddSingleton<IRecipePageFetcher>(sp => sp.GetRequiredService<SeoEndpointsTests.StubFetcher>());
            });
        }
    }
}
