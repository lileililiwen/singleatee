using SoloEats.Domain;
using SoloEats.DietEngine;

namespace SoloEats.Tests;

/// <summary>Personal blacklist (allergies) must be a hard stop regardless of quantity.</summary>
public class PersonalBlacklistMergeTests
{
    [Fact]
    public async Task Trace_amount_of_blacklisted_allergen_yields_noncompliant()
    {
        var catalog = new Dictionary<string, Ingredient>
        {
            ["stir-fry veg"] = new() { Id = 1, CanonicalName = "stir-fry veg", Category = IngredientCategory.Vegetable },
            ["peanuts"] = new() { Id = 2, CanonicalName = "peanuts", Category = IngredientCategory.Fat },
        };
        var ruleSet = new DietRuleSet
        {
            Id = 1, Mode = DietMode.Vegan, Version = "1.0.0", IsActive = true,
            Rules = [], // no mode rules: isolation-test the personal merge
            Macro = new MacroPreference { RuleSetId = 1, CarbsMinPct = 0, CarbsMaxPct = 100, FatMinPct = 0, FatMaxPct = 100, ProteinMinPct = 0, ProteinMaxPct = 100 },
        };

        var engine = new DietaryRuleEngine(
            new StubRuleSets(ruleSet),
            new AliasResolver(new StubIndex(catalog)));

        // 3 g of peanuts in a 500 g dish: trace by any measure.
        var verdict = await engine.EvaluateAsync(
            DietMode.Vegan,
            new ParsedIngredient[] { new("stir-fry veg", 497), new("peanuts", 3) },
            personalBlacklistIngredientIds: [2]);

        Assert.Equal(VerdictType.NonCompliant, verdict.Type);
        var offender = Assert.Single(verdict.OffendingIngredients);
        Assert.Equal("peanuts", offender.Name);
        Assert.Contains("personal blacklist", offender.Reason, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Without_personal_blacklist_same_dish_is_compliant()
    {
        var catalog = new Dictionary<string, Ingredient>
        {
            ["stir-fry veg"] = new() { Id = 1, CanonicalName = "stir-fry veg", Category = IngredientCategory.Vegetable },
            ["peanuts"] = new() { Id = 2, CanonicalName = "peanuts", Category = IngredientCategory.Fat },
        };
        var ruleSet = new DietRuleSet
        {
            Id = 1, Mode = DietMode.Vegan, Version = "1.0.0", IsActive = true,
            Rules = [],
            Macro = new MacroPreference { RuleSetId = 1, CarbsMinPct = 0, CarbsMaxPct = 100, FatMinPct = 0, FatMaxPct = 100, ProteinMinPct = 0, ProteinMaxPct = 100 },
        };

        var engine = new DietaryRuleEngine(
            new StubRuleSets(ruleSet),
            new AliasResolver(new StubIndex(catalog)));

        var verdict = await engine.EvaluateAsync(
            DietMode.Vegan,
            new ParsedIngredient[] { new("stir-fry veg", 497), new("peanuts", 3) });

        Assert.Equal(VerdictType.Compliant, verdict.Type);
    }

    private sealed class StubRuleSets(DietRuleSet ruleSet) : IRuleSetProvider
    {
        public Task<DietRuleSet?> GetActiveRuleSetAsync(DietMode mode, CancellationToken ct = default) =>
            Task.FromResult<DietRuleSet?>(ruleSet);
    }

    private sealed class StubIndex(Dictionary<string, Ingredient> map) : IAliasIndex
    {
        public Ingredient? Find(string normalized) =>
            map.TryGetValue(normalized, out var i) ? i : null;
    }
}
