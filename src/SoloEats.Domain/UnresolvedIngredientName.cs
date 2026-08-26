namespace SoloEats.Domain;

/// <summary>
/// Ingredient names that failed alias resolution, captured for admin review.
/// Mapping a name adds an alias to the taxonomy; dismissed names stop resurfacing.
/// </summary>
public class UnresolvedIngredientName
{
    public int Id { get; set; }

    /// <summary>Normalized (lowercase, trimmed) name; unique.</summary>
    public string NormalizedName { get; set; } = default!;

    /// <summary>Most recent raw spelling seen.</summary>
    public string? ExampleRaw { get; set; }

    public int HitCount { get; set; } = 1;
    public DateTimeOffset FirstSeenUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset LastSeenUtc { get; set; } = DateTimeOffset.UtcNow;

    /// <summary>Dismissed names are excluded from the queue but kept for analytics.</summary>
    public bool Dismissed { get; set; }
}
