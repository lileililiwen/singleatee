using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using SoloEats.Domain;

namespace SoloEats.Infrastructure;

/// <summary>Cached entitlement claims; webhook sync calls InvalidateAsync on any change.</summary>
public class EntitlementService(IDbContextFactory<SoloEatsDbContext> factory, IMemoryCache cache) : IEntitlementService
{
    private static readonly TimeSpan CacheLifetime = TimeSpan.FromMinutes(5);

    public async ValueTask<Entitlements> GetAsync(string userId, CancellationToken ct = default) =>
        await cache.GetOrCreateAsync($"ent:{userId}", async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = CacheLifetime;
            return await LoadAsync(userId, ct);
        }) ?? Entitlements.Free;

    public Task InvalidateAsync(string userId)
    {
        cache.Remove($"ent:{userId}");
        return Task.CompletedTask;
    }

    private async ValueTask<Entitlements> LoadAsync(string userId, CancellationToken ct)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var subscription = await db.Subscriptions.AsNoTracking()
            .FirstOrDefaultAsync(s => s.UserId == userId, ct);
        return subscription is { IsPro: true } ? Entitlements.Pro : Entitlements.Free;
    }
}

/// <summary>Append-only usage events with indexed rolling-window counts.</summary>
public class UsageTracker(IDbContextFactory<SoloEatsDbContext> factory) : IUsageTracker
{
    public async Task RecordAsync(string userId, string metric, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        db.UsageEvents.Add(new UsageEvent { UserId = userId, Metric = metric });
        await db.SaveChangesAsync(ct);
    }

    public async Task<int> CountAsync(string userId, string metric, TimeSpan window, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var since = DateTimeOffset.UtcNow - window;
        return await db.UsageEvents.AsNoTracking()
            .CountAsync(e => e.UserId == userId && e.Metric == metric && e.CreatedAtUtc >= since, ct);
    }
}
