using Microsoft.EntityFrameworkCore;
using SoloEats.Domain;
using SoloEats.DietEngine;
using SoloEats.Importer.Extraction;
using SoloEats.Infrastructure;

namespace SoloEats.Planner;

/// <summary>
/// Enriches thin candidate pools by asking the LLM for single-serving recipe ideas that fit
/// the user's diet mode and stocked ingredients. Every synthesized recipe is parsed, converted
/// to grams, validated deterministically by the rule engine, and auto-imported into the library —
/// nothing reaches a plan without passing the same checks as an imported URL.
/// </summary>
public class LlmRecipeSynthesizer(
    IDbContextFactory<SoloEatsDbContext> factory,
    ILlmClient llm,
    IIngredientResolver resolver,
    IDietaryRuleEngine engine,
    SoloEats.Importer.Conversions.UnitConversionService conversions)
{
    public bool Enabled => llm.IsConfigured;

    private const string SystemPrompt =
        """
        You create simple single-serving recipes. Respond with JSON only:
        { "recipes": [ { "title": string, "minutes": number, "ingredients": [{ "name": string, "grams": number }] } ] }
        Constraints: each recipe serves exactly 1 person; max 8 ingredients; use everyday supermarket items;
        respect the requested diet strictly.
        """;

    public async Task<int> SynthesizeIntoLibraryAsync(
        string userId, DietMode mode, int count = 6, CancellationToken ct = default)
    {
        if (!Enabled) return 0;

        await using var db = await factory.CreateDbContextAsync(ct);

        var stockNames = await db.StockItems.AsNoTracking()
            .Include(i => i.Ingredient)
            .Where(i => i.UserId == userId && i.Quantity > 0)
            .Select(i => i.Ingredient.CanonicalName)
            .Take(15)
            .ToListAsync(ct);

        var content = await llm.CompleteJsonAsync(SystemPrompt,
            $"Diet: {mode}. Create {count} dinner-or-lunch recipes for one person." +
            (stockNames.Count > 0 ? $" Prefer using some of: {string.Join(", ", stockNames)}." : ""), ct);
        if (content is null) return 0;

        var created = 0;
        foreach (var recipe in ParseRecipes(content))
        {
            if (recipe.Title is null || recipe.Ingredients.Count == 0) continue;

            // Convert + validate deterministically before saving anything.
            var blacklistIds = await db.ProfileBlacklistItems
                .Where(i => i.UserId == userId).Select(i => i.IngredientId).ToListAsync(ct);

            var parsed = new List<ParsedIngredient>();
            var rows = new List<RecipeIngredient>();
            foreach (var (name, grams) in recipe.Ingredients)
            {
                var resolution = resolver.Resolve(name);
                var canonical = resolution.CanonicalName ?? name;
                parsed.Add(new ParsedIngredient(canonical, grams));
                rows.Add(new RecipeIngredient
                {
                    Name = name.Trim(),
                    RawQuantity = $"{grams:0.#} g",
                    Grams = grams,
                    IngredientId = resolution.IngredientId,
                    Category = resolution.Category,
                });
            }

            var verdict = await engine.EvaluateAsync(mode, parsed, blacklistIds, ct);
            if (verdict.Type != VerdictType.Compliant) continue;

            var sourceUrl = $"llm://{mode:N}/{Guid.NewGuid():N}";
            if (await db.Recipes.AnyAsync(r => r.UserId == userId && r.SourceUrl == sourceUrl, ct)) continue;

            var entity = new Recipe
            {
                UserId = userId,
                SourceUrl = sourceUrl,
                Title = recipe.Title!.Trim(),
                PrepMinutes = 10,
                CookMinutes = Math.Max(5, recipe.Minutes - 10),
                OriginalServings = 1,
                Steps = ["Prepare ingredients.", "Combine and cook — see your own adjustments."],
                Verdict = verdict.Type,
                RuleSetVersion = verdict.RuleSetVersion,
            };
            foreach (var row in rows) entity.Ingredients.Add(row);
            db.Recipes.Add(entity);
            created++;
        }

        if (created > 0) await db.SaveChangesAsync(ct);
        return created;
    }

    internal static IReadOnlyList<(string? Title, int Minutes, IReadOnlyList<(string Name, double Grams)> Ingredients)> ParseRecipes(string json)
    {
        try
        {
            using var doc = System.Text.Json.JsonDocument.Parse(json);
            if (!doc.RootElement.TryGetProperty("recipes", out var arr) || arr.ValueKind != System.Text.Json.JsonValueKind.Array)
                return [];

            var result = new List<(string?, int, IReadOnlyList<(string, double)>)>();
            foreach (var el in arr.EnumerateArray())
            {
                if (el.ValueKind != System.Text.Json.JsonValueKind.Object) continue;
                var title = el.TryGetProperty("title", out var t) && t.ValueKind == System.Text.Json.JsonValueKind.String ? t.GetString() : null;
                var minutes = el.TryGetProperty("minutes", out var m) && m.ValueKind == System.Text.Json.JsonValueKind.Number && m.TryGetInt32(out var mi) ? mi : 30;

                var ingredients = new List<(string, double)>();
                if (el.TryGetProperty("ingredients", out var ingArr) && ingArr.ValueKind == System.Text.Json.JsonValueKind.Array)
                    foreach (var ing in ingArr.EnumerateArray())
                    {
                        if (ing.ValueKind != System.Text.Json.JsonValueKind.Object) continue;
                        var n = ing.TryGetProperty("name", out var pn) && pn.ValueKind == System.Text.Json.JsonValueKind.String ? pn.GetString() : null;
                        var g = ing.TryGetProperty("grams", out var pg) && pg.ValueKind == System.Text.Json.JsonValueKind.Number ? pg.GetDouble() : 0;
                        if (!string.IsNullOrWhiteSpace(n) && g > 0) ingredients.Add((n!, g));
                    }
                result.Add((title, minutes, ingredients));
            }
            return result;
        }
        catch (System.Text.Json.JsonException)
        {
            return [];
        }
    }
}
