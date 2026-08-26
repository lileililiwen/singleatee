using System.Text.Json;
using SoloEats.Domain;

namespace SoloEats.Api;

public sealed record StripeEventEnvelope(
    string Id,
    string Type,
    string? UserId,
    string? CustomerId,
    string? SubscriptionId,
    string? PriceId,
    string? Status,
    DateTimeOffset? CurrentPeriodEnd);

/// <summary>
/// Narrow Stripe surface so the billing pipeline is testable without network access.
/// The real implementation wraps StripeClient; tests provide canned envelopes.
/// </summary>
public interface IStripeGateway
{
    bool IsConfigured { get; }

    Task<string> CreateCheckoutSessionAsync(string userId, string email, string priceId, string successUrl, string cancelUrl, CancellationToken ct = default);
    Task<string> CreatePortalSessionAsync(string customerId, string returnUrl, CancellationToken ct = default);

    /// <summary>Verifies the signature and projects the event onto a normalized envelope.</summary>
    StripeEventEnvelope ParseWebhook(string json, string signatureHeader);
}

public sealed class BillingOptions
{
    public string? SecretKey { get; set; }
    public string? WebhookSecret { get; set; }
    public string? PriceMonthly { get; set; }
    public string? PriceYearly { get; set; }
    public string SuccessUrl { get; set; } = "https://soloates.example/settings.html?upgraded=1";
    public string CancelUrl { get; set; } = "https://soloates.example/settings.html?canceled=1";
}

/// <summary>Stripe.net-backed gateway.</summary>
public sealed class StripeGateway : IStripeGateway
{
    private readonly BillingOptions _options;
    private readonly ILogger<StripeGateway>? _logger;

    public StripeGateway(BillingOptions options, ILogger<StripeGateway>? logger = null)
    {
        _options = options;
        _logger = logger;
        if (!string.IsNullOrWhiteSpace(options.SecretKey))
            Stripe.StripeConfiguration.ApiKey = options.SecretKey;
    }

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(_options.SecretKey)
        && !string.IsNullOrWhiteSpace(_options.PriceMonthly);

    public async Task<string> CreateCheckoutSessionAsync(
        string userId, string email, string priceId, string successUrl, string cancelUrl, CancellationToken ct = default)
    {
        var options = new Stripe.Checkout.SessionCreateOptions
        {
            Mode = "subscription",
            ClientReferenceId = userId,
            CustomerEmail = email,
            SuccessUrl = successUrl,
            CancelUrl = cancelUrl,
            LineItems =
            [
                new Stripe.Checkout.SessionLineItemOptions { Price = priceId, Quantity = 1 },
            ],
        };
        var service = new Stripe.Checkout.SessionService();
        var session = await service.CreateAsync(options, cancellationToken: ct);
        return session.Url;
    }

    public async Task<string> CreatePortalSessionAsync(string customerId, string returnUrl, CancellationToken ct = default)
    {
        var options = new Stripe.BillingPortal.SessionCreateOptions
        {
            Customer = customerId,
            ReturnUrl = returnUrl,
        };
        var service = new Stripe.BillingPortal.SessionService();
        var session = await service.CreateAsync(options, cancellationToken: ct);
        return session.Url;
    }

    public StripeEventEnvelope ParseWebhook(string json, string signatureHeader)
    {
        var stripeEvent = Stripe.EventUtility.ConstructEvent(json, signatureHeader, _options.WebhookSecret);
        _logger?.LogInformation("Stripe webhook {Type} ({Id})", stripeEvent.Type, stripeEvent.Id);

        string? userId = null, customerId = null, subscriptionId = null, priceId = null, status = null;
        DateTimeOffset? periodEnd = null;

        switch (stripeEvent.Type)
        {
            case "checkout.session.completed":
                var session = stripeEvent.Data.Object as Stripe.Checkout.Session;
                userId = session?.ClientReferenceId;
                customerId = session?.CustomerId;
                subscriptionId = session?.SubscriptionId;
                break;

            case "customer.subscription.updated":
            case "customer.subscription.deleted":
                var sub = stripeEvent.Data.Object as Stripe.Subscription;
                subscriptionId = sub?.Id;
                customerId = sub?.CustomerId;
                status = sub?.Status;
                periodEnd = sub?.Items?.FirstOrDefault()?.CurrentPeriodEnd is { } end
                    ? new DateTimeOffset(end, TimeSpan.Zero)
                    : null;
                priceId = sub?.Items?.FirstOrDefault()?.Price?.Id;
                break;

            case "invoice.payment_failed":
                var invoice = stripeEvent.Data.Object as Stripe.Invoice;
                subscriptionId = invoice?.Parent?.SubscriptionDetails?.SubscriptionId
                                 ?? invoice?.Lines?.FirstOrDefault()?.Parent?.SubscriptionItemDetails?.Subscription;
                status = "past_due";
                break;
        }

        return new StripeEventEnvelope(stripeEvent.Id, stripeEvent.Type, userId, customerId, subscriptionId, priceId, status, periodEnd);
    }
}
