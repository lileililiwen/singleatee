namespace SoloEats.Domain;

/// <summary>
/// A public, SEO-indexed recipe validated for one diet mode. Full content lives here but is
/// only rendered for authenticated users — anonymous pages carry teasers exclusively.
/// One row per (mode, source URL): a recipe may appear under several modes.
/// </summary>
public class PublicRecipeIndex
{
    public int Id { get; set; }

    /// <summary>Unique per (Mode, SourceUrl).</summary>
    public string SourceUrl { get; set; } = default!;
    public DietMode Mode { get; set; }
    public string Slug { get; set; } = default!;

    public string Title { get; set; } = default!;

    /// <summary>One-line teaser safe to show anonymously.</summary>
    public string Summary { get; set; } = default!;

    public int IngredientCount { get; set; }
    public int TotalMinutes { get; set; }

    /// <summary>Gated: full step instructions (JSON array).</summary>
    public string StepsJson { get; set; } = "[]";

    /// <summary>Gated: full ingredient list with gram weights (JSON array of {name, grams}).</summary>
    public string IngredientsJson { get; set; } = "[]";

    /// <summary>Base ranking weight (freshness + completeness); query matches boost at read time.</summary>
    public double RelevanceScore { get; set; } = 1.0;

    public DateTimeOffset IndexedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

/// <summary>Discovery/indexing rejection log — never rendered, feeds ops review.</summary>
public class DiscoveryRejection
{
    public int Id { get; set; }
    public string SourceUrl { get; set; } = default!;
    public string Reason { get; set; } = default!;
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

/// <summary>Daily discovery budget accounting (cost control).</summary>
public class DiscoveryRunLog
{
    public int Id { get; set; }
    public DateOnly Day { get; set; }
    public int UrlsFetched { get; set; }
}
