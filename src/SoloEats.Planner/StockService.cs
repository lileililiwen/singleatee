using Microsoft.EntityFrameworkCore;
using SoloEats.Domain;
using SoloEats.Infrastructure;

namespace SoloEats.Planner;

public sealed record StockConsumeResult(double Consumed, double Shortfall);

/// <summary>
/// Shared stock-decrement logic: the fridge "cooked some" action and the planner's
/// mark-cooked flow both funnel through here (the only write path from planning to inventory).
/// </summary>
public class StockService(IDbContextFactory<SoloEatsDbContext> factory)
{
    /// <summary>Consumes grams of one ingredient across all matching entries, oldest expiry first.</summary>
    public async Task<StockConsumeResult> ConsumeAsync(string userId, int ingredientId, double grams, CancellationToken ct = default) =>
        await ConsumeManyAsync(userId, new Dictionary<int, double> { [ingredientId] = grams }, ct);

    /// <summary>Consumes multiple ingredients in one transaction; FIFO by expiry; removes emptied entries.</summary>
    public async Task<StockConsumeResult> ConsumeManyAsync(
        string userId, IReadOnlyDictionary<int, double> ingredientGrams, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);

        double consumedTotal = 0, shortfallTotal = 0;
        foreach (var (ingredientId, requested) in ingredientGrams)
        {
            var items = await db.StockItems
                .Where(i => i.UserId == userId && i.IngredientId == ingredientId && i.Quantity > 0)
                .OrderBy(i => i.ExpiresOn ?? DateOnly.MaxValue)
                .ToListAsync(ct);

            var remaining = requested;
            foreach (var item in items)
            {
                var take = Math.Min(item.Quantity, remaining);
                item.Quantity -= take;
                remaining -= take;
                if (item.Quantity <= 0.0001)
                    db.StockItems.Remove(item);
                if (remaining <= 0) break;
            }

            consumedTotal += requested - Math.Max(remaining, 0);
            shortfallTotal += Math.Max(remaining, 0);
        }

        await db.SaveChangesAsync(ct);
        return new StockConsumeResult(consumedTotal, shortfallTotal);
    }
}
