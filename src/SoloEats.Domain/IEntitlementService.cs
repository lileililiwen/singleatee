namespace SoloEats.Domain;

public sealed record Entitlements(
    bool IsPro,
    int MaxPlanDays,
    int DailyImportLimit,
    bool CanUseAiSubstitutions,
    bool CanExportShoppingList,
    bool CanArchivePlans,
    bool CanUseAdvancedNutrition)
{
    public static readonly Entitlements Free = new(
        IsPro: false, MaxPlanDays: 3, DailyImportLimit: 3,
        CanUseAiSubstitutions: false, CanExportShoppingList: false,
        CanArchivePlans: false, CanUseAdvancedNutrition: false);

    public static readonly Entitlements Pro = new(
        IsPro: true, MaxPlanDays: 7, DailyImportLimit: int.MaxValue,
        CanUseAiSubstitutions: true, CanExportShoppingList: true,
        CanArchivePlans: true, CanUseAdvancedNutrition: true);
}

/// <summary>
/// Cached entitlement claims resolved from the subscription row — no Stripe API on hot paths.
/// Invalidated by webhook-driven sync.
/// </summary>
public interface IEntitlementService
{
    ValueTask<Entitlements> GetAsync(string userId, CancellationToken ct = default);
    Task InvalidateAsync(string userId);
}

/// <summary>Records and counts usage for rolling-window limits.</summary>
public interface IUsageTracker
{
    /// <summary>Appends a usage event.</summary>
    Task RecordAsync(string userId, string metric, CancellationToken ct = default);

    /// <summary>Count of events within the rolling window ending now.</summary>
    Task<int> CountAsync(string userId, string metric, TimeSpan window, CancellationToken ct = default);
}
