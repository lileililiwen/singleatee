using SoloEats.Domain;

namespace SoloEats.DietEngine;

/// <summary>
/// Deterministic compliance evaluation against a versioned diet rule set.
/// Severity model: a blacklisted ingredient that is "primary" (&gt; <see cref="PrimaryWeightShareThreshold"/>
/// of total weight or at least <see cref="PrimaryAbsoluteGramsFloor"/>) yields NonCompliant;
/// trace-level blacklist hits yield MinorConflict.
/// </summary>
public sealed class DietaryRuleEngine : IDietaryRuleEngine
{
    public const double PrimaryWeightShareThreshold = 0.10;
    public const double PrimaryAbsoluteGramsFloor = 40;

    private readonly IRuleSetProvider _ruleSets;
    private readonly IIngredientResolver _resolver;

    public DietaryRuleEngine(IRuleSetProvider ruleSets, IIngredientResolver resolver)
    {
        _ruleSets = ruleSets;
        _resolver = resolver;
    }

    public Task<ComplianceVerdict> EvaluateAsync(
        DietMode mode,
        IReadOnlyList<ParsedIngredient> ingredients,
        CancellationToken ct = default) =>
        EvaluateAsync(mode, ingredients, personalBlacklistIngredientIds: null, ct);

    public async Task<ComplianceVerdict> EvaluateAsync(
        DietMode mode,
        IReadOnlyList<ParsedIngredient> ingredients,
        IReadOnlyCollection<int>? personalBlacklistIngredientIds,
        CancellationToken ct = default)
    {
        var ruleSet = await _ruleSets.GetActiveRuleSetAsync(mode, ct)
                      ?? throw new InvalidOperationException($"No active rule set seeded for {mode}.");
        return await EvaluateRuleSetAsync(ruleSet, ingredients, personalBlacklistIngredientIds, ct);
    }

    /// <summary>Evaluates against an explicit rule set (custom diet modes).</summary>
    public Task<ComplianceVerdict> EvaluateRuleSetAsync(
        DietRuleSet ruleSet,
        IReadOnlyList<ParsedIngredient> ingredients,
        IReadOnlyCollection<int>? personalBlacklistIngredientIds,
        CancellationToken ct = default)
    {
        var resolved = ingredients
            .Select(i => (Parsed: i, Resolution: _resolver.Resolve(i.Name)))
            .ToList();

        var offenders = EvaluateRules(ruleSet, resolved);
        offenders.AddRange(EvaluatePersonalBlacklist(resolved, personalBlacklistIngredientIds));

        var macro = CheckMacros(
            ruleSet.Macro!,
            resolved.Select(r => r.Parsed).ToList(),
            p => ResolveLookup(resolved, p));
        var type = offenders.Any(o => o.MatchedRuleKind == RuleKind.Blacklist)
            ? VerdictType.NonCompliant
            : offenders.Count > 0 ? VerdictType.MinorConflict : VerdictType.Compliant;

        return Task.FromResult(new ComplianceVerdict(type, offenders, macro, ruleSet.Version));
    }

    public MacroCheckResult CheckMacros(
        MacroPreference preference,
        IReadOnlyList<ParsedIngredient> resolvedIngredients,
        Func<ParsedIngredient, Ingredient?> lookup)
    {
        double kcal = 0, protein = 0, carbs = 0, fat = 0;
        foreach (var parsed in resolvedIngredients)
        {
            var ing = lookup(parsed);
            if (ing?.KcalPer100g is null) continue;
            var factor = parsed.Grams / 100.0;
            kcal += (ing.KcalPer100g ?? 0) * factor;
            protein += (ing.ProteinPer100g ?? 0) * factor;
            carbs += (ing.CarbsPer100g ?? 0) * factor;
            fat += (ing.FatPer100g ?? 0) * factor;
        }

        if (kcal <= 0)
            return new MacroCheckResult(MacroRangeStatus.Inside, 0, 0, 0, HasData: false);

        var carbPct = EnergyShare(carbs * 4, kcal);
        var fatPct = EnergyShare(fat * 9, kcal);
        var proteinPct = EnergyShare(protein * 4, kcal);

        var status = Worst(Status(carbPct, preference.CarbsMinPct, preference.CarbsMaxPct, preference.TolerancePct),
                           Status(fatPct, preference.FatMinPct, preference.FatMaxPct, preference.TolerancePct),
                           Status(proteinPct, preference.ProteinMinPct, preference.ProteinMaxPct, preference.TolerancePct));

        return new MacroCheckResult(status, carbPct, fatPct, proteinPct, HasData: true);
    }

