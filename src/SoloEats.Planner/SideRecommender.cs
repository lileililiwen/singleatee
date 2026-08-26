using Microsoft.EntityFrameworkCore;
using SoloEats.Domain;
using SoloEats.DietEngine;
using SoloEats.Infrastructure;

namespace SoloEats.Planner;

public sealed record SideSuggestion(string RecipeTitle, int RecipeId, double MatchScore, string Reason);

/// <summary>Read-time dinner-side suggestions ranked by open-pack reuse within the week.</summary>
public class SideRecommender(
    IDbContextFactory<SoloEatsDbContext> factory,
    UserComplianceEvaluator evaluator)
{
    public async Task<IReadOnlyList<SideSuggestion>> SuggestForDinnerAsync(
        string userId, int dinnerRecipeId, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var dinner = await db.Recipes.AsNoTracking()
            .Include(r => r.Ingredients).ThenInclude(i => i.Ingredient)
            .FirstOrDefaultAsync(r => r.Id == dinnerRecipeId, ct);
        if (dinner is null) return [];

        // Aggregate the week: every ingredient already in use across planned dinners.
        var weekMeals = await db.PlannedMeals.AsNoTracking()
            .Include(m => m.MealPlan)
            .Where(m => m.MealPlan.IsActive && m.MealPlan.UserId == userId && m.Type == MealType.Dinner)
            .ToListAsync(ct);
        var recipeIds = weekMeals.Select(m => m.RecipeId).Where(id => id != dinnerRecipeId).Distinct().ToList();
        var otherRecipes = await db.Recipes.AsNoTracking()
            .Include(r => r.Ingredients).ThenInclude(i => i.Ingredient)
            .Where(r => recipeIds.Contains(r.Id))
            .ToListAsync(ct);

        // Ingredient frequency across the rest of the week.
        var ingredientCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var r in otherRecipes)
            foreach (var i in r.Ingredients)
                if (i.Ingredient?.CanonicalName is { } n)
                    ingredientCounts[n] = ingredientCounts.GetValueOrDefault(n) + 1;

        var dinnerNames = dinner.Ingredients.Select(i => i.Ingredient?.CanonicalName).Where(n => n is not null).ToHashSet();
        var candidates = new List<SideSuggestion>();
        var ctx = await evaluator.GetContextAsync(userId, ct);

        foreach (var (name, count) in ingredientCounts.OrderByDescending(kv => kv.Value))
        {
            if (dinnerNames.Contains(name)) continue;
            // Verify the candidate side itself is compliant.
            var verdict = await evaluator.EvaluateAsync(ctx, [new ParsedIngredient(name, 100)], ct);
            if (verdict.Type == VerdictType.NonCompliant) continue;
            candidates.Add(new SideSuggestion($"Side: {name}", RecipeId: 0, MatchScore: count, Reason: $"used in {count} other dinner(s) this week"));
            if (candidates.Count >= 3) break;
        }
        return candidates;
    }
}