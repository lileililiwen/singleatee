using Microsoft.Extensions.Logging;
using Microsoft.EntityFrameworkCore;
using SoloEats.Domain;
using SoloEats.Infrastructure;

namespace SoloEats.Notifications;

/// <summary>Daily digest: one email per user listing Expired/Critical fridge items.</summary>
public class ExpiryDigestJob(
    IDbContextFactory<SoloEatsDbContext> factory,
    NotificationService notifications,
    ILogger<ExpiryDigestJob>? logger = null)
{
    public async Task<int> RunAsync(CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        var rows = await db.StockItems.AsNoTracking()
            .Include(i => i.Ingredient)
            .Where(i => i.Quantity > 0 && i.ExpiresOn != null && i.ExpiresOn <= today.AddDays(ExpiryBuckets.CriticalDays))
            .Select(i => new { i.UserId, Name = i.Ingredient.CanonicalName, i.Quantity, i.ExpiresOn })
            .ToListAsync(ct);
        var usersWithItems = rows.GroupBy(i => i.UserId).ToList();

        var sent = 0;
        foreach (var group in usersWithItems)
        {
            var items = group
                .Select(i => new DigestItem(i.Name, i.Quantity, i.ExpiresOn,
                    ExpiryBuckets.Classify(i.ExpiresOn, today).ToString()))
                .OrderBy(i => i.ExpiresOn)
                .ToList();

            if (await notifications.SendExpiryDigestAsync(group.Key, items, ct)) sent++;
        }
        logger?.LogInformation("Expiry digest: {Sent} emails sent to {Users} eligible users", sent, usersWithItems.Count);
        return sent;
    }
}

/// <summary>Afternoon-of-day-before reminders plus a throttled re-engagement variant.</summary>
public class PlanReminderJob(
    IDbContextFactory<SoloEatsDbContext> factory,
    NotificationService notifications,
    ILogger<PlanReminderJob>? logger = null)
{
    public async Task<(int Reminders, int ReEngagements)> RunAsync(CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var tomorrow = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(1);

        // Active plans starting tomorrow.
        var startingPlans = await db.MealPlans.AsNoTracking()
            .Where(p => p.IsActive && p.StartDate == tomorrow)
            .Select(p => new { p.UserId, p.Days })
            .ToListAsync(ct);

        var reminders = 0;
        foreach (var plan in startingPlans)
            if (await notifications.SendPlanReminderAsync(plan.UserId, tomorrow, plan.Days, 0, ct)) reminders++;

        // Re-engagement: profiled users with no active plan (throttled inside the service).
        var planUserIds = await db.MealPlans.AsNoTracking()
            .Where(p => p.IsActive)
            .Select(p => p.UserId)
            .Distinct()
            .ToListAsync(ct);
        var dormantUsers = await db.DietProfiles.AsNoTracking()
            .Where(p => !planUserIds.Contains(p.UserId))
            .Select(p => p.UserId)
            .ToListAsync(ct);

        var reEngaged = 0;
        foreach (var userId in dormantUsers)
            if (await notifications.SendReEngagementAsync(userId, ct)) reEngaged++;

        logger?.LogInformation("Plan reminders: {Reminders} sent, {ReEngaged} re-engagement emails", reminders, reEngaged);
        return (reminders, reEngaged);
    }
}
