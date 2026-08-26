using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace SoloEats.Tests;

/// <summary>
/// Web shell smoke + SEO + PWA checks: routes resolve in both auth states,
/// content pages are server-rendered with meta tags, PWA assets are valid.
/// </span>
public class WebShellTests
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private static WebApplicationFactory<Program> Factory() => new WebApplicationFactory<Program>()
        .WithWebHostBuilder(builder => builder.ConfigureServices(services =>
        {
            foreach (var d in services.Where(d =>
                    d.ServiceType == typeof(DbContextOptions<SoloEats.Infrastructure.SoloEatsDbContext>)
                    || d.ServiceType == typeof(IDbContextFactory<SoloEats.Infrastructure.SoloEatsDbContext>)).ToList())
                services.Remove(d);
            services.AddDbContextFactory<SoloEats.Infrastructure.SoloEatsDbContext>(
                o => o.UseInMemoryDatabase($"shell-{Guid.NewGuid()}"));
        }));

    [Theory]
    [InlineData("/")]
    [InlineData("/privacy")]
    [InlineData("/terms")]
    [InlineData("/refund")]
    [InlineData("/settings.html")]
    [InlineData("/import.html")]
    [InlineData("/fridge.html")]
    [InlineData("/planner.html")]
    [InlineData("/dashboard.html")]
    [InlineData("/manifest.webmanifest")]
    [InlineData("/sw.js")]
    [InlineData("/shell.css")]
    public async Task Nav_routes_resolve_anonymously(string path)
    {
        await using var factory = Factory();
        var client = factory.CreateClient();
        var res = await client.GetAsync(path);
        Assert.True(res.IsSuccessStatusCode, $"{path} → {(int)res.StatusCode}");
    }

    [Fact]
    public async Task Nav_routes_resolve_authenticated()
    {
        await using var factory = Factory();
        var client = factory.CreateClient();

        var email = $"u{Guid.NewGuid():N}@test.dev";
        var register = await client.PostAsJsonAsync("/api/auth/register", new { email, password = "test-password-1" });
        register.EnsureSuccessStatusCode();
        var token = (await register.Content.ReadFromJsonAsync<JsonElement>(Json)).GetProperty("token").GetString()!;
        client.DefaultRequestHeaders.Authorization = new("Bearer", token);

        foreach (var path in new[] { "/", "/privacy", "/dashboard.html", "/planner.html" })
        {
            var res = await client.GetAsync(path);
            Assert.True(res.IsSuccessStatusCode, $"{path} → {(int)res.StatusCode}");
        }
    }

    [Fact]
    public async Task Home_page_is_server_rendered_with_positioning_pricing_and_meta()
    {
        await using var factory = Factory();
        var html = await factory.CreateClient().GetStringAsync("/");

        Assert.Contains("<title>SoloEats", html);
        Assert.Contains("name=\"description\"", html);
        Assert.Contains("exactly one serving", html);          // positioning
        Assert.Contains("$5.99", html);                        // pricing
        Assert.Contains("$49.99", html);
        Assert.Contains("href=\"/settings.html\">Start free", html); // CTA
        // Footer legal links present in SSR HTML.
        Assert.Contains("href=\"/privacy\"", html);
        Assert.Contains("href=\"/terms\"", html);
        Assert.Contains("href=\"/refund\"", html);
    }

    [Theory]
    [InlineData("/privacy", "Privacy Policy")]
    [InlineData("/terms", "Terms of Service")]
    [InlineData("/refund", "Refund Policy")]
    public async Task Legal_pages_render_versioned_content(string path, string title)
    {
        await using var factory = Factory();
        var html = await factory.CreateClient().GetStringAsync(path);

        Assert.Contains(title, html);
        Assert.Contains("Version 1.0.0", html);
        Assert.Contains("Effective 2026-08-26", html);
    }

    [Fact]
    public async Task Unknown_legal_key_returns_404()
    {
        await using var factory = Factory();
        var res = await factory.CreateClient().GetAsync("/no-such-policy");
        Assert.Equal(System.Net.HttpStatusCode.NotFound, res.StatusCode);
    }

    [Fact]
    public async Task Pwa_manifest_is_valid_and_installable()
    {
        await using var factory = Factory();
        var json = await factory.CreateClient().GetStringAsync("/manifest.webmanifest");
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        Assert.Equal("SoloEats — dietary planning for one", root.GetProperty("name").GetString());
        Assert.Equal("standalone", root.GetProperty("display").GetString());
        Assert.True(root.GetProperty("icons").GetArrayLength() >= 1);
        Assert.False(string.IsNullOrWhiteSpace(root.GetProperty("start_url").GetString()));

        // Service worker served with JS content type.
        var client = factory.CreateClient();
        var sw = await client.GetAsync("/sw.js");
        Assert.True(sw.IsSuccessStatusCode);
        Assert.Contains("javascript", sw.Content.Headers.ContentType!.MediaType);
    }

    [Fact]
    public async Task Summary_endpoint_requires_auth_and_reports_profile_state()
    {
        await using var factory = Factory();
        var client = factory.CreateClient();

        var anon = await client.GetAsync("/api/me/summary");
        Assert.Equal(System.Net.HttpStatusCode.Unauthorized, anon.StatusCode);

        var email = $"u{Guid.NewGuid():N}@test.dev";
        var register = await client.PostAsJsonAsync("/api/auth/register", new { email, password = "test-password-1" });
        var token = (await register.Content.ReadFromJsonAsync<JsonElement>(Json)).GetProperty("token").GetString()!;
        client.DefaultRequestHeaders.Authorization = new("Bearer", token);

        var summary = await (await client.GetAsync("/api/me/summary")).Content.ReadFromJsonAsync<JsonElement>(Json);
        Assert.False(summary.GetProperty("hasProfile").GetBoolean());
        Assert.False(summary.GetProperty("isPro").GetBoolean());
        Assert.Equal(3, summary.GetProperty("maxPlanDays").GetInt32());
    }
}
