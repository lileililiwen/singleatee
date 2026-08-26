using Microsoft.Extensions.Logging;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using SoloEats.Domain;
using SoloEats.Infrastructure;

namespace SoloEats.Notifications;

public sealed record DigestItem(string CanonicalName, double Quantity, DateOnly? ExpiresOn, string Bucket);

/// <summary>
/// High-level notification sending: preference gating, template rendering,
/// logging, and daily-digest dedupe. Dunning emails bypass optional-type gating.
/// </summary>
public class NotificationService(
    IDbContextFactory<SoloEatsDbContext> factory,
    IEmailSender sender,
    TemplateRenderer templates,
    UnsubscribeTokens unsubscribeTokens,
    EmailOptions options,
    ILogger<NotificationService>? logger = null)
{
    public const string MetricDigestDay = "digest-day";

    public async Task<bool> SendExpiryDigestAsync(
        string userId, IReadOnlyList<DigestItem> items, CancellationToken ct = default)
    {
        var (email, prefs) = await ResolveRecipientAsync(userId, ct);
        if (email is null || !prefs.ExpiryNudges || items.Count == 0) return false;

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        await using var db = await factory.CreateDbContextAsync(ct);

        // Day-marker dedupe: unique index makes a second send today impossible.
        if (await db.EmailLogs.AnyAsync(l => l.UserId == userId && l.TemplateKey == TemplateKeys.ExpiryDigest && l.DayMarker == today, ct))
            return false;

        var listHtml = string.Join("", items.Select(i =>
            $"<li><b>{i.CanonicalName}</b> — {Math.Round(i.Quantity)} g " +
            $"({(i.ExpiresOn is { } d ? $"expires {d:MMM dd}" : i.Bucket.ToLowerInvariant())})</li>"));

        var (subject, body) = templates.Render(TemplateKeys.ExpiryDigest, new Dictionary<string, string>
        {
            ["item_count"] = items.Count.ToString(),
            ["items"] = listHtml,
            ["plan_url"] = $"{options.PublicBaseUrl}/planner.html",
            ["unsubscribe_url"] = unsubscribeTokens.BuildUrl(userId, "expiry", email),
        });

        db.EmailLogs.Add(new EmailLog
        {
            UserId = userId, TemplateKey = TemplateKeys.ExpiryDigest, ToEmail = email,
            DayMarker = today,
        });
        await SendLoggedAsync(db, userId, () => sender.SendAsync(email, subject, body, Headers(userId, "expiry", email)), ct);
        return true;
    }

    public async Task<bool> SendPlanReminderAsync(string userId, DateOnly startDate, int days, int planId, CancellationToken ct = default)
    {
        var (email, prefs) = await ResolveRecipientAsync(userId, ct);
        if (email is null || !prefs.PlanReminders) return false;

        var (subject, body) = templates.Render(TemplateKeys.PlanReminder, new Dictionary<string, string>
        {
            ["days"] = days.ToString(),
            ["start_date"] = startDate.ToString("MMM dd"),
            ["plan_url"] = $"{options.PublicBaseUrl}/planner.html",
            ["unsubscribe_url"] = unsubscribeTokens.BuildUrl(userId, "plan", email),
        });
        return await SendOptionalAsync(userId, email!, TemplateKeys.PlanReminder, subject, body, "plan", ct);
    }

    /// <summary>Re-engagement variant, throttled to once per 14 days.</summary>
    public async Task<bool> SendReEngagementAsync(string userId, CancellationToken ct = default)
    {
        var (email, prefs) = await ResolveRecipientAsync(userId, ct);
        if (email is null || !prefs.PlanReminders) return false;

        await using var db = await factory.CreateDbContextAsync(ct);
        var cutoff = DateTimeOffset.UtcNow - TimeSpan.FromDays(14);
        var recent = await db.EmailLogs.AsNoTracking()
            .AnyAsync(l => l.UserId == userId
                           && (l.TemplateKey == TemplateKeys.ReEngagement || l.TemplateKey == TemplateKeys.PlanReminder)
                           && l.CreatedAtUtc >= cutoff, ct);
        if (recent) return false;

        var (subject, body) = templates.Render(TemplateKeys.ReEngagement, new Dictionary<string, string>
        {
            ["planner_url"] = $"{options.PublicBaseUrl}/planner.html",
            ["unsubscribe_url"] = unsubscribeTokens.BuildUrl(userId, "plan", email),
        });
        return await SendOptionalAsync(userId, email!, TemplateKeys.ReEngagement, subject, body, "plan", ct);
    }

    /// <summary>Transactional: ignores optional-type preferences.</summary>
    public async Task<bool> SendPaymentFailedAsync(string userId, CancellationToken ct = default)
    {
        var (email, _) = await ResolveRecipientAsync(userId, ct);
        if (email is null) return false;

        var (subject, body) = templates.Render(TemplateKeys.PaymentFailed, new Dictionary<string, string>
        {
            ["portal_url"] = $"{options.PublicBaseUrl}/dashboard.html",
        });
        return await SendTransactionalAsync(userId, email, TemplateKeys.PaymentFailed, subject, body, ct);
    }

    /// <summary>Transactional: ignores optional-type preferences.</summary>
    public async Task<bool> SendDowngradeNoticeAsync(string userId, CancellationToken ct = default)
    {
        var (email, _) = await ResolveRecipientAsync(userId, ct);
        if (email is null) return false;

        var (subject, body) = templates.Render(TemplateKeys.DowngradeNotice, new Dictionary<string, string>
        {
            ["subscribe_url"] = $"{options.PublicBaseUrl}/dashboard.html",
        });
        return await SendTransactionalAsync(userId, email, TemplateKeys.DowngradeNotice, subject, body, ct);
    }

    private async Task<(string? Email, NotificationPreference Prefs)> ResolveRecipientAsync(string userId, CancellationToken ct)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var email = await db.Users.Where(u => u.Id == userId).Select(u => u.Email).FirstOrDefaultAsync(ct);
        if (email is null) return (null, new NotificationPreference { UserId = userId });

        var prefs = await db.NotificationPreferences.FirstOrDefaultAsync(p => p.UserId == userId, ct)
                    ?? new NotificationPreference { UserId = userId };
        return (email, prefs);
    }

    private async Task<bool> SendOptionalAsync(
        string userId, string email, string templateKey, string subject, string body, string unsubType, CancellationToken ct)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        db.EmailLogs.Add(new EmailLog { UserId = userId, TemplateKey = templateKey, ToEmail = email });
        await SendLoggedAsync(db, userId, () => sender.SendAsync(email, subject, body, Headers(userId, unsubType, email)), ct);
        return true;
    }

    private async Task<bool> SendTransactionalAsync(
        string userId, string email, string templateKey, string subject, string body, CancellationToken ct)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        db.EmailLogs.Add(new EmailLog { UserId = userId, TemplateKey = templateKey, ToEmail = email });
        // Transactional emails carry no List-Unsubscribe header.
        await SendLoggedAsync(db, userId, () => sender.SendAsync(email, subject, body), ct);
        return true;
    }

    private async Task SendLoggedAsync(SoloEatsDbContext db, string userId, Func<Task> send, CancellationToken ct)
    {
        try
        {
            await send();
            await db.SaveChangesAsync(ct);
        }
        catch (Exception e)
        {
            logger?.LogWarning(e, "Email send failed for {UserId}", userId);
            db.EmailLogs.Add(new EmailLog
            {
                UserId = userId, TemplateKey = "send_error", ToEmail = "",
                Status = "failed", Error = e.Message[..Math.Min(e.Message.Length, 400)],
            });
            await db.SaveChangesAsync(ct);
        }
    }

    private IReadOnlyDictionary<string, string> Headers(string userId, string type, string email)
    {
        var url = unsubscribeTokens.BuildUrl(userId, type, email);
        return new Dictionary<string, string>
        {
            ["List-Unsubscribe"] = $"<{url}>",
        };
    }
}
