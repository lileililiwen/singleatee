namespace SoloEats.Infrastructure.Seeding;

public sealed class IngredientSeed
{
    public string Name { get; set; } = default!;
    public string Category { get; set; } = default!;
    public double? Kcal { get; set; }
    public double? Protein { get; set; }
    public double? Carbs { get; set; }
    public double? Fat { get; set; }
    public string? Fodmap { get; set; }
    public double? FodmapSafeGrams { get; set; }
    public bool Countable { get; set; }
    /// <summary>"Linear" or "NonLinear"; null derives from the category default.</summary>
    public string? ScalingClass { get; set; }
    public string[] Aliases { get; set; } = Array.Empty<string>();
}

public sealed class RuleSeed
{
    /// <summary>"blacklist" | "whitelist" | "limit"</summary>
    public string Kind { get; set; } = default!;
    /// <summary>Canonical ingredient name; omit to target a category.</summary>
    public string? Ingredient { get; set; }
    /// <summary>Category name (meat, staple, ...); used when Ingredient is omitted.</summary>
    public string? Category { get; set; }
    public double? ThresholdGrams { get; set; }
    public string Reason { get; set; } = default!;
}

public sealed class MacroSeed
{
    public double CarbsMinPct { get; set; }
    public double CarbsMaxPct { get; set; }
    public double FatMinPct { get; set; }
    public double FatMaxPct { get; set; }
    public double ProteinMinPct { get; set; }
    public double ProteinMaxPct { get; set; }
    public double TolerancePct { get; set; } = 5;
}

public sealed class DietRuleSetSeed
{
    public string Mode { get; set; } = default!;
    public string Version { get; set; } = default!;
    public RuleSeed[] Rules { get; set; } = Array.Empty<RuleSeed>();
    public MacroSeed? Macro { get; set; }
}
