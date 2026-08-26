using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.AspNetCore.OutputCaching;
using SoloEats.Domain;
using SoloEats.Infrastructure;

namespace SoloEats.Api;

/// <summary>
/// Public, crawlable SEO pages: per-diet-mode landings, query search, gated recipe detail,
/// and sitemap.xml. Fully server-rendered (no JS required), output-cached 60 minutes.
/// Anonymous responses never include full steps or gram quantities — teasers only.
/// </summary>
public static class SeoEndpoints
{
    private static readonly Dictionary<string, DietMode> ModeBySlug = Enum.GetValues<DietMode>()
        .ToDictionary(m => m.ToString().ToLowerInvariant(), m => m);

    public static void MapSeoEndpoints(this WebApplication app)
    {
        app.MapGet("/recipes", LandingAsync).CacheOutput(p => p.Expire(TimeSpan.FromMinutes(60)).Tag("seo"));
        foreach (var slug in ModeBySlug.Keys)
        {
            app.MapGet($"/recipes/{slug}", (HttpContext ctx) => LandingAsync(ctx))
                .CacheOutput(p => p.Expire(TimeSpan.FromMinutes(60)).Tag("seo"));
            app.MapGet($"/recipes/{slug}/search", (HttpContext ctx) => LandingAsync(ctx))
                .CacheOutput(p => p.Expire(TimeSpan.FromMinutes(60)).Tag("seo"));
            app.MapGet($"/recipes/{slug}/{{id:int}}", (HttpContext ctx) => DetailAsync(ctx))
                .CacheOutput(p => p.Expire(TimeSpan.FromMinutes(60)).Tag("seo"));
        }
        app.MapGet("/sitemap.xml", SitemapAsync).CacheOutput(p => p.Expire(TimeSpan.FromMinutes(60)).Tag("seo"));
    }

    /// <summary>Evicts all SEO pages after re-indexing.</summary>
    public static async Task EvictSeoCacheAsync(HttpContext http)
    {
        var store = http.RequestServices.GetRequiredService<IOutputCacheStore>();
        await store.EvictByTagAsync("seo", http.RequestAborted);
    }

    // ---- Handlers ----

    private static async Task LandingAsync(HttpContext http)
    {
        var path = http.Request.Path.Value?.TrimEnd('/') ?? "";
        var segments = path.Split('/');
        var modeSlug = segments.Length > 2 ? segments[2].ToLowerInvariant() : "standard";
        var isSearch = path.EndsWith("/search");
        var query = http.Request.Query["q"].ToString().Trim();

        if (!ModeBySlug.TryGetValue(modeSlug, out var mode))
        {
            http.Response.StatusCode = 404;
            return;
        }

        await using var db = http.RequestServices.GetRequiredService<SoloEatsDbContext>();
        var queryable = db.PublicRecipeIndex.AsNoTracking().Where(r => r.Mode == mode);

        if (isSearch && !string.IsNullOrEmpty(query))
        {
            // Relevance: title match > summary match; fresher first as tiebreak.
            queryable = queryable
                .Where(r => r.Title.ToLower().Contains(query.ToLower()) || r.Summary.ToLower().Contains(query.ToLower()))
                .OrderByDescending(r => r.Title.ToLower().StartsWith(query.ToLower()))
                .ThenByDescending(r => r.Title.ToLower().Contains(query.ToLower()))
                .ThenByDescending(r => r.IndexedAtUtc);
        }
        else
        {
            queryable = queryable.OrderByDescending(r => r.RelevanceScore).ThenByDescending(r => r.IndexedAtUtc);
        }

        var results = await queryable.Take(24).ToListAsync();
        var label = mode.ToString();

        var canonical = isSearch ? $"/recipes/{modeSlug}" : $"/recipes/{modeSlug}";
        var title = isSearch
            ? $"{query} — {label} recipes for one | SoloEats"
            : $"{label} single-serving recipes for one person | SoloEats";
        var description = isSearch
            ? $"{label}-compliant single-serving recipes matching '{query}'. Portioned for one, validated against {label} rules."
            : $"Free {label} recipes portioned for one person. Every recipe is validated against {label} rules and scaled to a single serving.";

        var itemsHtml = string.Join("", results.Select(r =>
        {
            var detailUrl = $"/recipes/{modeSlug}/{r.Id}";
            return $"""
                <li>
                  <a href="{detailUrl}"><b>{Esc(r.Title)}</b></a><br>
                  <small>{Esc(r.Summary)}</small><br>
                  <small>{r.IngredientCount} ingredients · ~{r.TotalMinutes} min</small>
                </li>
                """;
        }));

        var jsonLd = JsonSerializer.Serialize(new
        {
            @context = "https://schema.org",
            @type = "ItemList",
            name = title,
            numberOfItems = results.Count,
            itemListElement = results.Select((r, i) => new
            {
                @type = "ListItem",
                position = i + 1,
                url = $"https://soloates.example{detailUrl(r)}",
                name = r.Title,
            }),
        });

        http.Response.ContentType = "text/html; charset=utf-8";
        await http.Response.WriteAsync($$"""
            <!DOCTYPE html>
            <html lang="en">
            <head>
              <meta charset="utf-8">
              <title>{{title}}</title>
              <meta name="description" content="{{description}}">
              <link rel="canonical" href="https://soloates.example{{canonical}}">
              <script type="application/ld+json">{{jsonLd}}</script>
            </head>
            <body>
              <h1>{{(isSearch ? $"Results for “{Esc(query)}”" : $"{label} recipes for one")}}</h1>
              <p>{{description}}</p>
              <form method="get" action="/recipes/{{modeSlug}}/search">
                <input type="text" name="q" placeholder="e.g. salmon dinner" value="{{Esc(query)}}">
                <button type="submit">Search</button>
              </form>
              <ul>{{itemsHtml}}</ul>
              <p><a href="/">SoloEats — dietary planning for people who cook for one</a></p>
            </body>
            </html>
            """);
    }

