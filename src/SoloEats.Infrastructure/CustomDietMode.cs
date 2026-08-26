using SoloEats.Domain;

namespace SoloEats.Infrastructure;

public class CustomDietMode
{
    public int Id { get; set; }
    public string UserId { get; set; } = default!;

    /// <summary>Display name, unique per user, ≤40 chars.</summary>
    public string Name { get; set; } = default!;

    /// <summary>Bumped on every rule edit; stored verdicts cite the version used.</summary>
    public string Version { get; set; } = "1.0.0";
    public bool IsActive { get; set; } = true;

    public List<CustomDietRule> Rules { get; set; } = new();
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

public class CustomDietRule
{
    public int Id { get; set; }
    public int ModeId { get; set; }
    public CustomDietMode Mode { get; set; } = default!;

    public RuleKind Kind { get; set; }

    /// <summary>Canonical ingredient target; null when targeting a whole category.</summary>
    public int? IngredientId { get; set; }
    public Ingredient? Ingredient { get; set; }
    public IngredientCategory? Category { get; set; }
    public double? ThresholdGrams { get; set; }
    public string Reason { get; set; } = default!;
}

/// <summary>Immutable snapshot of a superseded version (provenance for stored verdicts).</summary>
public class CustomDietModeVersion
{
    public long Id { get; set; }
    public int ModeId { get; set; }
    public string Version { get; set; } = default!;
    public string RulesJson { get; set; } = default!;
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}
