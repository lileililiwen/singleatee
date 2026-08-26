namespace SoloEats.Domain;

public class DietRuleSet
{
    public int Id { get; set; }
    public DietMode Mode { get; set; }

    /// <summary>Semantic version of this rule set content, e.g. "1.0.0".</summary>
    public string Version { get; set; } = default!;
    public DateTimeOffset CreatedAtUtc { get; set; }
    public bool IsActive { get; set; } = true;

    public ICollection<DietRule> Rules { get; set; } = new List<DietRule>();
    public MacroPreference? Macro { get; set; }
}

public class DietRule
{
    public int Id { get; set; }
    public int RuleSetId { get; set; }
    public DietRuleSet RuleSet { get; set; } = default!;

    public RuleKind Kind { get; set; }

    /// <summary>Canonical ingredient this rule targets; null when the rule targets a whole category.</summary>
    public int? IngredientId { get; set; }
    public Ingredient? Ingredient { get; set; }

    /// <summary>Category targeted when no specific ingredient is set.</summary>
    public IngredientCategory? Category { get; set; }

    /// <summary>For Limit rules: maximum grams per serving before a conflict is raised.</summary>
    public double? ThresholdGrams { get; set; }

    public string Reason { get; set; } = default!;
}

public class MacroPreference
{
    public int Id { get; set; }
    public int RuleSetId { get; set; }
    public DietRuleSet RuleSet { get; set; } = default!;

    public double CarbsMinPct { get; set; }
    public double CarbsMaxPct { get; set; }
    public double FatMinPct { get; set; }
    public double FatMaxPct { get; set; }
    public double ProteinMinPct { get; set; }
    public double ProteinMaxPct { get; set; }

    /// <summary>Percentage-point tolerance around the range treated as "Near".</summary>
    public double TolerancePct { get; set; } = 5;
}
