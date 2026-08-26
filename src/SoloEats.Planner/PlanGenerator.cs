using Microsoft.EntityFrameworkCore;
using SoloEats.Domain;
using SoloEats.DietEngine;
using SoloEats.Infrastructure;

namespace SoloEats.Planner;

public sealed record GeneratedPlan(
    DateOnly StartDate,
    int Days,
    DietMode Mode,
    string RuleSetVersion,
    IReadOnlyList<(int DayIndex, MealType Type, PlanCandidate Candidate)> Slots);

/// <summary>
/// Two-phase plan generation:
/// 1. candidate pool (library re-validated + optional LLM synthesis),
/// 2. greedy slot assignment with local-search improvement.
/// Hard constraints (diet compliance, blacklist, quick recipes, repeat caps) are filters;
/// waste-reuse, macro fit and diversity are the soft score.
/// </summary>
public class PlanGenerator(
    IDbContextFactory<SoloEatsDbContext> factory,
    ICandidatePoolProvider candidates,
    ISubscriptionLimits limits,
    PackSizeCatalog packs,
    ShoppingListBuilder shoppingList,
    LlmRecipeSynthesizer? synthesizer = null,
    UserComplianceEvaluator? evaluator = null)
{
    private readonly Random _random = new(20260826); // deterministic tie-breaking

    public async Task<MealPlan> GenerateAsync(
        string userId, DateOnly startDate, int? requestedDays = null, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);

        var profile = await db.DietProfiles.AsNoTracking().FirstOrDefaultAsync(p => p.UserId == userId, ct)
                      ?? throw new InvalidOperationException("Complete your diet profile before generating a plan.");

        // Tier horizon enforced BEFORE generation (cheaper than trimming afterwards).
        var maxDays = await limits.GetMaxPlanDaysAsync(userId, ct);
        var days = Math.Clamp(requestedDays ?? maxDays, 1, maxDays);

        // Phase 1: candidates (optionally enriched with LLM-synthesized recipes).
        var pool = await candidates.GetCandidatesAsync(userId, ct);
        if (pool.Count == 0 && synthesizer is { Enabled: true })
        {
            await synthesizer.SynthesizeIntoLibraryAsync(userId, profile.Mode, count: 6, ct);
            pool = await candidates.GetCandidatesAsync(userId, ct);
        }
        pool = pool.Where(PlanScoring.IsQuickEnough).ToList();
        var repeatCap = PlanScoring.EffectiveRepeatCap(pool.Count, days * 3);

        if (pool.Count == 0)
            throw new InvalidOperationException(
                "No compliant recipes available. Import a few recipes that fit your diet first.");

        // Phase 2: greedy assignment + local search.
        var slots = Assign(pool, days, profile.DailyCalorieTarget, repeatCap);

        var plan = new MealPlan
        {
            UserId = userId,
            StartDate = startDate,
            Days = days,
            Mode = profile.Mode,
            RuleSetVersion = (await db.DietRuleSets.FirstAsync(r => r.Mode == profile.Mode && r.IsActive, ct)).Version,
        };
        foreach (var (day, type, candidate) in slots)
            plan.Meals.Add(new PlannedMeal { DayIndex = day, Type = type, RecipeId = candidate.RecipeId });

        // Deactivate previous revisions; persist this one.
        var previous = await db.MealPlans.Where(p => p.UserId == userId && p.IsActive).ToListAsync(ct);
        foreach (var old in previous) old.IsActive = false;
        plan.Revision = previous.Count == 0 ? 1 : previous.Max(p => p.Revision) + 1;

        db.MealPlans.Add(plan);
        await db.SaveChangesAsync(ct);

        // Snapshot the consolidated shopping list.
        var sections = await shoppingList.BuildAsync(userId, slots.Select(s => s.Candidate.RecipeId).ToList(), ct);
        plan.ShoppingListJson = System.Text.Json.JsonSerializer.Serialize(sections);
        await db.SaveChangesAsync(ct);

        return plan;
    }

    internal List<(int DayIndex, MealType Type, PlanCandidate Candidate)> Assign(
        IReadOnlyList<PlanCandidate> pool, int days, int? targetKcal, int repeatCap)
    {
        var mealTypes = new[] { MealType.Breakfast, MealType.Lunch, MealType.Dinner };
        var assignments = new PlanCandidate?[days * 3];

        // Greedy pass: fill each slot with the best-scoring feasible candidate.
        for (var day = 0; day < days; day++)
        {
            foreach (var type in mealTypes)
            {
                var slot = day * 3 + (int)type;
                assignments[slot] = PickBest(assignments, day, type, pool, days, targetKcal, repeatCap);
            }
        }

        // Local search: attempt single-slot swaps that improve the total score.
        for (var iteration = 0; iteration < 40; iteration++)
        {
            var improved = false;
            for (var slot = 0; slot < assignments.Length; slot++)
            {
                var current = assignments[slot];
                if (current is null) continue;
                var day = slot / 3;
                var type = (MealType)(slot % 3);

                var best = current;
                var bestScore = Score(assignments, days, targetKcal);
                foreach (var candidate in pool)
                {
                    if (candidate.RecipeId == current.RecipeId) continue;
                    assignments[slot] = candidate;
                    if (Feasible(assignments, slot, repeatCap))
                    {
                        var score = Score(assignments, days, targetKcal);
                        if (score > bestScore + 1e-9) { bestScore = score; best = candidate; improved = true; }
                    }
                }
                assignments[slot] = best;
            }
            if (!improved) break;
        }

        var result = new List<(int, MealType, PlanCandidate)>(assignments.Length);
        for (var day = 0; day < days; day++)
            foreach (var type in mealTypes)
                result.Add((day, type, assignments[day * 3 + (int)type]!));
        return result;
    }

    private PlanCandidate? PickBest(
        PlanCandidate?[] assignments, int day, MealType type, IReadOnlyList<PlanCandidate> pool,
        int days, int? targetKcal, int repeatCap)
    {
        PlanCandidate? best = null;
        double bestScore = double.NegativeInfinity;
        var slot = day * 3 + (int)type;

        var ordered = pool.OrderBy(_ => _random.Next()).ToList(); // deterministic shuffle for variety
        foreach (var candidate in ordered)
        {
            assignments[slot] = candidate;
            if (!Feasible(assignments, slot, repeatCap)) continue;
            var score = Score(assignments, days, targetKcal);
            if (score > bestScore) { bestScore = score; best = candidate; }
        }
        assignments[slot] = best;
        return best;
    }

    /// <summary>Hard constraint: per-recipe repeat cap.</summary>
    private static bool Feasible(PlanCandidate?[] assignments, int changedSlot, int repeatCap)
    {
        var candidate = assignments[changedSlot];
        if (candidate is null) return true;
        return assignments.Count(a => a?.RecipeId == candidate.RecipeId) <= repeatCap;
    }

    private double Score(PlanCandidate?[] assignments, int days, int? targetKcal)
    {
        var filled = assignments.Where(a => a is not null).Cast<PlanCandidate>().ToList();
        if (filled.Count == 0) return 0;

        var waste = PlanScoring.WasteScore(filled, packs);

        // Macro fit averaged over days when any candidate carries nutrition data.
        double macroSum = 0;
        var macroDays = 0;
        for (var day = 0; day < days; day++)
        {
            var kcal = assignments.Skip(day * 3).Take(3).Where(a => a is not null).Sum(a => a!.KcalPerServing);
            if (kcal > 0) { macroSum += PlanScoring.MacroScore(kcal, targetKcal); macroDays++; }
        }
        var macro = macroDays > 0 ? macroSum / macroDays : 0.5;

        var diversity = 1.0 - Math.Min(PlanScoring.DiversityPenalty(assignments), 1.0);

        return weights.Waste * waste + weights.MacroFit * macro + weights.Diversity * diversity;
    }

    private readonly PlanScoreWeights weights = new();
}
