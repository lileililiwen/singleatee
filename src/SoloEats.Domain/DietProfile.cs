namespace SoloEats.Domain;

public enum DietPreference
{
    None = 0,
    HighProtein = 1,
    FatLoss = 2,
    Maintenance = 3
}

/// <summary>One-time global setup; every diet-dependent feature adapts to this profile.</summary>
public class DietProfile
{
    public int Id { get; set; }

    /// <summary>AspNetUsers.Id of the owner.</summary>
    public string UserId { get; set; } = default!;
    public DietMode Mode { get; set; } = DietMode.Standard;
    public DietPreference Preference { get; set; } = DietPreference.None;

    /// <summary>Daily energy target in kcal; null when the user has not set one.</summary>
    public int? DailyCalorieTarget { get; set; }

    /// <summary>Pattern switches within the current rolling window (free-tier limit accounting).</summary>
    public int PatternSwitchCount { get; set; }
    public DateTimeOffset? SwitchWindowStartUtc { get; set; }

    /// <summary>When set, the active pattern is this user-owned custom mode instead of <see cref="Mode"/>.</summary>
    public int? CustomModeId { get; set; }

    public ICollection<ProfileBlacklistItem> BlacklistItems { get; set; } = new List<ProfileBlacklistItem>();
}

public class ProfileBlacklistItem
{
    public int Id { get; set; }
    public string UserId { get; set; } = default!;

    /// <summary>Canonical ingredient the user avoids (allergy or dislike).</summary>
    public int IngredientId { get; set; }
    public Ingredient Ingredient { get; set; } = default!;

    public DateTimeOffset CreatedAtUtc { get; set; }
}
