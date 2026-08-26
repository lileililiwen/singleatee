using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SoloEats.Domain;
using SoloEats.Infrastructure;

namespace SoloEats.Tests;

/// <summary>Unit tests for limit math: rolling import window, monthly switch cap, tier clamping.</summary>
public class SubscriptionLimitsTests : IAsyncLifetime
{
    private readonly DbContextOptions<SoloEatsDbContext> _options = new DbContextOptionsBuilder<SoloEatsDbContext>()
        .UseInMemoryDatabase($"limits-{Guid.NewGuid()}")
        .Options;
    private const string UserId = "limits-user";

    public async Task InitializeAsync()
    {
        await using var db = new SoloEatsDbContext(_options);
        db.DietProfiles.Add(new DietProfile { UserId = UserId, Mode = DietMode.Standard });
        await db.SaveChangesAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private (SubscriptionLimits Limits, SoloEatsDbContext Db) Build(bool pro)
    {
        var factory = new SingleDbContextFactory(_options);
        using var db = factory.CreateDbContext();
        db.Subscriptions.RemoveRange(db.Subscriptions.Where(s => s.UserId == UserId));
        db.SaveChanges();
        db.Subscriptions.Add(new Subscription
        {
            UserId = UserId,
            StripeCustomerId = "cus_test",
            Plan = pro ? PlanNames.ProYearly : PlanNames.Free,
            Status = pro ? "active" : "inactive",
        });
        db.SaveChanges();

        var entitlements = new EntitlementService(factory, new Microsoft.Extensions.Caching.Memory.MemoryCache(
            Microsoft.Extensions.Options.Options.Create(new Microsoft.Extensions.Caching.Memory.MemoryCacheOptions())));
        var usage = new UsageTracker(factory);
        return (new SubscriptionLimits(factory, entitlements, usage), db);
    }

    [Fact]
    public async Task Free_imports_exhaust_after_three_within_rolling_window()
    {
        var (limits, _) = Build(pro: false);

        Assert.Equal(3, await limits.RemainingImportsAsync(UserId));
        for (var i = 0; i < 3; i++)
        {
            await limits.RecordImportAsync(UserId);
            Assert.Equal(2 - i, await limits.RemainingImportsAsync(UserId));
        }
        Assert.Equal(0, await limits.RemainingImportsAsync(UserId));
    }

    [Fact]
    public async Task Rolling_window_frees_capacity_after_24h()
    {
        var (limits, db) = Build(pro: false);

        // Three imports 25 hours ago must not count against today's rolling window.
        await using (var seed = new SoloEatsDbContext(_options))
        {
            seed.UsageEvents.AddRange(Enumerable.Range(0, 3).Select(_ => new UsageEvent
            {
                UserId = UserId,
                Metric = "import_url",
                CreatedAtUtc = DateTimeOffset.UtcNow - TimeSpan.FromHours(25),
            }));
            await seed.SaveChangesAsync();
        }

        Assert.Equal(3, await limits.RemainingImportsAsync(UserId));
    }

    [Fact]
    public async Task Pro_has_unlimited_imports()
    {
        var (limits, _) = Build(pro: true);
        for (var i = 0; i < 10; i++) await limits.RecordImportAsync(UserId);
        Assert.Equal(int.MaxValue, await limits.RemainingImportsAsync(UserId));
    }

    [Fact]
    public async Task Free_pattern_switch_cap_and_pro_bypass()
    {
        var (freeLimits, freeDb) = Build(pro: false);

        Assert.True((await freeLimits.CheckPatternSwitchAsync(UserId)).Allowed);
        await freeLimits.RecordPatternSwitchAsync(UserId);
        var decision = await freeLimits.CheckPatternSwitchAsync(UserId);
        Assert.False(decision.Allowed);
        Assert.Contains("Upgrade to Pro", decision.Reason);

        var (proLimits, _) = Build(pro: true);
        Assert.True((await proLimits.CheckPatternSwitchAsync(UserId)).Allowed);
        Assert.Equal(int.MaxValue, (await proLimits.CheckPatternSwitchAsync(UserId)).SwitchesRemainingInWindow);
    }

    [Fact]
    public async Task Plan_days_clamp_by_tier()
    {
        var (freeLimits, _) = Build(pro: false);
        Assert.Equal(3, await freeLimits.GetMaxPlanDaysAsync(UserId));

        var (proLimits, _) = Build(pro: true);
        Assert.Equal(7, await proLimits.GetMaxPlanDaysAsync(UserId));
    }

    [Fact]
    public async Task Past_due_keeps_pro_entitlements()
    {
        var factory = new SingleDbContextFactory(_options);
        {
            await using var db = new SoloEatsDbContext(_options);
            db.Subscriptions.Add(new Subscription
            {
                UserId = UserId, StripeCustomerId = "cus_x", StripeSubscriptionId = "sub_1",
                Plan = PlanNames.ProMonthly, Status = "past_due",
            });
            await db.SaveChangesAsync();
        }

        var entitlements = new EntitlementService(factory, new Microsoft.Extensions.Caching.Memory.MemoryCache(
            Microsoft.Extensions.Options.Options.Create(new Microsoft.Extensions.Caching.Memory.MemoryCacheOptions())));
        var ent = await entitlements.GetAsync(UserId);
        Assert.True(ent.IsPro);
        Assert.Equal(7, ent.MaxPlanDays);
    }
}
