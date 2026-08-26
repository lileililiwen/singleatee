using Microsoft.EntityFrameworkCore;
using SoloEats.Domain;
using SoloEats.Infrastructure;
using SoloEats.Notifications;

namespace SoloEats.Api;

public static class NotificationEndpoints
{
    public static void MapNotificationEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/me/notifications").RequireAuthorization();
        group.MapGet("/", GetAsync);
        group.MapPut("/", PutAsync);
        // Email-link opt-out (no session; HMAC-validated).
        app.MapGet("/api/me/notifications/unsubscribe", UnsubscribeAsync);
    }

    private static async Task<IResult> GetAsync(IUserContext userContext, SoloEatsDbContext db)
    {
        var prefs = await db.NotificationPreferences.AsNoTracking()
            .FirstOrDefaultAsync(p => p.UserId == userContext.UserId);
        return Results.Ok(new NotificationPreferencesResponse(
            ExpiryNudges: prefs?.ExpiryNudges ?? true,
            PlanReminders: prefs?.PlanReminders ?? true));
    }

    private static async Task<IResult> PutAsync(
        UpdateNotificationPreferencesRequest request,
        IUserContext userContext,
        SoloEatsDbContext db)
    {
        var prefs = await db.NotificationPreferences.FirstOrDefaultAsync(p => p.UserId == userContext.UserId);
        if (prefs is null)
        {
            prefs = new NotificationPreference { UserId = userContext.UserId! };
            db.NotificationPreferences.Add(prefs);
        }
        prefs.ExpiryNudges = request.ExpiryNudges;
        prefs.PlanReminders = request.PlanReminders;
        await db.SaveChangesAsync();
        return Results.NoContent();
    }

    private static async Task<IResult> UnsubscribeAsync(
        string userId,
        string type,
        long stamp,
        string sig,
        UnsubscribeTokens tokens)
    {
        if (!tokens.Validate(userId, type, stamp, sig))
            return Results.Content("<html><body><p>This unsubscribe link is invalid or expired.</p></body></html>", "text/html");

        var applied = await tokens.ApplyAsync(userId, type);
        var message = applied
            ? $"You will no longer receive {(type == "expiry" ? "expiry nudges" : "plan reminders")}."
            : "Unknown notification type.";
        return Results.Content($"<html><body style=\"font-family:system-ui\"><p>{message}</p></body></html>", "text/html");
    }
}

public sealed record UpdateNotificationPreferencesRequest(bool ExpiryNudges, bool PlanReminders);
public sealed record NotificationPreferencesResponse(bool ExpiryNudges, bool PlanReminders);