    private static async Task DetailAsync(HttpContext http)
    {
        var segments = http.Request.Path.Value!.Split('/');
        var modeSlug = segments.Length > 2 ? segments[2].ToLowerInvariant() : "";
        if (!int.TryParse(segments[^1], out var id) || !ModeBySlug.TryGetValue(modeSlug, out var mode))
        {
            http.Response.StatusCode = 404;
            return;
        }

        await using var db = http.RequestServices.GetRequiredService<SoloEatsDbContext>();
        var recipe = await db.PublicRecipeIndex.AsNoTracking()
            .FirstOrDefaultAsync(r => r.Id == id && r.Mode == mode);
        if (recipe is null)
        {
            http.Response.StatusCode = 404;
            return;
        }

        // Server-side teaser gating: full content never leaves the server for anonymous visitors.
        var authenticated = http.User.Identity?.IsAuthenticated == true;
        var steps = ParseArray(recipe.StepsJson);
        var ingredients = ParseIngredients(recipe.IngredientsJson);

        var stepsHtml = authenticated
            ? string.Join("", steps.Select(s => $"<li>{Esc(s)}</li>"))
            : "";
        var ingredientsHtml = authenticated
            ? string.Join("", ingredients.Select(i => $"<li>{Esc(i.Name)} — {i.Grams:0.#} g</li>"))
            : $"<p>This recipe uses {recipe.IngredientCount} everyday ingredients.</p>";

        var gateHtml = authenticated ? "" : $"""
            <div style="border:1px solid #ddd;border-radius:8px;padding:1rem;margin:1rem 0">
              <b>Cooking this tonight?</b>
              <p>Create a free account to see full ingredients with exact single-serving amounts, step-by-step instructions, and automatic shopping lists that reuse what's already in your fridge.</p>
              <a href="/settings.html">Sign up free</a> · <a href="/settings.html">Sign in</a>
            </div>
            """;

        var title = $"{recipe.Title} ({mode} recipe for one) | SoloEats";
        var description = recipe.Summary;

        http.Response.ContentType = "text/html; charset=utf-8";
        await http.Response.WriteAsync($$"""
            <!DOCTYPE html>
            <html lang="en">
            <head>
              <meta charset="utf-8">
              <title>{{title}}</title>
              <meta name="description" content="{{description}}">
              <link rel="canonical" href="https://soloates.example/recipes/{{modeSlug}}">
              <script type="application/ld+json">{{JsonSerializer.Serialize(new {
                  @context = "https://schema.org",
                  @type = "Recipe",
                  name = recipe.Title,
                  description = recipe.Summary,
                  totalTime = $"PT{recipe.TotalMinutes}M",
                  recipeYield = "1 serving",
                  author = new { @type = "Organization", name = "SoloEats" },
              })}}</script>
            </head>
            <body>
              <h1>{{Esc(recipe.Title)}}</h1>
              <p>{{Esc(recipe.Summary)}}</p>
              <p>Source: <a href="{{Esc(recipe.SourceUrl)}}" rel="noopener nofollow">{{Esc(new Uri(recipe.SourceUrl).Host)}}</a></p>
              <h2>Ingredients</h2>
              {{ingredientsHtml}}
              <h2>Steps</h2>
              {{(authenticated ? $"<ol>{stepsHtml}</ol>" : "<p>Full steps are available to members.</p>")}}
              {{gateHtml}}
              <p><a href="/recipes/{{modeSlug}}">More {{modeSlug}} recipes for one</a></p>
            </body>
            </html>
            """);
    }

    private static async Task SitemapAsync(HttpContext http)
    {
        const string origin = "https://soloates.example";
        var urls = new List<string> { "/", "/recipes" };
        urls.AddRange(ModeBySlug.Keys.Select(slug => $"/recipes/{slug}"));

        http.Response.ContentType = "application/xml";
        await http.Response.WriteAsync(
            "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n" +
            "<urlset xmlns=\"http://www.sitemaps.org/schemas/sitemap/0.9\">\n" +
            string.Join("", urls.Select(u => $"  <url><loc>{origin}{u}</loc></url>\n")) +
            "</urlset>");
    }

    private static string detailUrl(PublicRecipeIndex r) =>
        $"/recipes/{r.Mode.ToString().ToLowerInvariant()}/{r.Id}";

    private static string Esc(string text) =>
        text.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;");

    private static IReadOnlyList<string> ParseArray(string json)
    {
        try { return JsonSerializer.Deserialize<List<string>>(json) ?? []; }
        catch (JsonException) { return []; }
    }

    private static IReadOnlyList<(string Name, double Grams)> ParseIngredients(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<List<JsonElement>>(json)?
                .Select(e => (
                    Name: e.GetProperty("name").GetString() ?? "",
                    Grams: e.GetProperty("grams").GetDouble()))
                .ToList() ?? [];
        }
        catch (JsonException) { return []; }
    }
}
