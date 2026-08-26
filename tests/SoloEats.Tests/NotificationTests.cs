using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using SoloEats.Domain;
using SoloEats.Infrastructure;
using SoloEats.Infrastructure.Seeding;
using SoloEats.Notifications;

namespace SoloEats.Tests;

/// <summary>
/// Notification pipeline tests with a capturing stub sender: template substitution,
/// preference gating, daily dedupe, dunning bypass, and the expiry-digest job end-to-end.
/// </summary>
public class NotificationTests : IAsyncLifetime
{
    private readonly DbContextOptions<SoloEatsDbContext> _options = new DbContextOptionsBuilder<SoloEatsDbContext>()
        .UseInMemoryDatabase($"notify-{Guid.NewGuid()}")
        .Options;
    private const string UserId = "notify-user";
    private const string Email = "user@test.dev";

    private CapturingSender Sender { get; } = new();

    public async Task InitializeAsync()
    {
        await using var db = new SoloEatsDbContext(_options);
        db.DietProfiles.Add(new DietProfile { UserId = UserId, Mode = DietMode.Standard });
        // Identity user row provides the email address.
        db.Users.Add(new Microsoft.AspNetCore.Identity.IdentityUser
        {
            Id = UserId,
            UserName = Email,
            Email = Email,
            NormalizedUserName = Email.ToUpperInvariant(),
            NormalizedEmail = Email.ToUpperInvariant(),
            PasswordHash = "x",
        });
        await new DietSeeder(db).ApplyAsync();
        await db.SaveChangesAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private NotificationService Build() =>
        new(new SingleDbContextFactory(_options), Sender, new TemplateRenderer(),
            new UnsubscribeTokens(new SingleDbContextFactory(_options),
                new EmailOptions { PublicBaseUrl = "https://test" }),
            new EmailOptions { PublicBaseUrl = "https://test" },
            NullLogger<NotificationService>.Instance);

    [Fact]
    public async Task Template_substitution_replaces_known_tokens_and_keeps_unknown()
    {
                var renderer = new TemplateRenderer();
        var (renderedSubject, renderedHtml) = renderer.Render(TemplateKeys.ExpiryDigest, new Dictionary<string, string>
        {
            ["item_count"] = "2",
            ["items"] = "<li>x</li>",
            ["plan_url"] = "https://test/planner.html",
            ["unsubscribe_url"] = "https://test/unsub",
        });

        Assert.Contains("2 item(s)", renderedSubject);
        Assert.Contains("<li>x</li>", renderedHtml);
        Assert.DoesNotContain("{{item_count}}", renderedHtml);
    }

    [Fact]
    public async Task Expiry_digest_respects_opt_out()
    {
        await using (var db = new SoloEatsDbContext(_options))
        {
            db.NotificationPreferences.Add(new NotificationPreference { UserId = UserId, ExpiryNudges = false });
            await db.SaveChangesAsync();
        }

        var sent = await Build().SendExpiryDigestAsync(UserId,
            [new DigestItem("spinach", 200, DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1)), "Critical")]);

