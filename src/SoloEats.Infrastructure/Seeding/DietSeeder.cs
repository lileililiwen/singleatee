using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SoloEats.Domain;
using SoloEats.DietEngine;

namespace SoloEats.Infrastructure.Seeding;

/// <summary>
/// Idempotently applies ingredient taxonomy and diet rule-set seeds.
/// Rule sets are stamped with a semantic version; re-seeding an existing version is a no-op,
/// while a new version deactivates the previous one and preserves stored-verdict provenance.
/// </summary>
public sealed class DietSeeder(SoloEatsDbContext db, ILogger<DietSeeder>? logger = null)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<SeedResult> ApplyAsync(CancellationToken ct = default)
    {
        var ingredientsAdded = await SeedIngredientsAsync(ct);
        // Rule-set seeds reference ingredient IDs, so persist the taxonomy first.
        if (ingredientsAdded > 0)
            await db.SaveChangesAsync(ct);

        var ruleSetsAdded = await SeedRuleSetsAsync(ct);
        if (ruleSetsAdded > 0)
            await db.SaveChangesAsync(ct);

        return new SeedResult(ingredientsAdded, ruleSetsAdded);
    }

    private async Task<int> SeedIngredientsAsync(CancellationToken ct)
    {
        var seeds = LoadJson<List<IngredientSeed>>("ingredients.json");

        var existingByName = await db.Ingredients
            .Include(i => i.Aliases)
            .ToDictionaryAsync(i => i.CanonicalName, i => i, ct);
        var existingAliases = await db.IngredientAliases.Select(a => a.Normalized).ToListAsync(ct);
        var existingAliasSet = existingAliases.ToHashSet();

        var added = 0;
        foreach (var seed in seeds)
        {
            if (!existingByName.TryGetValue(seed.Name, out var ingredient))
            {
                ingredient = new Ingredient
                {
                    CanonicalName = seed.Name,
                    Category = ParseCategory(seed.Category),
                    KcalPer100g = seed.Kcal,
                    ProteinPer100g = seed.Protein,
                    CarbsPer100g = seed.Carbs,
                    FatPer100g = seed.Fat,
                    Fodmap = ParseFodmap(seed.Fodmap),
                    FodmapSafeGrams = seed.FodmapSafeGrams,
                    IsCountable = seed.Countable,
                    ScalingClass = seed.ScalingClass is null
                        ? DefaultScalingClass(ParseCategory(seed.Category))
                        : Enum.Parse<ScalingClass>(seed.ScalingClass, ignoreCase: true),
                };
                db.Ingredients.Add(ingredient);
                existingByName[seed.Name] = ingredient;
                added++;
            }

            foreach (var alias in new[] { seed.Name }.Concat(seed.Aliases))
            {
                var normalized = AliasResolver.Normalize(alias);
                if (existingAliasSet.Contains(normalized)) continue;

                db.IngredientAliases.Add(new IngredientAlias { Normalized = normalized, Ingredient = ingredient });
                existingAliasSet.Add(normalized);
            }
        }
        return added;
    }

    private async Task<int> SeedRuleSetsAsync(CancellationToken ct)
    {
        var seeds = new List<DietRuleSetSeed>();
        foreach (var file in new[] { "standard.json", "mediterranean.json", "keto.json", "vegetarian.json", "vegan.json", "glutenfree.json", "lowfodmap.json" })
            seeds.Add(LoadJson<DietRuleSetSeed>(file));

        var added = 0;
        foreach (var seed in seeds)
        {
            var mode = ParseMode(seed.Mode);
            var exists = await db.DietRuleSets.AnyAsync(r => r.Mode == mode && r.Version == seed.Version, ct);
            if (exists) continue;

            // Deactivate prior versions of this mode.
            var prior = await db.DietRuleSets.Where(r => r.Mode == mode && r.IsActive).ToListAsync(ct);
            foreach (var p in prior) p.IsActive = false;

            var ruleSet = new DietRuleSet
            {
                Mode = mode,
                Version = seed.Version,
                CreatedAtUtc = DateTimeOffset.UtcNow,
                IsActive = true,
            };

            var ingredientIndex = await BuildIngredientIndexAsync(ct);            foreach (var rule in seed.Rules)
            {
                ruleSet.Rules.Add(new DietRule
                {
                    Kind = ParseKind(rule.Kind),
                    IngredientId = rule.Ingredient is null
                        ? null
                        : RequireIngredient(ingredientIndex, AliasResolver.Normalize(rule.Ingredient)),
                    Category = rule.Category is null ? null : ParseCategory(rule.Category),
                    ThresholdGrams = rule.ThresholdGrams,
                    Reason = rule.Reason,
                });
            }

            if (seed.Macro is { } m)
            {
                ruleSet.Macro = new MacroPreference
                {
                    CarbsMinPct = m.CarbsMinPct, CarbsMaxPct = m.CarbsMaxPct,
                    FatMinPct = m.FatMinPct, FatMaxPct = m.FatMaxPct,
                    ProteinMinPct = m.ProteinMinPct, ProteinMaxPct = m.ProteinMaxPct,
                    TolerancePct = m.TolerancePct,
                };
            }

            db.DietRuleSets.Add(ruleSet);
            added++;
            logger?.LogInformation("Seeded diet rule set {Mode} v{Version}", mode, seed.Version);
        }
        return added;
    }

    /// <summary>Index of every canonical name and alias (normalized) to ingredient id, so rule seeds may reference either.</summary>
    private async Task<IReadOnlyDictionary<string, int>> BuildIngredientIndexAsync(CancellationToken ct)
    {
        var canonical = await db.Ingredients
            .Include(i => i.Aliases)
            .ToDictionaryAsync(
                i => AliasResolver.Normalize(i.CanonicalName),
                i => i.Id,
                ct);
        foreach (var alias in await db.IngredientAliases.ToListAsync(ct))
            canonical.TryAdd(alias.Normalized, alias.IngredientId);
        return canonical;
    }

    private static int RequireIngredient(IReadOnlyDictionary<string, int> index, string name)
    {
        if (!index.TryGetValue(name, out var id))
            throw new InvalidOperationException($"Seed references unknown ingredient '{name}'. Add it to ingredients.json first.");
        return id;
    }

    private static T LoadJson<T>(string fileName)
    {
        var assembly = typeof(DietSeeder).Assembly;
        var ns = typeof(DietSeeder).Namespace ?? "SoloEats.Infrastructure";
        var resourceName = $"{ns.Replace("Seeding", "Seeds")}.{fileName}";
        using var stream = assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"Embedded seed resource '{resourceName}' not found.");
        return JsonSerializer.Deserialize<T>(stream, JsonOptions)
               ?? throw new InvalidOperationException($"Seed resource '{resourceName}' deserialized to null.");
    }

    private static IngredientCategory ParseCategory(string category) =>
        Enum.TryParse<IngredientCategory>(category, ignoreCase: true, out var c)
            ? c : throw new InvalidOperationException($"Unknown category '{category}'.");

    private static RuleKind ParseKind(string kind) =>
        Enum.TryParse<RuleKind>(kind, ignoreCase: true, out var k)
            ? k : throw new InvalidOperationException($"Unknown rule kind '{kind}'.");

    private static DietMode ParseMode(string mode) =>
        Enum.TryParse<DietMode>(mode, ignoreCase: true, out var m)
            ? m : throw new InvalidOperationException($"Unknown diet mode '{mode}'.");

    /// <summary>Category default: seasonings/spices/sweeteners scale sub-linearly.</summary>
    private static ScalingClass DefaultScalingClass(IngredientCategory category) =>
        category is IngredientCategory.Spice or IngredientCategory.Seasoning or IngredientCategory.Sweetener
            ? ScalingClass.NonLinear
            : ScalingClass.Linear;

    private static FodmapRating ParseFodmap(string? fodmap) =>
        Enum.TryParse<FodmapRating>(fodmap, ignoreCase: true, out var f) ? f : FodmapRating.Unknown;
}

public sealed record SeedResult(int IngredientsAdded, int RuleSetsAdded);
