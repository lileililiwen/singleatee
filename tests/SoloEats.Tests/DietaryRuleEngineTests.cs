using SoloEats.Domain;
using SoloEats.DietEngine;

namespace SoloEats.Tests;

public class DietaryRuleEngineTests
{
    private static readonly Dictionary<string, Ingredient> Catalog = new()
    {
        ["wheat flour"] = New(1, "wheat flour", IngredientCategory.Staple, kcal: 364, carbs: 76),
        ["chicken breast"] = New(2, "chicken breast", IngredientCategory.Meat, kcal: 165, protein: 31, fat: 3.6),
        ["fish sauce"] = New(3, "fish sauce", IngredientCategory.Seasoning, kcal: 35, protein: 5),
        ["olive oil"] = New(4, "olive oil", IngredientCategory.Fat, kcal: 884, fat: 100),
        ["salt"] = New(5, "salt", IngredientCategory.Spice),
        ["spinach"] = New(6, "spinach", IngredientCategory.Vegetable, kcal: 23, protein: 2.9, carbs: 3.6),
        ["salmon"] = New(7, "salmon", IngredientCategory.Meat, kcal: 208, protein: 20, fat: 13),
        ["potato"] = New(8, "potato", IngredientCategory.Staple, kcal: 77, carbs: 17),
    };

    private static Ingredient New(int id, string name, IngredientCategory category,
        double? kcal = null, double? protein = null, double? carbs = null, double? fat = null) =>
        new() { Id = id, CanonicalName = name, Category = category, KcalPer100g = kcal, ProteinPer100g = protein, CarbsPer100g = carbs, FatPer100g = fat };

    private static IDietaryRuleEngine Engine(DietRuleSet ruleSet) =>
        new DietaryRuleEngine(
            new StubRuleSets(ruleSet),
            new AliasResolver(new StubIndex(Catalog)));

    private static DietRuleSet RuleSet(params DietRule[] rules)
    {
        var rs = new DietRuleSet { Id = 1, Mode = DietMode.Keto, Version = "1.0.0", IsActive = true };
        foreach (var r in rules)
        {
            r.RuleSetId = rs.Id;
            rs.Rules.Add(r);
        }
        rs.Macro = new MacroPreference
        {
            RuleSetId = rs.Id,
            CarbsMinPct = 0, CarbsMaxPct = 10,
            FatMinPct = 60, FatMaxPct = 85,
            ProteinMinPct = 15, ProteinMaxPct = 35,
            TolerancePct = 5,
        };
        return rs;
    }

    private static DietRule Blacklist(string canonicalName, string reason = "blacklisted") =>
        new() { Kind = RuleKind.Blacklist, IngredientId = Catalog[canonicalName].Id, Reason = reason };

    [Fact]
    public async Task Primary_blacklisted_ingredient_yields_noncompliant()
    {
        // Wheat flour is the top-weight ingredient.
        var engine = Engine(RuleSet(Blacklist("wheat flour")));
        var ingredients = new ParsedIngredient[]
        {
            new("wheat flour", 300),
            new("chicken breast", 150),
            new("salt", 2),
        };

        var verdict = await engine.EvaluateAsync(DietMode.Keto, ingredients);

        Assert.Equal(VerdictType.NonCompliant, verdict.Type);
        Assert.Contains(verdict.OffendingIngredients, o => o.Name == "wheat flour");
    }

    [Fact]
    public async Task Trace_blacklisted_ingredient_yields_minor_conflict()
    {
        var engine = Engine(RuleSet(Blacklist("fish sauce")));
        var ingredients = new ParsedIngredient[]
        {
            new("chicken breast", 400),
            new("rice", 200), // unresolved in this stub catalog
            new("fish sauce", 5), // trace amount
        };

        var verdict = await engine.EvaluateAsync(DietMode.Keto, ingredients);

        Assert.Equal(VerdictType.MinorConflict, verdict.Type);
        var offender = Assert.Single(verdict.OffendingIngredients);
        Assert.Equal("fish sauce", offender.Name);
        Assert.Equal(5, offender.Grams);
    }

    [Fact]
    public async Task Compliant_recipe_has_no_offenders_and_stamps_rule_version()
    {
        var engine = Engine(RuleSet(Blacklist("wheat flour")));
        var ingredients = new ParsedIngredient[]
        {
            new("salmon", 180),
            new("olive oil", 15),
            new("spinach", 100),
        };

        var verdict = await engine.EvaluateAsync(DietMode.Keto, ingredients);

        Assert.Equal(VerdictType.Compliant, verdict.Type);
        Assert.Empty(verdict.OffendingIngredients);
        Assert.Equal("1.0.0", verdict.RuleSetVersion);
    }

    [Fact]
    public void Macro_check_inside_near_outside_boundaries()
    {
        var pref = new MacroPreference
        {
            CarbsMinPct = 0, CarbsMaxPct = 10,
            FatMinPct = 60, FatMaxPct = 85,
            ProteinMinPct = 15, ProteinMaxPct = 35,
            TolerancePct = 5,
        };

        MacroCheckResult Run(double carbGrams, double fatGrams, double proteinGrams)
        {
            var list = new List<ParsedIngredient>();
            var lookupMap = new Dictionary<ParsedIngredient, Ingredient>();
            // Each fake ingredient weighs exactly 100 g, so its per-100g values equal plate totals.
            Add(list, lookupMap, "carb-source", carbs: carbGrams);
            Add(list, lookupMap, "fat-source", fat: fatGrams);
            Add(list, lookupMap, "protein-source", protein: proteinGrams);

            var engine = Engine(RuleSet());
            return engine.CheckMacros(pref, list, p => lookupMap[p]);
        }

        // Keto-perfect plate: ~4% C / 80% F / 16% P -> Inside
        Assert.Equal(MacroRangeStatus.Inside, Run(10, 80, 35).Status);
        // ~11% carbs is above max 10 but within +5 tolerance -> Near
        Assert.Equal(MacroRangeStatus.Near, Run(26, 80, 35).Status);
        // ~16% carbs exceeds tolerance -> Outside
        Assert.Equal(MacroRangeStatus.Outside, Run(40, 80, 35).Status);
    }

    [Fact]
    public void Macro_check_without_nutrition_data_reports_no_data()
    {
        var engine = Engine(RuleSet());
        var result = engine.CheckMacros(
            new MacroPreference { CarbsMaxPct = 10, FatMinPct = 60, ProteinMinPct = 15 },
            new[] { new ParsedIngredient("salt", 2) },
            _ => null);

        Assert.False(result.HasData);
        Assert.Equal(MacroRangeStatus.Inside, result.Status);
    }

    [Fact]
    public async Task Missing_rule_set_throws_clear_error()
    {
        var engine = new DietaryRuleEngine(new StubRuleSets(null!), new AliasResolver(new StubIndex(Catalog)));

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            engine.EvaluateAsync(DietMode.Keto, new[] { new ParsedIngredient("salt", 1) }));
    }

    private static void Add(
        List<ParsedIngredient> list,
        Dictionary<ParsedIngredient, Ingredient> lookup,
        string name,
        double? protein = null, double? carbs = null, double? fat = null)
    {
        var parsed = new ParsedIngredient(name, Grams: 100);
        list.Add(parsed);
        // kcal consistent with Atwater factors so the engine's energy-share math works.
        var kcal = 4 * (carbs ?? 0) + 9 * (fat ?? 0) + 4 * (protein ?? 0);
        lookup[parsed] = New(lookup.Count + 100, name, IngredientCategory.Additive, kcal, protein, carbs, fat);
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
