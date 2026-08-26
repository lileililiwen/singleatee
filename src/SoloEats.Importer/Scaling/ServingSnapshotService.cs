using Microsoft.EntityFrameworkCore;
using SoloEats.Domain;
using SoloEats.DietEngine;
using SoloEats.Importer.Conversions;
using SoloEats.Infrastructure;

namespace SoloEats.Importer.Scaling;

/// <summary>
/// Builds and persists the permanent single-serving snapshot for a recipe
/// (spec: every imported recipe permanently stores a 1-serving version).
/// Also used as the idempotent backfill for recipes imported before this feature.
/// </summary>
public class ServingSnapshotService(
    IDbContextFactory<SoloEatsDbContext> factory,
    IIngredientResolver resolver,
    UnitConversionService conversions,
    ServingScaler scaler)
{
    public async Task CreateOrUpdateSnapshotAsync(int recipeId, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var recipe = await db.Recipes
            .Include(r => r.Ingredients)
            .ThenInclude(i => i.Ingredient)
            .FirstOrDefaultAsync(r => r.Id == recipeId, ct);
        if (recipe is null) return;

        var snapshot = await BuildAsync(recipe, ct);
        var existing = await db.RecipeServingSnapshots
            .FirstOrDefaultAsync(s => s.RecipeId == recipeId && s.Servings == snapshot.Servings, ct);

        if (existing is null)
        {
            db.RecipeServingSnapshots.Add(snapshot);
        }
        else
        {
            existing.ItemsJson = snapshot.ItemsJson;
        }
        await db.SaveChangesAsync(ct);
    }

    /// <summary>Backfills snapshots for every recipe missing one. Idempotent.</summary>
    public async Task<int> BackfillAllAsync(CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var recipeIdsMissingSnapshot = await db.Recipes
            .Where(r => !db.RecipeServingSnapshots.Any(s => s.RecipeId == r.Id && s.Servings == 1))
            .Select(r => r.Id)
            .ToListAsync(ct);

        foreach (var recipeId in recipeIdsMissingSnapshot)
            await CreateOrUpdateSnapshotAsync(recipeId, ct);

        return recipeIdsMissingSnapshot.Count;
    }

    internal async Task<RecipeServingSnapshot> BuildAsync(Recipe recipe, CancellationToken ct)
    {
        var items = new List<SnapshotItem>();
        foreach (var ingredient in recipe.Ingredients.OrderBy(i => i.Id))
        {
            var canonicalName = ingredient.Ingredient?.CanonicalName ?? ingredient.Name;
            var resolution = resolver.Resolve(canonicalName);
            var isCountable = ingredient.Ingredient?.IsCountable ?? false;
            var pieceWeight = isCountable ? conversions.GetPieceWeight(resolution.CanonicalName ?? canonicalName) : null;

            var result = scaler.ScaleIngredient(
                new ScaleIngredientInput(
                    ingredient.Name,
                    resolution.CanonicalName,
                    ingredient.Category ?? resolution.Category,
                    ingredient.Grams,
                    isCountable,
                    pieceWeight),
                Math.Max(1, recipe.OriginalServings),
                targetServings: 1);

            items.Add(new SnapshotItem(
                ingredient.RawQuantity ?? ingredient.Name,
                result.OriginalGrams,
                result.ScaledGrams,
                result.ToTaste,
                result.Guidance));
        }

        var snapshot = new RecipeServingSnapshot { RecipeId = recipe.Id, Servings = 1 };
        snapshot.SetItems(items);
        return await Task.FromResult(snapshot);
    }
}
