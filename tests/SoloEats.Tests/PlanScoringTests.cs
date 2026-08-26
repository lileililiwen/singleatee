using SoloEats.Domain;
using SoloEats.DietEngine;
using SoloEats.Planner;

namespace SoloEats.Tests;

/// <summary>Unit tests for the scoring components and shopping-list netting arithmetic.</summary>
public class PlanScoringTests
{
    private static readonly PackSizeCatalog Packs = new();

    private static PlanCandidate Candidate(int id, string title, params (string Name, double Grams)[] ingredients) =>
        new(id, title, TotalMinutes: 30, KcalPerServing: 600, ProteinPct: 25, CarbPct: 40, FatPct: 35,
            ingredients.Select(i => (i.Name, (IngredientCategory?)IngredientCategory.Staple, i.Grams)).ToList());

    [Fact]
    public void Waste_score_rewards_shared_ingredients()
    {
        // One shared chicken pack across three meals vs three separate proteins.
        var shared = new List<PlanCandidate>
        {
            Candidate(1, "A", ("chicken breast", 150)),
            Candidate(2, "B", ("chicken breast", 150)),
            Candidate(3, "C", ("chicken breast", 100)),
        };
        var scattered = new List<PlanCandidate>
        {
            Candidate(1, "A", ("chicken breast", 150)),
            Candidate(2, "B", ("salmon", 150)),
            Candidate(3, "C", ("cod", 100)),
        };

        Assert.True(PlanScoring.WasteScore(shared, Packs) > PlanScoring.WasteScore(scattered, Packs));
    }

    [Fact]
    public void Waste_score_purchases_round_up_to_packs()
    {
        // 200 g of pasta needs one 500 g pack → consumed/purchased = 0.4.
        var plan = new List<PlanCandidate> { Candidate(1, "Pasta", ("pasta", 200)) };
        Assert.Equal(0.4, PlanScoring.WasteScore(plan, Packs), precision: 2);
    }

    [Fact]
    public void Macro_score_boundaries()
    {
        Assert.Equal(0.5, PlanScoring.MacroScore(900, null));            // no target → neutral
        Assert.Equal(1.0, PlanScoring.MacroScore(1800, 1800));           // on target
        Assert.Equal(1.0, PlanScoring.MacroScore(1980, 1800));           // exactly +10%
        Assert.True(PlanScoring.MacroScore(2200, 1800) < 1.0);           // +22% penalized
        Assert.True(PlanScoring.MacroScore(1200, 1800) >= 0);            // never negative
    }

    [Fact]
    public void Diversity_penalty_grows_with_repeats_and_adjacent_dinners()
    {
        var a = Candidate(1, "A");
        var b = Candidate(2, "B");
        var c = Candidate(3, "C");

        // Penalty ≈ totalSlots − distinctRecipes: 3 distinct (0.45) beats 2 distinct (0.60).
        var varied = new PlanCandidate?[] { a, b, c, a, b, b };
        var repeated = new PlanCandidate?[] { a, a, a, b, b, b };
        Assert.True(PlanScoring.DiversityPenalty(repeated) > PlanScoring.DiversityPenalty(varied));

        // Same dinner on adjacent days: slots 2 (day0 dinner) and 5 (day1 dinner).
        var adjacentSame = new PlanCandidate?[] { b, b, a, b, b, a };
        var adjacentDifferent = new PlanCandidate?[] { b, b, a, b, b, b };
        Assert.True(PlanScoring.DiversityPenalty(adjacentSame) > PlanScoring.DiversityPenalty(adjacentDifferent));
    }

    [Fact]
    public void Quick_filter_caps_total_time()
    {
        var slow = new PlanCandidate(9, "Slow roast", TotalMinutes: 120, 500, 30, 30, 40,
            new List<(string, IngredientCategory?, double)> { ("chicken breast", IngredientCategory.Meat, 200) });
        Assert.False(PlanScoring.IsQuickEnough(slow));
    }
}
