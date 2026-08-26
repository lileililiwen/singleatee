namespace SoloEats.Domain;

public class NotificationPreference
{
    public int Id { get; set; }

    /// <summary>AspNetUsers.Id; one row per user, created lazily (missing row = all defaults ON).</summary>
    public string UserId { get; set; } = default!;

    /// <summary>Daily digest of expiring fridge items. Optional type.</summary>
    public bool ExpiryNudges { get; set; } = true;

    /// <summary>Weekly plan reminder / re-engagement. Optional type.</summary>
    public bool PlanReminders { get; set; } = true;

    // Payment dunning emails are transactional and intentionally not opt-out-able.
}

public sealed record NotificationPreferences(
    bool ExpiryNudges,
    bool PlanReminders);

/// <summary>
/// Record of every email attempt. Doubles as the daily-digest dedupe marker via the
/// unique (UserId, TemplateKey, DayMarker) index.
/// </summary>
public class EmailLog
{
    public long Id { get; set; }
    public string UserId { get; set; } = default!;
    public string TemplateKey { get; set; } = default!;
    public string ToEmail { get; set; } = default!;

    /// <summary>"sent", "skipped", "failed".</summary>
    public string Status { get; set; } = "sent";
    public string? Error { get; set; }

    /// <summary>UTC day marker for daily-digest dedupe; null for non-daily emails.</summary>
    public DateOnly? DayMarker { get; set; }

    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}
