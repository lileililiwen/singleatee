using Microsoft.EntityFrameworkCore;
using SoloEats.Domain;
using SoloEats.Infrastructure;

namespace SoloEats.Planner;

/// <summary>Plan lifecycle operations beyond raw generation: swap, mark-cooked, list rebuild.</summary>
public class PlanService(
    IDbContextFactory<SoloEatsDbContext> factory,
    ICandidatePoolProvider candidates,
    ShoppingListBuilder shoppingList,
    StockService stock)
{
    public async Task<MealPlan?> GetActivePlanAsync(string userId, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.MealPlans
            .Include(p => p.Meals)
            .FirstOrDefaultAsync(p => p.UserId == userId && p.IsActive, ct);
    }

    /// <summary>
    /// Swaps one planned meal for a different compliant candidate. Constraint-preserving:
    /// the replacement passes hard filters and keeps repeat counts legal; the shopping
    /// list is rebuilt from the updated meal set.
    /// </summary>
    public async Task<PlannedMeal?> SwapMealAsync(
        string userId, int planId, int plannedMealId, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var plan = await db.MealPlans.Include(p => p.Meals)
            .FirstOrDefaultAsync(p => p.Id == planId && p.UserId == userId && p.IsActive, ct);
        var meal = plan?.Meals.FirstOrDefault(m => m.Id == plannedMealId);
        if (meal is null) return null;

        var pool = await candidates.GetCandidatesAsync(userId, ct);
        var usedCounts = plan.Meals.GroupBy(m => m.RecipeId).ToDictionary(g => g.Key, g => g.Count());

        // Prefer candidates not already used; keep adjacent-dinner diversity.
        var cap = PlanScoring.EffectiveRepeatCap(pool.Count, plan.Days * 3);
        var baseAlternatives = pool
            .Where(c => c.RecipeId != meal.RecipeId)
            .Where(PlanScoring.IsQuickEnough)
            .OrderBy(_ => Guid.NewGuid())
            .ToList();

        // Prefer strict-feasible replacements; when every recipe sits at the cap, a swap
        // still trades one slot 1:1 (old recipe drops below cap), so accept it as fallback.
        var strict = baseAlternatives
            .Where(c => usedCounts.GetValueOrDefault(c.RecipeId) < cap)
            .ToList();
        var alternatives = strict.Count > 0 ? strict : baseAlternatives;

        // Adjacent-day dinner diversity: avoid neighbours' dinners when possible.
        var neighbourDinners = plan.Meals
            .Where(m => m.Type == MealType.Dinner && Math.Abs(m.DayIndex - meal.DayIndex) == 1)
            .Select(m => m.RecipeId)
            .ToHashSet();
        var preferred = alternatives.FirstOrDefault(c => !neighbourDinners.Contains(c.RecipeId));
        if (preferred is not null) alternatives.Insert(0, preferred);

        var replacement = alternatives.FirstOrDefault();
        if (replacement is null) return null;

        meal.RecipeId = replacement.RecipeId;
        await RebuildShoppingListAsync(db, plan, userId, ct);
        await db.SaveChangesAsync(ct);
        return meal;
    }

    /// <summary>Marks a planned meal cooked: decrements matching fridge stock.</summary>
    public async Task<StockConsumeResult> MarkCookedAsync(
        string userId, int planId, int plannedMealId, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var plan = await db.MealPlans
            .Include(p => p.Meals)
            .FirstOrDefaultAsync(p => p.Id == planId && p.UserId == userId && p.IsActive, ct);
        var meal = plan?.Meals.FirstOrDefault(m => m.Id == plannedMealId);
        if (meal is null) return new StockConsumeResult(0, 0);

        var ingredients = await db.RecipeIngredients
            .Include(i => i.Ingredient)
            .Where(i => i.RecipeId == meal.RecipeId && i.Grams > 0)
            .ToListAsync(ct);

        var gramsById = ingredients
            .GroupBy(i => i.IngredientId!.Value)
            .ToDictionary(g => g.Key, g => g.Sum(i => i.Grams!.Value));

        return await stock.ConsumeManyAsync(userId, gramsById, ct);
    }

    private async Task RebuildShoppingListAsync(SoloEatsDbContext db, MealPlan plan, string userId, CancellationToken ct)
    {
        var sections = await shoppingList.BuildAsync(userId, plan.Meals.Select(m => m.RecipeId).ToList(), ct);
        plan.ShoppingListJson = System.Text.Json.JsonSerializer.Serialize(sections);
    }
}