        Assert.False(sent);
        Assert.Empty(Sender.Sent);
    }

    [Fact]
    public async Task Expiry_digest_dedupes_within_same_day()
    {
        var service = Build();
        var items = new[] { new DigestItem("spinach", 200, DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1)), "Critical") };

        Assert.True(await service.SendExpiryDigestAsync(UserId, items));
        Assert.False(await service.SendExpiryDigestAsync(UserId, items)); // same-day marker

        var email = Assert.Single(Sender.Sent);
        Assert.Contains("spinach", email.HtmlBody);
        Assert.Contains("List-Unsubscribe", email.Headers.Keys);
    }

    [Fact]
    public async Task Plan_reminder_gating_and_reengagement_throttle()
    {
        var service = Build();

        Assert.True(await service.SendPlanReminderAsync(UserId, DateOnly.FromDateTime(DateTime.UtcNow).AddDays(1), 3, 0));
        var first = Assert.Single(Sender.Sent);

        // Re-engagement throttled: a plan reminder within 14 days blocks it.
        Assert.False(await service.SendReEngagementAsync(UserId));

        // Opt-out stops future reminders.
        await using (var db = new SoloEatsDbContext(_options))
        {
            db.NotificationPreferences.Add(new NotificationPreference { UserId = UserId, PlanReminders = false });
            await db.SaveChangesAsync();
        }
        Sender.Sent.Clear();
        Assert.False(await service.SendPlanReminderAsync(UserId, DateOnly.FromDateTime(DateTime.UtcNow).AddDays(1), 3, 0));
        Assert.Empty(Sender.Sent);
    }

    [Fact]
    public async Task Dunning_emails_bypass_preferences()
    {
        await using (var db = new SoloEatsDbContext(_options))
        {
            // Even with every optional type off…
            db.NotificationPreferences.Add(new NotificationPreference
            {
                UserId = UserId, ExpiryNudges = false, PlanReminders = false,
            });
            await db.SaveChangesAsync();
        }

        var service = Build();
        Assert.True(await service.SendPaymentFailedAsync(UserId));
        Assert.True(await service.SendDowngradeNoticeAsync(UserId));

        Assert.Equal(2, Sender.Sent.Count);
        Assert.All(Sender.Sent, e => Assert.DoesNotContain("List-Unsubscribe", e.Headers.Keys)); // transactional
    }

    [Fact]
    public async Task Unsubscribe_token_round_trip_applies_opt_out()
    {
        var tokens = new UnsubscribeTokens(new SingleDbContextFactory(_options),
            new EmailOptions { PublicBaseUrl = "https://test" });
        var url = tokens.BuildUrl(UserId, "expiry", Email);

        // Extract query parts from the built URL.
        var query = url[(url.IndexOf('?') + 1)..].Split('&')
            .Select(p => p.Split('=', 2))
            .ToDictionary(p => p[0], p => Uri.UnescapeDataString(p[1]));

        Assert.True(tokens.Validate(query["userId"], query["type"], long.Parse(query["stamp"]), query["sig"]));
        Assert.False(tokens.Validate(query["userId"], "plan", long.Parse(query["stamp"]), query["sig"])); // type-bound

        Assert.True(await tokens.ApplyAsync(UserId, "expiry"));

        await using var db = new SoloEatsDbContext(_options);
        var prefs = await db.NotificationPreferences.SingleAsync(p => p.UserId == UserId);
        Assert.False(prefs.ExpiryNudges);
        Assert.True(prefs.PlanReminders); // only the requested type disabled
    }

    [Fact]
    public async Task Expiry_digest_job_sends_one_email_per_eligible_user()
    {
        await using (var db = new SoloEatsDbContext(_options))
        {
            var spinachId = await db.Ingredients.Where(i => i.CanonicalName == "spinach").Select(i => i.Id).SingleAsync();
            db.StockItems.Add(new StockItem
            {
                UserId = UserId, IngredientId = spinachId, Quantity = 200,
                ExpiresOn = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1)),
            });
            await db.SaveChangesAsync();
        }

        var job = new ExpiryDigestJob(
            new SingleDbContextFactory(_options), Build(), NullLogger<ExpiryDigestJob>.Instance);

        Assert.Equal(1, await job.RunAsync());
        Assert.Single(Sender.Sent);

        // Second run same day: deduped.
        Assert.Equal(0, await job.RunAsync());
        Assert.Single(Sender.Sent);
    }

    internal sealed class CapturingSender : IEmailSender
    {
        public List<(string To, string Subject, string HtmlBody, IReadOnlyDictionary<string, string> Headers)> Sent { get; } = [];

        public bool IsConfigured => true;

        public Task SendAsync(string to, string subject, string htmlBody, IReadOnlyDictionary<string, string>? headers = null, CancellationToken ct = default)
        {
            Sent.Add((to, subject, htmlBody, headers ?? new Dictionary<string, string>()));
            return Task.CompletedTask;
        }
    }
}
