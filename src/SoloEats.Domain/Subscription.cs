namespace SoloEats.Domain;

public static class PlanNames
{
    public const string Free = "Free";
    public const string ProMonthly = "ProMonthly";
    public const string ProYearly = "ProYearly";

    /// <summary>Stripe statuses that keep Pro entitlements active (past_due = dunning grace).</summary>
    public static readonly HashSet<string> ActiveStatuses = ["active", "trialing", "past_due"];
}

public class Subscription
{
    public int Id { get; set; }

    /// <summary>AspNetUsers.Id; one subscription row per user.</summary>
    public string UserId { get; set; } = default!;
    public string StripeCustomerId { get; set; } = default!;
    public string? StripeSubscriptionId { get; set; }

    public string Plan { get; set; } = PlanNames.Free;
    public string Status { get; set; } = "inactive";

    public DateTimeOffset? CurrentPeriodEnd { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; } = DateTimeOffset.UtcNow;

    public bool IsPro => Plan is PlanNames.ProMonthly or PlanNames.ProYearly
                         && Status is not ("canceled" or "incomplete" or "incomplete_expired" or "unpaid");
}

/// <summary>Webhook idempotency ledger: each Stripe event ID is processed at most once.</summary>
public class ProcessedWebhookEvent
{
    public string EventId { get; set; } = default!;
    public DateTimeOffset ProcessedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

/// <summary>Append-only usage event for rolling-window limits (e.g., URL imports per 24 h).</summary>
public class UsageEvent
{
    public long Id { get; set; }
    public string UserId { get; set; } = default!;

    /// <summary>"import_url", "pattern_switch", …</summary>
    public string Metric { get; set; } = default!;
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}
