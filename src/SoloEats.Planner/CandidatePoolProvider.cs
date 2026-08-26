using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using SoloEats.Domain;
using SoloEats.DietEngine;
using SoloEats.Infrastructure;

namespace SoloEats.Planner;

/// <summary>A library recipe re-validated against the user's CURRENT diet context.</summary>
public sealed record PlanCandidate(
    int RecipeId,
    string Title,
    int TotalMinutes,
    double KcalPerServing,
    double ProteinPct,
    double CarbPct,
    double FatPct,
    IReadOnlyList<(string CanonicalName, IngredientCategory? Category, double Grams)> Ingredients);

public interface ICandidatePoolProvider
{
    /// <summary>All usable candidates for the user's active diet mode (hard-filtered, cached).</summary>
    Task<IReadOnlyList<PlanCandidate>> GetCandidatesAsync(string userId, CancellationToken ct = default);
}

/// <summary>
/// Builds candidate pools from the user's recipe library: every recipe is re-evaluated
/// against the current rule set + personal blacklist; only Compliant recipes survive.
/// Results are cached per user for the planning session (warmed nightly when Hangfire runs).
/// </summary>
public class CandidatePoolProvider(
    IDbContextFactory<SoloEatsDbContext> factory,
    UserComplianceEvaluator evaluator,
    IMemoryCache cache) : ICandidatePoolProvider
{
    public async Task<IReadOnlyList<PlanCandidate>> GetCandidatesAsync(string userId, CancellationToken ct = default)
    {
        var ctx = await evaluator.GetContextAsync(userId, ct);
        var cacheKey = $"candidates:{userId}:{ctx.RuleSetVersion}";
        return await cache.GetOrCreateAsync(cacheKey, async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(24);
            return await BuildAsync(ctx, ct);
        }) ?? [];
    }

    public async Task InvalidateAsync(string userId) => cache.Remove($"candidates:{userId}");

    private async Task<IReadOnlyList<PlanCandidate>> BuildAsync(UserDietContext ctx, CancellationToken ct)
    {
        await using var db = await factory.CreateDbContextAsync(ct);

        var recipes = await db.Recipes.AsNoTracking()
            .Include(r => r.Ingredients).ThenInclude(i => i.Ingredient)
            .Where(r => r.UserId == ctx.UserId)
            .ToListAsync(ct);

        var candidates = new List<PlanCandidate>();
        foreach (var recipe in recipes)
        {
            var parsed = recipe.Ingredients
                .Select(i => new ParsedIngredient(i.Ingredient?.CanonicalName ?? i.Name, i.Grams ?? 0))
                .ToList();

            var verdict = await evaluator.EvaluateAsync(ctx, parsed, ct);
            if (verdict.Type != VerdictType.Compliant) continue;

            // Macro split from ingredient nutrition.
            double kcal = 0, p = 0, c = 0, f = 0;
            foreach (var ri in recipe.Ingredients)
            {
                var ing = ri.Ingredient;
                if (ing?.KcalPer100g is null || ri.Grams is null) continue;
                var factor = ri.Grams.Value / 100.0;
                kcal += ing.KcalPer100g.Value * factor;
                p += (ing.ProteinPer100g ?? 0) * factor;
                c += (ing.CarbsPer100g ?? 0) * factor;
                f += (ing.FatPer100g ?? 0) * factor;
            }

            candidates.Add(new PlanCandidate(
                recipe.Id,
                recipe.Title,
                (recipe.PrepMinutes ?? 10) + (recipe.CookMinutes ?? 20),
                Math.Round(kcal, 0),
                Share(p * 4, kcal), Share(c * 4, kcal), Share(f * 9, kcal),
                recipe.Ingredients
                    .Where(i => i.Grams > 0)
                    .Select(i => ((i.Ingredient?.CanonicalName ?? i.Name), i.Category, i.Grams!.Value))
                    .ToList()));
        }
        return candidates;
    }

    private static double Share(double macroKcal, double totalKcal) =>
        totalKcal <= 0 ? 0 : Math.Round(100.0 * macroKcal / totalKcal, 1);
}
