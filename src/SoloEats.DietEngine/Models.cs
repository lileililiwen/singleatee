using SoloEats.Domain;

namespace SoloEats.DietEngine;

public record ParsedIngredient(
    string Name,
    double Grams,
    IngredientCategory? Category = null);

public sealed record OffendingIngredient(
    string Name,
    int? IngredientId,
    double Grams,
    RuleKind MatchedRuleKind,
    string Reason);

public sealed record MacroCheckResult(
    MacroRangeStatus Status,
    double CarbPct,
    double FatPct,
    double ProteinPct,
    bool HasData);

public sealed record ComplianceVerdict(
    VerdictType Type,
    IReadOnlyList<OffendingIngredient> OffendingIngredients,
    MacroCheckResult Macro,
    string RuleSetVersion)
{
    public static readonly ComplianceVerdict Empty =
        new(VerdictType.Compliant, Array.Empty<OffendingIngredient>(),
            new MacroCheckResult(MacroRangeStatus.Inside, 0, 0, 0, false), "0.0.0");
}

public sealed record IngredientResolution(
    string RequestedName,
    Ingredient? Ingredient,
    bool Resolved)
{
    public int? IngredientId => Ingredient?.Id;
    public string? CanonicalName => Ingredient?.CanonicalName;
    public IngredientCategory? Category => Ingredient?.Category;

    public static readonly IngredientResolution Failed =
        new(string.Empty, null, false);

    public bool Unresolved => !Resolved;
}
