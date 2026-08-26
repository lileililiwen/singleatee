using System.Text;
using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using SoloEats.Domain;
using SoloEats.Infrastructure;

namespace SoloEats.Notifications;

/// <summary>
/// HMAC-signed unsubscribe links so email recipients can opt out without a session.
/// </summary>
public class UnsubscribeTokens(IDbContextFactory<SoloEatsDbContext> factory, EmailOptions options)
{
    private byte[] Key =>
        SHA256.HashData(Encoding.UTF8.GetBytes("unsub:" + (options.Host ?? options.PublicBaseUrl)));

    public string BuildUrl(string userId, string type, string email)
    {
        var stamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var payload = $"{userId}.{type}.{stamp}";
        var sig = Sign(payload);
        return $"{options.PublicBaseUrl}/api/me/notifications/unsubscribe?userId={Uri.EscapeDataString(userId)}&type={type}&stamp={stamp}&sig={sig}";
    }

    public bool Validate(string userId, string type, long stamp, string sig)
    {
        // Links valid for 90 days.
        if (DateTimeOffset.UtcNow.ToUnixTimeSeconds() - stamp > 90L * 24 * 3600) return false;
        var expected = Sign($"{userId}.{type}.{stamp}");
        return CryptographicOperations.FixedTimeEquals(
            Convert.FromHexString(sig.PadRight(64, '0')[..64]),
            Convert.FromHexString(expected));
    }

    private string Sign(string payload)
    {
        using var hmac = new HMACSHA256(Key);
        return Convert.ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes(payload))).ToLowerInvariant();
    }

    /// <summary>Applies an opt-out for the given optional type.</summary>
    public async Task<bool> ApplyAsync(string userId, string type, CancellationToken ct = default)
    {
        if (type is not ("expiry" or "plan")) return false;

        await using var db = await factory.CreateDbContextAsync(ct);
        var prefs = await db.NotificationPreferences.FirstOrDefaultAsync(p => p.UserId == userId, ct);
        if (prefs is null)
        {
            prefs = new NotificationPreference { UserId = userId };
            db.NotificationPreferences.Add(prefs);
        }
        if (type == "expiry") prefs.ExpiryNudges = false;
        else prefs.PlanReminders = false;
        await db.SaveChangesAsync(ct);
        return true;
    }
}
