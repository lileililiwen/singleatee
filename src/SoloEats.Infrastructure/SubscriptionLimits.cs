using Microsoft.EntityFrameworkCore;
using SoloEats.Domain;

namespace SoloEats.Infrastructure;

/// <summary>
/// Real limit enforcement backed by entitlements + usage tracking.
/// Free: 3 URL imports per rolling 24 h, one pattern switch per 30-day window, 3-day plans.
/// Pro: unlimited imports, unrestricted switching, 7-day plans.
/// </summary>
public class SubscriptionLimits(
    IDbContextFactory<SoloEatsDbContext> factory,
    IEntitlementService entitlements,
    IUsageTracker usage) : ISubscriptionLimits
{
    public const int FreeDailyImports = 3;
    public const int FreeSwitchesPerWindow = 1;
    private static readonly TimeSpan SwitchWindow = TimeSpan.FromDays(30);
    private static readonly TimeSpan ImportWindow = TimeSpan.FromHours(24);

    public async ValueTask<LimitDecision> CheckPatternSwitchAsync(string userId, CancellationToken ct = default)
    {
        var ent = await entitlements.GetAsync(userId, ct);
        if (ent.IsPro)
            return new LimitDecision(true, "ok", int.MaxValue);

        await using var db = await factory.CreateDbContextAsync(ct);
        var profile = await db.DietProfiles.AsNoTracking()
            .Select(p => new { p.UserId, p.PatternSwitchCount, p.SwitchWindowStartUtc })
            .FirstOrDefaultAsync(p => p.UserId == userId, ct);

        var remaining = profile is null
            ? FreeSwitchesPerWindow
            : profile.SwitchWindowStartUtc is null || DateTimeOffset.UtcNow - profile.SwitchWindowStartUtc > SwitchWindow
                ? FreeSwitchesPerWindow
                : Math.Max(0, FreeSwitchesPerWindow - profile.PatternSwitchCount);

        return new LimitDecision(
            remaining > 0,
            remaining > 0 ? "ok" : "Free plan allows one dietary pattern switch per month. Upgrade to Pro for unlimited switching.",
            remaining);
    }

    public async Task RecordPatternSwitchAsync(string userId, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var profile = await db.DietProfiles.FirstOrDefaultAsync(p => p.UserId == userId, ct);
        if (profile is null) return;

        if (profile.SwitchWindowStartUtc is null || DateTimeOffset.UtcNow - profile.SwitchWindowStartUtc > SwitchWindow)
        {
            profile.SwitchWindowStartUtc = DateTimeOffset.UtcNow;
            profile.PatternSwitchCount = 1;
        }
        else
        {
            profile.PatternSwitchCount++;
        }
        await db.SaveChangesAsync(ct);
    }

    public async ValueTask<int> GetMaxPlanDaysAsync(string userId, CancellationToken ct = default) =>
        (await entitlements.GetAsync(userId, ct)).MaxPlanDays;

    public async ValueTask<int> RemainingImportsAsync(string userId, CancellationToken ct = default)
    {
        var ent = await entitlements.GetAsync(userId, ct);
        if (ent.IsPro) return int.MaxValue;

        var used = await usage.CountAsync(userId, "import_url", ImportWindow, ct);
        return Math.Max(0, FreeDailyImports - used);
    }

    public async ValueTask RecordImportAsync(string userId, CancellationToken ct = default) =>
        await usage.RecordAsync(userId, "import_url", ct);
}
