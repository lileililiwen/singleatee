namespace SoloEats.Domain;

/// <summary>Stock item projected for the weekly planner (stock-first constraint input).</summary>
public sealed record InventoryItem(
    int IngredientId,
    string CanonicalName,
    double QuantityGrams,
    bool ExpiresSoon,

    /// <summary>True when the item conflicts with the user's diet mode or personal blacklist.</summary>
    bool IsConflicting);

/// <summary>
/// Read contract consumed by weekly meal planning: prioritize consuming existing stock,
/// minimize newly required ingredients, never plan conflicting items.
/// </summary>
public interface IInventoryProvider
{
    /// <summary>
    /// Returns the user's stock ordered by planning priority:
    /// expiring first, then largest quantity. Conflicting items are included but flagged.
    /// </summary>
    Task<IReadOnlyList<InventoryItem>> GetStockAsync(string userId, CancellationToken ct = default);
}
