using SoloEats.Domain;

namespace SoloEats.DietEngine;

public interface IIngredientResolver
{
    IngredientResolution Resolve(string name);
}

public interface IRuleSetProvider
{
    /// <summary>Gets the active rule set for a diet mode, or null when no seed has been applied.</summary>
    Task<DietRuleSet?> GetActiveRuleSetAsync(DietMode mode, CancellationToken ct = default);
}

public interface IDietaryRuleEngine
{
    Task<ComplianceVerdict> EvaluateAsync(
        DietMode mode,
        IReadOnlyList<ParsedIngredient> ingredients,
        CancellationToken ct = default);

    /// <summary>
    /// Evaluates diet-mode rules merged with the user's personal blacklist.
    /// Personal-blacklist hits are hard stops (allergies) regardless of quantity.
    /// </summary>
    Task<ComplianceVerdict> EvaluateAsync(
        DietMode mode,
        IReadOnlyList<ParsedIngredient> ingredients,
        IReadOnlyCollection<int>? personalBlacklistIngredientIds,
        CancellationToken ct = default);

    MacroCheckResult CheckMacros(
        MacroPreference preference,
        IReadOnlyList<ParsedIngredient> resolvedIngredients,
        Func<ParsedIngredient, Ingredient?> lookup);

    /// <summary>Evaluates against an explicit rule set (custom diet modes).</summary>
    Task<ComplianceVerdict> EvaluateRuleSetAsync(
        DietRuleSet ruleSet,
        IReadOnlyList<ParsedIngredient> ingredients,
        IReadOnlyCollection<int>? personalBlacklistIngredientIds,
        CancellationToken ct = default);
}
