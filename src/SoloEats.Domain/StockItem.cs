namespace SoloEats.Domain;

public enum StockLocation
{
    Unknown = 0,
    Fridge = 1,
    Freezer = 2,
    Pantry = 3
}

/// <summary>Expiry urgency computed server-side so UI and planner share one definition.</summary>
public enum ExpiryBucket
{
    /// <summary>No expiry date set.</summary>
    None = 0,
    Expired = 1,

    /// <summary>Expires within 2 days (inclusive).</summary>
    Critical = 2,

    /// <summary>Expires within 7 days (inclusive).</summary>
    Soon = 3,
    Ok = 4
}

public class StockItem
{
    public int Id { get; set; }
    public string UserId { get; set; } = default!;

    public int IngredientId { get; set; }
    public Ingredient Ingredient { get; set; } = default!;

    /// <summary>Remaining quantity in base SI units: grams for solids, millilitres for liquids.</summary>
    public double Quantity { get; set; }

    /// <summary>Expiration date; null when the user did not track it.</summary>
    public DateOnly? ExpiresOn { get; set; }

    public StockLocation Location { get; set; } = StockLocation.Unknown;

    /// <summary>EAN/UPC barcode when added via scan/lookup; null for manual entries.</summary>
    public string? Barcode { get; set; }

    /// <summary>
    /// True when the display name failed taxonomy resolution (e.g., an OFF product name
    /// with no canonical match). The item still stocks but is flagged for review.
    /// </summary>
    public bool IsUnresolvedName { get; set; }

    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

/// <summary>Cached Open Food Facts lookup (30-day TTL) keyed by barcode.</summary>
public class ProductLookupCache
{
    public long Id { get; set; }
    public string Barcode { get; set; } = default!;

    /// <summary>Serialized OffProduct payload.</summary>
    public string PayloadJson { get; set; } = default!;
    public DateTimeOffset FetchedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}
