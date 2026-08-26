namespace SoloEats.Domain;

public enum MealType
{
    Breakfast = 0,
    Lunch = 1,
    Dinner = 2,
    SnackMorning = 3,
    SnackAfternoon = 4,
    Side = 5
}

/// <summary>A generated meal plan. Regeneration creates a new revision; the latest is active.</summary>
public class MealPlan
{
    public int Id { get; set; }
    public string UserId { get; set; } = default!;

    /// <summary>Plan horizon start (day 0).</summary>
    public DateOnly StartDate { get; set; }

    /// <summary>Horizon length in days: 3 (Free) or 7 (Pro).</summary>
    public int Days { get; set; }

    public int Revision { get; set; } = 1;
    public bool IsActive { get; set; } = true;

    public DietMode Mode { get; set; }
    public string RuleSetVersion { get; set; } = default!;

    public ICollection<PlannedMeal> Meals { get; set; } = new List<PlannedMeal>();

    /// <summary>JSON-serialized shopping list snapshot, regenerated on any meal change.</summary>
    public string? ShoppingListJson { get; set; }

    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

public class PlannedMeal
{
    public int Id { get; set; }
    public int MealPlanId { get; set; }
    public MealPlan MealPlan { get; set; } = default!;

    /// <summary>Zero-based day within the plan horizon.</summary>
    public int DayIndex { get; set; }
    public MealType Type { get; set; }

    public int RecipeId { get; set; }
}

// ---- Shopping list value models (serialized to JSON on MealPlan) ----

public sealed record ShoppingListItem(
    string CanonicalName,
    double GramsNeeded,
    double GramsToBuy,
    string Aisle);

public sealed record ShoppingListSection(string Aisle, IReadOnlyList<ShoppingListItem> Items);
