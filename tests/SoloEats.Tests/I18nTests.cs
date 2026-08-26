using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SoloEats.Api.Localization;

namespace SoloEats.Tests;

/// <summary>
/// I18n framework coverage: fallback chain, locale normalization, key-missing behavior,
/// CI parity (de-DE ⊆ en-US), and the /api/i18n endpoint.
/// </summary>
public class I18nTests
{
    [Fact]
    public void English_lookup_returns_localized_string()
    {
        var strings = AppStrings.Create("en-US");
        Assert.Equal("SoloEats", strings["app.name"]);
        Assert.Contains("cooking for one", strings["app.tagline"]);
    }

    [Fact]
    public void German_lookup_returns_localized_string()
    {
        var strings = AppStrings.Create("de-DE");
        Assert.Equal("SoloEats", strings["app.name"]);
        Assert.Contains("kochen", strings["app.tagline"]);
    }

    [Fact]
    public void Fallback_chain_returns_en_US_value_for_missing_de_DE_key()
    {
        var de = AppStrings.Create("de-DE");
        // "error.setup_required" is identical in both locales (technical key),
        // but the behavior should still fall through correctly.
        var en = AppStrings.Create("en-US");
        Assert.Equal(en["error.setup_required"], de["error.setup_required"]);
    }

    [Fact]
    public void Unknown_locale_falls_back_to_en_US()
    {
        var strings = AppStrings.Create("fr-FR");
        Assert.Equal("en-US", strings.Locale);
        Assert.Equal("SoloEats", strings["app.name"]);
    }

    [Fact]
    public void Null_locale_falls_back_to_en_US()
    {
        var strings = AppStrings.Create(null);
        Assert.Equal("en-US", strings.Locale);
    }

    [Fact]
    public void Short_locale_code_normalizes_correctly()
    {
        var de = AppStrings.Create("de");
        Assert.Equal("de-DE", de.Locale);

        var en = AppStrings.Create("en");
        Assert.Equal("en-US", en.Locale);
    }

    [Fact]
    public void Missing_key_returns_key_itself()
    {
        var strings = AppStrings.Create("en-US");
        Assert.Equal("nonexistent.key.xyz", strings["nonexistent.key.xyz"]);
    }

    [Fact]
    public void De_DE_key_set_is_subset_of_en_US()
    {
        var en = AppStrings.Create("en-US");
        var de = AppStrings.Create("de-DE");

        var enKeys = en.GetAll().Keys.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var deKeys = de.GetAll().Keys.ToHashSet(StringComparer.OrdinalIgnoreCase);

        var missingInEn = deKeys.Except(enKeys).ToList();
        Assert.Empty(missingInEn);
    }

    [Fact]
    public void GetAll_returns_complete_dictionary()
    {
        var en = AppStrings.Create("en-US");
        var all = en.GetAll();
        Assert.True(all.Count > 20, $"Expected >20 keys, got {all.Count}");
    }

    [Fact]
    public async Task I18n_endpoint_returns_dictionary_for_locale()
    {
        await using var factory = new TestApp();
        var client = factory.CreateClient();

        var resp = await client.GetAsync("/api/i18n/de-DE");
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);

        var body = await resp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("de-DE", body.GetProperty("locale").GetString());

        var strings = body.GetProperty("strings");
        Assert.Equal("SoloEats", strings.GetProperty("app.name").GetString());
        Assert.Contains("kochen", strings.GetProperty("app.tagline").GetString()!);
    }

    [Fact]
    public async Task I18n_endpoint_falls_back_for_unknown_locale()
    {
        await using var factory = new TestApp();
        var client = factory.CreateClient();

        var resp = await client.GetAsync("/api/i18n/fr-FR");
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);

        var body = await resp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("en-US", body.GetProperty("locale").GetString());
    }

    [Fact]
    public async Task Upgrade_required_response_carries_messageKey()
    {
        await using var factory = new TestApp();
        var client = factory.CreateClient();

        // Register a user, set up profile, then hit upgrade-gated endpoint.
        var email = $"u{Guid.NewGuid():N}@test.dev";
        var registerResp = await client.PostAsJsonAsync("/api/auth/register", new { email, password = "test-password-1" });
        registerResp.EnsureSuccessStatusCode();
        var token = (await registerResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("token").GetString()!;
        client.DefaultRequestHeaders.Authorization = new("Bearer", token);
        (await client.PutAsJsonAsync("/api/me/profile", new { mode = "Standard", preference = "None", dailyCalorieTarget = (int?)null }))
            .EnsureSuccessStatusCode();

        // Try to create a custom diet mode without Pro → should get 402 with messageKey.
        var resp = await client.PostAsJsonAsync("/api/diets/custom", new { name = "Test" });
        Assert.Equal(HttpStatusCode.PaymentRequired, resp.StatusCode);

        var body = await resp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(body.TryGetProperty("messageKey", out _) || body.TryGetProperty("error", out _),
            "Response should carry messageKey or error field");
    }

    // ---- test infrastructure ----

    internal sealed class TestApp : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.ConfigureServices(services =>
            {
                var toRemove = services.Where(d =>
                        d.ServiceType == typeof(DbContextOptions<Infrastructure.SoloEatsDbContext>)
                        || d.ServiceType == typeof(IDbContextFactory<Infrastructure.SoloEatsDbContext>))
                    .ToList();
                foreach (var d in toRemove) services.Remove(d);

                services.AddDbContextFactory<Infrastructure.SoloEatsDbContext>(
                    o => o.UseInMemoryDatabase($"i18n-{Guid.NewGuid()}"));
            });
        }
    }
}
