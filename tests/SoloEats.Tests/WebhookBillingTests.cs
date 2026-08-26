using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SoloEats.Domain;
using SoloEats.Api;
using SoloEats.Infrastructure;

namespace SoloEats.Tests;

/// <summary>
/// Webhook pipeline tests with canned envelopes: idempotency, checkout→Pro,
/// downgrade-after-dunning, price→plan mapping.
/// </summary>
public class WebhookBillingTests : IAsyncLifetime
{
    private readonly DbContextOptions<SoloEatsDbContext> _options = new DbContextOptionsBuilder<SoloEatsDbContext>()
        .UseInMemoryDatabase($"webhook-{Guid.NewGuid()}")
        .Options;
    private const string UserId = "webhook-user";

    public async Task InitializeAsync()
    {
        await using var db = new SoloEatsDbContext(_options);
        db.DietProfiles.Add(new DietProfile { UserId = UserId, Mode = DietMode.Standard });
        await db.SaveChangesAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private BillingService Build() =>
        new(new SingleDbContextFactory(_options),
            new EntitlementService(new SingleDbContextFactory(_options),
                new Microsoft.Extensions.Caching.Memory.MemoryCache(
                    Microsoft.Extensions.Options.Options.Create(new Microsoft.Extensions.Caching.Memory.MemoryCacheOptions()))));

    private static StripeEventEnvelope Checkout(string id) => new(
        Id: id, Type: "checkout.session.completed",
        UserId: UserId, CustomerId: "cus_new", SubscriptionId: "sub_123",
        PriceId: BillingConfig.PriceMonthly ?? "price_monthly_test",
        Status: null, CurrentPeriodEnd: DateTimeOffset.UtcNow.AddMonths(1));

    [Fact]
    public async Task Duplicate_webhook_delivery_is_idempotent()
    {
        var billing = Build();
        BillingConfig.PriceMonthly ??= "price_monthly_test";

        Assert.True(await billing.ApplyAsync(Checkout("evt_1")));
        Assert.False(await billing.ApplyAsync(Checkout("evt_1"))); // duplicate ignored

        await using var db = new SoloEatsDbContext(_options);
        Assert.Equal(1, await db.ProcessedWebhookEvents.CountAsync());
        Assert.Equal(1, await db.Subscriptions.CountAsync());
    }

    [Fact]
    public async Task Checkout_grants_pro_and_price_maps_to_plan()
    {
        BillingConfig.PriceMonthly = "price_monthly_test";
        BillingConfig.PriceYearly = "price_yearly_test";
        var billing = Build();

        await billing.ApplyAsync(Checkout("evt_checkout"));

        await using var db = new SoloEatsDbContext(_options);
        var sub = await db.Subscriptions.SingleAsync(s => s.UserId == UserId);
        Assert.Equal(PlanNames.ProMonthly, sub.Plan);
        Assert.Equal("active", sub.Status);
        Assert.True(sub.IsPro);
    }

    [Fact]
    public async Task Cancellation_downgrades_after_period()
    {
        BillingConfig.PriceMonthly = "price_monthly_test";
        var billing = Build();
        await billing.ApplyAsync(Checkout("evt_c1"));

        var canceled = new StripeEventEnvelope(
            Id: "evt_c2", Type: "customer.subscription.deleted",
            UserId: null, CustomerId: "cus_new", SubscriptionId: "sub_123",
            PriceId: null, Status: "canceled", CurrentPeriodEnd: null);
        await billing.ApplyAsync(canceled);

        await using var db = new SoloEatsDbContext(_options);
        var sub = await db.Subscriptions.SingleAsync(s => s.UserId == UserId);
        Assert.Equal("canceled", sub.Status);
        Assert.False(sub.IsPro);
    }

    [Fact]
    public async Task Payment_failure_keeps_pro_through_dunning()
    {
        BillingConfig.PriceMonthly = "price_monthly_test";
        var billing = Build();
        await billing.ApplyAsync(Checkout("evt_d1"));

        await billing.ApplyAsync(new StripeEventEnvelope(
            Id: "evt_d2", Type: "invoice.payment_failed",
            UserId: null, CustomerId: null, SubscriptionId: "sub_123",
            PriceId: null, Status: "past_due", CurrentPeriodEnd: null));

        await using var db = new SoloEatsDbContext(_options);
        var sub = await db.Subscriptions.SingleAsync(s => s.UserId == UserId);
        Assert.Equal("past_due", sub.Status);
        Assert.True(sub.IsPro); // dunning grace
    }

    [Fact]
    public async Task Yearly_price_maps_to_pro_yearly_on_update()
    {
        BillingConfig.PriceMonthly = "price_monthly_test";
        BillingConfig.PriceYearly = "price_yearly_test";
        var billing = Build();
        await billing.ApplyAsync(Checkout("evt_y1"));

        await billing.ApplyAsync(new StripeEventEnvelope(
            Id: "evt_y2", Type: "customer.subscription.updated",
            UserId: null, CustomerId: "cus_new", SubscriptionId: "sub_123",
            PriceId: "price_yearly_test", Status: "active", CurrentPeriodEnd: DateTimeOffset.UtcNow.AddYears(1)));
        await billing.ApplyAsync(new StripeEventEnvelope(
            Id: "evt_y3", Type: "customer.subscription.updated",
            UserId: null, CustomerId: "cus_new", SubscriptionId: "sub_123",
            PriceId: "price_yearly_test", Status: "active", CurrentPeriodEnd: DateTimeOffset.UtcNow.AddYears(1)));

        await using var db = new SoloEatsDbContext(_options);
        var sub = await db.Subscriptions.SingleAsync(s => s.UserId == UserId);
        Assert.Equal(PlanNames.ProYearly, sub.Plan);
    }
}
