namespace SoloEats.Domain;

public class Ingredient
{
    public int Id { get; set; }
    public string CanonicalName { get; set; } = default!;
    public IngredientCategory Category { get; set; }

    /// <summary>Approximate nutrition per 100 g. Null when not meaningfully measurable (e.g., spices used in trace amounts).</summary>
    public double? KcalPer100g { get; set; }
    public double? ProteinPer100g { get; set; }
    public double? CarbsPer100g { get; set; }
    public double? FatPer100g { get; set; }

    /// <summary>Low-FODMAP rating at a standard low-FODMAP serving.</summary>
    public FodmapRating Fodmap { get; set; } = FodmapRating.Unknown;

    /// <summary>Grams at which the ingredient is considered low-FODMAP safe; null when unrestricted.</summary>
    public double? FodmapSafeGrams { get; set; }

    public bool IsCountable { get; set; }

    /// <summary>How quantities scale with serving count.</summary>
    public ScalingClass ScalingClass { get; set; } = ScalingClass.Linear;

    public ICollection<IngredientAlias> Aliases { get; set; } = new List<IngredientAlias>();
}

public class IngredientAlias
{
    public int Id { get; set; }
    public int IngredientId { get; set; }
    public Ingredient Ingredient { get; set; } = default!;

    /// <summary>Normalized (lowercase, trimmed) alias text.</summary>
    public string Normalized { get; set; } = default!;
}
