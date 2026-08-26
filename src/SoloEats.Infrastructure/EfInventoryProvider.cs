using Microsoft.EntityFrameworkCore;
using SoloEats.Domain;
using SoloEats.DietEngine;

namespace SoloEats.Infrastructure;

public static class ExpiryBuckets
{
    public const int CriticalDays = 2;
    public const int SoonDays = 7;

    /// <summary>Single definition of expiry urgency shared by UI and planner.</summary>
    public static ExpiryBucket Classify(DateOnly? expiresOn, DateOnly today) => expiresOn switch
    {
        null => ExpiryBucket.None,
        var d when d < today => ExpiryBucket.Expired,
        var d when d <= today.AddDays(CriticalDays) => ExpiryBucket.Critical,
        var d when d <= today.AddDays(SoonDays) => ExpiryBucket.Soon,
        _ => ExpiryBucket.Ok
    };
}

/// <summary>EF-backed stock reader for the weekly planner (stock-first constraint).</summary>
public class EfInventoryProvider(
    IDbContextFactory<SoloEatsDbContext> factory,
    IDietaryRuleEngine engine) : IInventoryProvider
{
    public async Task<IReadOnlyList<InventoryItem>> GetStockAsync(string userId, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);

        var profile = await db.DietProfiles.AsNoTracking()
            .FirstOrDefaultAsync(p => p.UserId == userId, ct);
        if (profile is null) return [];

        var blacklistIds = await db.ProfileBlacklistItems
            .Where(i => i.UserId == userId)
            .Select(i => i.IngredientId)
            .ToListAsync(ct);

        var items = await db.StockItems.AsNoTracking()
            .Include(i => i.Ingredient)
            .Where(i => i.UserId == userId && i.Quantity > 0)
            // Strict expiry-first (waste prevention), then largest quantity.
            .OrderBy(i => i.ExpiresOn ?? DateOnly.MaxValue)
            .ThenByDescending(i => i.Quantity)
            .ToListAsync(ct);

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var result = new List<InventoryItem>(items.Count);
        foreach (var item in items)
        {
            // Canonical names always resolve through the engine's alias index.
            var verdict = await engine.EvaluateAsync(
                profile.Mode,
                [new ParsedIngredient(item.Ingredient.CanonicalName, 100)],
                blacklistIds,
                ct);

            var bucket = ExpiryBuckets.Classify(item.ExpiresOn, today);
            result.Add(new InventoryItem(
                item.IngredientId,
                item.Ingredient.CanonicalName,
                item.Quantity,
                ExpiresSoon: bucket is ExpiryBucket.Expired or ExpiryBucket.Critical or ExpiryBucket.Soon,
                IsConflicting: verdict.Type != VerdictType.Compliant || blacklistIds.Contains(item.IngredientId)));
        }

        // SQL ordering already gives expiry-first, quantity-second; projection preserves it.
        return result;
    }
}
