namespace SoloEats.Domain;

public enum ImportStatus
{
    Queued = 0,
    Fetching = 1,
    Parsing = 2,
    Validating = 3,
    Done = 4,
    Rejected = 5,
    Failed = 6
}

public class Recipe
{
    public int Id { get; set; }

    /// <summary>AspNetUsers.Id of the library owner.</summary>
    public string UserId { get; set; } = default!;
    public string SourceUrl { get; set; } = default!;
    public string Title { get; set; } = default!;

    public int? PrepMinutes { get; set; }
    public int? CookMinutes { get; set; }
    public int OriginalServings { get; set; } = 1;

    /// <summary>Step instructions in order.</summary>
    public List<string> Steps { get; set; } = [];

    public ICollection<RecipeIngredient> Ingredients { get; set; } = new List<RecipeIngredient>();

    /// <summary>Compliance verdict from the dietary rule engine; null while pending validation.</summary>
    public VerdictType? Verdict { get; set; }
    public string? RuleSetVersion { get; set; }

    /// <summary>Offending ingredient summaries persisted with the recipe (conflict highlighting).</summary>
    public List<string> ConflictSummary { get; set; } = [];

    public DateTimeOffset CreatedAtUtc { get; set; }
}

public class RecipeIngredient
{
    public int Id { get; set; }
    public int RecipeId { get; set; }
    public Recipe Recipe { get; set; } = default!;

    /// <summary>Name as extracted from the source.</summary>
    public string Name { get; set; } = default!;
    public string? RawQuantity { get; set; }

    /// <summary>Normalized gram weight; null when the source unit could not be converted.</summary>
    public double? Grams { get; set; }

    public int? IngredientId { get; set; }
    public Ingredient? Ingredient { get; set; }
    public IngredientCategory? Category { get; set; }
}

public class ImportJob
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string UserId { get; set; } = default!;
    public string SourceUrl { get; set; } = default!;
    public ImportStatus Status { get; set; } = ImportStatus.Queued;
    public string? Error { get; set; }

    /// <summary>Library entry produced by this job, when accepted.</summary>
    public int? RecipeId { get; set; }

    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? CompletedAtUtc { get; set; }
}

/// <summary>Tombstone for a rejected import: short-circuits re-imports of the same URL for 30 days.</summary>
public class ImportRejection
{
    public int Id { get; set; }
    public string UserId { get; set; } = default!;
    public string SourceUrl { get; set; } = default!;
    public string Reason { get; set; } = default!;
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;

    public bool IsExpired => DateTimeOffset.UtcNow - CreatedAtUtc > TimeSpan.FromDays(30);
}

public sealed record SnapshotItem(
    string Name,
    double? OriginalGrams,
    double? ScaledGrams,
    bool ToTaste,
    string? Guidance);

/// <summary>
/// Permanently stored scaled version of a recipe (the auto snapshot is always 1 serving).
/// Items serialize to JSON — they are value records, not relational rows.
/// </summary>
public class RecipeServingSnapshot
{
    public int Id { get; set; }
    public int RecipeId { get; set; }
    public Recipe Recipe { get; set; } = default!;

    public int Servings { get; set; } = 1;

    /// <summary>JSON-serialized list of <see cref="SnapshotItem"/>.</summary>
    public string ItemsJson { get; set; } = "[]";

    public IReadOnlyList<SnapshotItem> GetItems() =>
        System.Text.Json.JsonSerializer.Deserialize<List<SnapshotItem>>(ItemsJson) ?? [];

    public void SetItems(IEnumerable<SnapshotItem> items) =>
        ItemsJson = System.Text.Json.JsonSerializer.Serialize(items);
}