    private static List<OffendingIngredient> EvaluateRules(
        DietRuleSet ruleSet,
        List<(ParsedIngredient Parsed, IngredientResolution Resolution)> resolved)
    {
        var offenders = new List<OffendingIngredient>();
        if (resolved.Count == 0) return offenders;

        var totalGrams = resolved.Sum(r => r.Parsed.Grams);

        foreach (var (parsed, resolution) in resolved)
        {
            foreach (var rule in ruleSet.Rules)
            {
                if (!Matches(rule, resolution)) continue;

                switch (rule.Kind)
                {
                    case RuleKind.Blacklist:
                        {
                            // Unknown quantity (0 g) is treated conservatively: a blacklisted main
                            // ingredient of unmeasurable size must not pass as a trace amount.
                            var primary = parsed.Grams <= 0 || IsPrimary(parsed.Grams, totalGrams);
                            offenders.Add(new OffendingIngredient(
                                parsed.Name, resolution.IngredientId, parsed.Grams,
                                primary ? RuleKind.Blacklist : RuleKind.Limit,
                                rule.Reason));
                            break;
                        }

                    case RuleKind.Limit when rule.ThresholdGrams is { } threshold && parsed.Grams > threshold:
                        offenders.Add(new OffendingIngredient(
                            parsed.Name, resolution.IngredientId, parsed.Grams,
                            IsPrimary(parsed.Grams, totalGrams) ? RuleKind.Blacklist : RuleKind.Limit,
                            $"{rule.Reason} ({parsed.Grams:0.#} g exceeds {threshold:0.#} g limit)."));
                        break;
                }
            }
        }
        return offenders;
    }

    private static IEnumerable<OffendingIngredient> EvaluatePersonalBlacklist(
        List<(ParsedIngredient Parsed, IngredientResolution Resolution)> resolved,
        IReadOnlyCollection<int>? personalBlacklistIngredientIds)
    {
        if (personalBlacklistIngredientIds is not { Count: > 0 })
            return Enumerable.Empty<OffendingIngredient>();

        return resolved
            .Where(r => r.Resolution.IngredientId is { } id && personalBlacklistIngredientIds.Contains(id))
            .Select(r => new OffendingIngredient(
                r.Parsed.Name,
                r.Resolution.IngredientId,
                r.Parsed.Grams,
                RuleKind.Blacklist,
                "On your personal blacklist (allergy or avoid list)."));
    }

    private static bool Matches(DietRule rule, IngredientResolution resolution)
    {
        if (!resolution.Resolved) return false;
        if (rule.IngredientId is { } id) return resolution.IngredientId == id;
        if (rule.Category is { } cat) return resolution.Category == cat;
        return false;
    }

    private static bool IsPrimary(double grams, double totalGrams) =>
        grams / Math.Max(totalGrams, 1e-9) > PrimaryWeightShareThreshold
        || grams >= PrimaryAbsoluteGramsFloor;

    private static double EnergyShare(double energyFromMacroKcal, double totalKcal) =>
        100.0 * energyFromMacroKcal / Math.Max(totalKcal, 1e-9);

    private static MacroRangeStatus Status(double pct, double min, double max, double tolerance) =>
        pct >= min && pct <= max ? MacroRangeStatus.Inside
        : pct >= min - tolerance && pct <= max + tolerance ? MacroRangeStatus.Near
        : MacroRangeStatus.Outside;

    private static MacroRangeStatus Worst(params MacroRangeStatus[] statuses) =>
        statuses.Contains(MacroRangeStatus.Outside) ? MacroRangeStatus.Outside
        : statuses.Contains(MacroRangeStatus.Near) ? MacroRangeStatus.Near
        : MacroRangeStatus.Inside;

    private static Ingredient? ResolveLookup(
        List<(ParsedIngredient Parsed, IngredientResolution Resolution)> resolved,
        ParsedIngredient parsed) =>
        resolved.FirstOrDefault(r => ReferenceEquals(r.Parsed, parsed)).Resolution.Ingredient;
}
