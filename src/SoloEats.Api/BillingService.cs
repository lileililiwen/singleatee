using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SoloEats.Domain;
using SoloEats.Infrastructure;

namespace SoloEats.Api;

/// <summary>
/// Webhook-driven subscription state sync. Stripe events are the source of truth;
/// processing is idempotent (event-id ledger) and entitlement caches are invalidated on change.
/// </summary>
public class BillingService(IDbContextFactory<SoloEatsDbContext> factory, IEntitlementService entitlements)
{
    /// <summary>Applies one verified event. Returns false for duplicates (idempotency).</summary>
    public async Task<bool> ApplyAsync(StripeEventEnvelope envelope, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);

        // Idempotency ledger: duplicate deliveries are no-ops.
        if (await db.ProcessedWebhookEvents.AnyAsync(e => e.EventId == envelope.Id, ct))
            return false;
        db.ProcessedWebhookEvents.Add(new ProcessedWebhookEvent { EventId = envelope.Id });

        switch (envelope.Type)
        {
            case "checkout.session.completed":
                await UpsertFromCheckoutAsync(db, envelope, ct);
                break;

            case "customer.subscription.updated":
            case "invoice.payment_failed":
                await SyncSubscriptionAsync(db, envelope, ct);
                break;

            case "customer.subscription.deleted":
                var canceled = await FindBySubscriptionIdAsync(db, envelope.SubscriptionId, ct);
                if (canceled is not null)
                {
                    canceled.Status = "canceled";
                    canceled.UpdatedAtUtc = DateTimeOffset.UtcNow;
                    await InvalidateAsync(db, canceled.UserId, ct);
                }
                break;
        }

        await db.SaveChangesAsync(ct);
        return true;
    }

    private async Task UpsertFromCheckoutAsync(SoloEatsDbContext db, StripeEventEnvelope e, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(e.UserId)) return;

        var plan = PlanForPrice(e.PriceId) ?? PlanNames.ProMonthly;
        var subscription = await db.Subscriptions.FirstOrDefaultAsync(s => s.UserId == e.UserId, ct);
        if (subscription is null)
        {
            subscription = new Subscription { UserId = e.UserId };
            db.Subscriptions.Add(subscription);
        }
        subscription.StripeCustomerId ??= e.CustomerId ?? "";
        subscription.StripeSubscriptionId = e.SubscriptionId;
        subscription.Plan = plan;
        subscription.Status = "active";
        subscription.CurrentPeriodEnd = e.CurrentPeriodEnd;
        subscription.UpdatedAtUtc = DateTimeOffset.UtcNow;

        await InvalidateAsync(db, e.UserId, ct);
    }

    private async Task SyncSubscriptionAsync(SoloEatsDbContext db, StripeEventEnvelope e, CancellationToken ct)
    {
        var subscription = await FindBySubscriptionIdAsync(db, e.SubscriptionId, ct);
        if (subscription is null) return;

        if (e.PriceId is { } price && PlanForPrice(price) is { } plan)
            subscription.Plan = plan;
        if (e.Status is { } status)
            subscription.Status = status;
        if (e.CurrentPeriodEnd is { } end)
            subscription.CurrentPeriodEnd = end;
        subscription.UpdatedAtUtc = DateTimeOffset.UtcNow;

        // past_due keeps Pro through Stripe's dunning cycle; only terminal states drop it.
        await InvalidateAsync(db, subscription.UserId, ct);
    }

    private static async Task<Subscription?> FindBySubscriptionIdAsync(
        SoloEatsDbContext db, string? subscriptionId, CancellationToken ct) =>
        string.IsNullOrEmpty(subscriptionId)
            ? null
            : await db.Subscriptions.FirstOrDefaultAsync(s => s.StripeSubscriptionId == subscriptionId, ct);

    private async Task InvalidateAsync(SoloEatsDbContext db, string userId, CancellationToken ct)
    {
        await db.SaveChangesAsync(ct); // persist before cache invalidation so reload sees new state
        await entitlements.InvalidateAsync(userId);
    }

    public static string? PlanForPrice(string? priceId) =>
        priceId switch
        {
            null => null,
            var p when p == BillingConfig.PriceMonthly => PlanNames.ProMonthly,
            var p when p == BillingConfig.PriceYearly => PlanNames.ProYearly,
            _ => null,
        };
}

/// <summary>Static access to configured price IDs for webhook mapping (set at startup).</summary>
public static class BillingConfig
{
    public static string? PriceMonthly { get; set; }
    public static string? PriceYearly { get; set; }
}
