using SoloEats.Domain;
using SoloEats.DietEngine;

namespace SoloEats.Planner;

/// <summary>
/// Plan assembly scoring. Hard constraints are enforced as filters upstream (candidates are
/// compliant; quick-check caps total time). Soft score balances waste prevention, macro fit,
/// and diversity — deterministic given the same inputs and seed.
/// </summary>
public sealed class PlanScoreWeights
{
    public double Waste { get; init; } = 0.5;
    public double MacroFit { get; init; } = 0.3;
    public double Diversity { get; init; } = 0.2;
}

public static class PlanScoring
{
    /// <summary>Hard filter: solo-practical recipes only.</summary>
    public const int MaxTotalMinutes = 60;

    /// <summary>Hard constraint: no recipe more than twice per plan — when the pool can still fill it.</summary>
    public const int MaxRepeatsPerRecipe = 2;

    /// <summary>
    /// Effective repeat cap: the diversity ideal (≤2) holds whenever the pool can fill the
    /// plan under it; tiny libraries degrade gracefully instead of failing generation.
    /// </summary>
    public static int EffectiveRepeatCap(int poolSize, int totalSlots) =>
        poolSize * MaxRepeatsPerRecipe >= totalSlots
            ? MaxRepeatsPerRecipe
            : Math.Max(MaxRepeatsPerRecipe, (int)Math.Ceiling((double)totalSlots / Math.Max(poolSize, 1)));

    public static bool IsQuickEnough(PlanCandidate candidate) => candidate.TotalMinutes <= MaxTotalMinutes;

    /// <summary>
    /// Waste component: share of purchased food actually consumed, using pack-size rounding.
    /// Shared ingredients across days reduce opened packs → higher score.
    /// </summary>
    public static double WasteScore(
        IEnumerable<PlanCandidate> meals,
        PackSizeCatalog packs)
    {
        var needed = new Dictionary<string, (double Grams, IngredientCategory? Category)>(StringComparer.OrdinalIgnoreCase);
        foreach (var meal in meals)
            foreach (var (name, category, grams) in meal.Ingredients)
                needed[name] = (needed.TryGetValue(name, out var e) ? e.Grams + grams : grams, category);

        if (needed.Count == 0) return 0;

        double purchased = 0, consumed = 0;
        foreach (var (name, (grams, category)) in needed)
        {
            var pack = packs.PackFor(name, category);
            var buyPacks = Math.Ceiling(grams / pack);
            purchased += buyPacks * pack;
            consumed += grams;
        }
        return purchased <= 0 ? 0 : consumed / purchased;
    }

    /// <summary>Macro component: daily kcal within ±10% of target scores 1; no target scores neutral 0.5.</summary>
    public static double MacroScore(double dayKcal, int? targetKcal)
    {
        if (targetKcal is not { } target || target <= 0) return 0.5;
        var deviation = Math.Abs(dayKcal - target) / target;
        return deviation <= 0.10 ? 1.0 : Math.Max(0, 1.0 - deviation * 2);
    }

    /// <summary>Diversity penalty: repeated recipes and same-dinner-on-adjacent-days lower the score.</summary>
    public static double DiversityPenalty(IReadOnlyList<PlanCandidate?> slotAssignments)
    {
        double penalty = 0;
        var counts = new Dictionary<int, int>();
        for (var i = 0; i < slotAssignments.Count; i++)
        {
            var candidate = slotAssignments[i];
            if (candidate is null) continue;
            counts[candidate.RecipeId] = counts.GetValueOrDefault(candidate.RecipeId) + 1;
        }
        foreach (var count in counts.Values)
            if (count > 1) penalty += (count - 1) * 0.15;

        // Adjacent-day dinner repetition (slots: day*3 + [breakfast=0, lunch=1, dinner=2]).
        for (var day = 1; day < slotAssignments.Count / 3; day++)
        {
            var todayDinner = slotAssignments[day * 3 + 2];
            var yesterdayDinner = slotAssignments[(day - 1) * 3 + 2];
            if (todayDinner is not null && yesterdayDinner is not null &&
                todayDinner.RecipeId == yesterdayDinner.RecipeId)
                penalty += 0.5;
        }
        return penalty;
    }
}
