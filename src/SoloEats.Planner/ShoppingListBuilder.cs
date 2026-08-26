using Microsoft.EntityFrameworkCore;
using SoloEats.Domain;
using SoloEats.DietEngine;
using SoloEats.Infrastructure;

namespace SoloEats.Planner;

/// <summary>
/// Builds the consolidated shopping list: quantities netted against fridge stock,
/// aggregated across meals, grouped by supermarket aisle. Deterministic set arithmetic — no LLM.
/// </summary>
public class ShoppingListBuilder(
    IDbContextFactory<SoloEatsDbContext> factory,
    IIngredientResolver resolver,
    PackSizeCatalog packs)
{
    /// <summary>
    /// Aggregates per-serving ingredient needs of the planned recipes, nets out current stock,
    /// rounds purchases up to pack sizes, and groups by aisle.
    /// </summary>
    public async Task<IReadOnlyList<ShoppingListSection>> BuildAsync(
        string userId, IReadOnlyCollection<int> recipeIds, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);

        // 1. Aggregate needed grams per canonical ingredient across all planned meals.
        var needed = new Dictionary<string, (double Grams, IngredientCategory? Category)>(StringComparer.OrdinalIgnoreCase);
        foreach (var ri in await db.RecipeIngredients
            .Include(i => i.Ingredient)
            .Where(i => recipeIds.Contains(i.RecipeId))
            .ToListAsync(ct))
        {
            if (ri.Grams is not { } grams || grams <= 0) continue;
            var canonical = ri.Ingredient?.CanonicalName ?? ri.Name;
            var category = ri.Category ?? ri.Ingredient?.Category;
            if (category is null)
            {
                // Unlinked rows (legacy/LLM drafts): derive category from the taxonomy.
                category = resolver.Resolve(canonical).Category;
            }
            var (sum, mergedCategory) = needed.TryGetValue(canonical, out var existing)
                ? (existing.Grams + grams, existing.Category ?? category)
                : (grams, category);
            needed[canonical] = (sum, mergedCategory);
        }

        // 2. Net against current inventory (never below zero).
        var stock = await db.StockItems.AsNoTracking()
            .Where(i => i.UserId == userId && i.Quantity > 0)
            .GroupBy(i => i.IngredientId)
            .Select(g => new { IngredientId = g.Key, Grams = g.Sum(i => i.Quantity) })
            .ToDictionaryAsync(x => x.IngredientId, x => x.Grams, ct);

        var names = needed.Keys.ToList();
        var idByName = await db.Ingredients
            .Where(i => names.Contains(i.CanonicalName))
            .ToDictionaryAsync(i => i.CanonicalName, i => (int?)(int?)i.Id, ct);

        var lines = new List<ShoppingListItem>(needed.Count);
        foreach (var (canonical, (grams, category)) in needed)
        {
            var stockGrams = idByName.TryGetValue(canonical, out var id) && id is not null && stock.TryGetValue(id.Value, out var s)
                ? s : 0;
            var toBuy = Math.Max(grams - stockGrams, 0);
            if (toBuy <= 0) continue;

            // Round purchase up to pack granularity to reflect real shopping.
            var pack = packs.PackFor(canonical, category);
            var buyRounded = Math.Ceiling(toBuy / pack) * pack;

            lines.Add(new ShoppingListItem(canonical, Math.Round(grams, 1), Math.Round(buyRounded, 1), AisleMap.AisleFor(canonical, category)));
        }

        // 3. Group by aisle with stable ordering.
        return lines
            .GroupBy(l => l.Aisle)
            .OrderBy(g => g.Key)
            .Select(g => (ShoppingListSection)new ShoppingListSection(g.Key, g.OrderBy(l => l.CanonicalName).ToList()))
            .ToList();
    }
}
