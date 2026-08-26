using Microsoft.EntityFrameworkCore;
using SoloEats.Domain;
using SoloEats.DietEngine;
using SoloEats.Infrastructure;

namespace SoloEats.Planner;

/// <summary>
/// Taxonomy-driven snack candidates: small predefined templates that the engine
/// validates against the user's active diet; only compliant ones surface.
/// On add-to-plan we persist them as real Recipes (SourceUrl=llm://snack-...) so
/// shopping lists and macros see them uniformly.
/// </summary>
public class SnackCandidateService(
    IDbContextFactory<SoloEatsDbContext> factory,
    UserComplianceEvaluator evaluator,
    IIngredientResolver resolver)
{
    public static readonly IReadOnlyList<SnackTemplate> Templates = new List<SnackTemplate>
    {
        // Each template: (canonical names + grams). Empty slots mean "no second item".
        new("Greek yogurt + honey", ["greek yogurt", "honey"], [150, 10]),
        new("Greek yogurt + berries", ["greek yogurt", "blueberries"], [150, 60]),
        new("Apple + peanut butter", ["apple", "peanut butter"], [150, 20]),
        new("Apple + almonds", ["apple", "almonds"], [150, 25]),
        new("Banana + walnuts", ["banana", "walnuts"], [120, 15]),
        new("Banana + almonds", ["banana", "almonds"], [120, 20]),
        new("Cheese + almonds", ["cheddar cheese", "almonds"], [40, 25]),
        new("Mozzarella + walnuts", ["mozzarella", "walnuts"], [40, 20]),
        new("Almonds", ["almonds"], [30]),
        new("Walnuts", ["walnuts"], [30]),
        new("Cottage cheese + berries", ["cottage cheese", "blueberries"], [120, 50]),
        new("Boiled egg + almonds", ["eggs", "almonds"], [50, 25]),
        new("Carrot + hummus", ["carrot", "hummus"], [100, 40]),
    };

    /// <summary>Engine-validated snack candidates for the given meal type within remaining kcal budget.</summary>
    public async Task<IReadOnlyList<SnackCandidate>> GetSnackCandidatesAsync(
        string userId, MealType slotType, int? remainingDailyKcal, CancellationToken ct = default)
    {
        if (slotType is not (MealType.SnackMorning or MealType.SnackAfternoon))
            return [];

        var ctx = await evaluator.GetContextAsync(userId, ct);
        var budget = remainingDailyKcal ?? int.MaxValue;

        var results = new List<SnackCandidate>();
        foreach (var template in Templates)
        {
            var (canonical, grams, allResolved) = ResolveTemplate(template);
            if (!allResolved) continue;

            var verdict = await evaluator.EvaluateAsync(ctx, canonical.Select((n, i) => new ParsedIngredient(n, grams[i])).ToList(), ct);
            if (verdict.Type != VerdictType.Compliant) continue;

            var kcal = await EstimatedKcalAsync(canonical, grams, ct);
            if (kcal > budget + 80) continue; // generous slack for filling
            results.Add(new SnackCandidate(template.Title, canonical, grams, kcal));
        }

        return results;
    }

    private (IReadOnlyList<string> Canonical, IReadOnlyList<double> Grams, bool Resolved) ResolveTemplate(SnackTemplate t)
    {
        var canonical = new List<string>(t.Names.Count);
        var grams = new List<double>(t.Grams.Count);
        var ok = true;
        for (var i = 0; i < t.Names.Count; i++)
        {
            var res = resolver.Resolve(t.Names[i]);
            if (res.Unresolved) { ok = false; break; }
            canonical.Add(res.CanonicalName!);
            grams.Add(t.Grams[i]);
        }
        return (canonical, grams, ok);
    }

    /// <summary>Persist a snack as a real Recipe (so shopping lists and macros work uniformly).</summary>
    public async Task<int> PersistSnackAsync(string userId, SnackCandidate snack, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var url = $"llm://snack/{Guid.NewGuid():N}";
        var recipe = new Recipe
        {
            UserId = userId,
            SourceUrl = url,
            Title = snack.Title,
            PrepMinutes = 2,
            CookMinutes = 0,
            OriginalServings = 1,
            Steps = ["Combine the ingredients in a bowl or plate and eat."],
            Verdict = VerdictType.Compliant,
            RuleSetVersion = "snack-candidate",
        };
        for (var i = 0; i < snack.Names.Count; i++)
        {
            var ing = await db.Ingredients.FirstAsync(x => x.CanonicalName == snack.Names[i]);
            recipe.Ingredients.Add(new RecipeIngredient
            {
                Name = snack.Names[i],
                RawQuantity = $"{snack.Grams[i]:0.#} g",
                Grams = snack.Grams[i],
                IngredientId = ing.Id,
                Category = ing.Category,
            });
        }
        db.Recipes.Add(recipe);
        await db.SaveChangesAsync(ct);
        return recipe.Id;
    }

    /// <summary>Loads kcal/100g from the taxonomy and sums per-canonical amounts.</summary>
    private async Task<double> EstimatedKcalAsync(
        IReadOnlyList<string> canonical, IReadOnlyList<double> grams, CancellationToken ct)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var names = canonical.ToHashSet();
        var ingredients = await db.Ingredients.AsNoTracking()
            .Where(i => names.Contains(i.CanonicalName) && i.KcalPer100g != null)
            .ToDictionaryAsync(i => i.CanonicalName, i => i.KcalPer100g ?? 0, ct);
        double total = 0;
        for (var i = 0; i < canonical.Count; i++)
            if (ingredients.TryGetValue(canonical[i], out var kcal)) total += grams[i] * kcal / 100.0;
        return total;
    }
}

public sealed record SnackCandidate(string Title, IReadOnlyList<string> Names, IReadOnlyList<double> Grams, double Kcal);

public sealed record SnackTemplate(string Title, IReadOnlyList<string> Names, IReadOnlyList<double> Grams);