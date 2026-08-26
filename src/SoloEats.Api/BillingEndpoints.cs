using Microsoft.EntityFrameworkCore;
using SoloEats.Domain;
using SoloEats.Infrastructure;

namespace SoloEats.Api;

public static class BillingEndpoints
{
    public static void MapBillingEndpoints(this WebApplication app)
    {
        var billing = app.MapGroup("/api/billing").RequireAuthorization();
        billing.MapPost("/checkout", CheckoutAsync);
        billing.MapPost("/portal", PortalAsync);
        billing.MapGet("/quota", QuotaAsync);

        // Stripe calls this; signature-verified, no auth middleware.
        app.MapPost("/api/webhooks/stripe", WebhookAsync);
    }

    private static async Task<IResult> CheckoutAsync(
        CheckoutRequest request,
        IUserContext userContext,
        IStripeGateway stripe,
        SoloEatsDbContext db,
        BillingOptions options)
    {
        if (!stripe.IsConfigured)
            return Results.Json(new { error = "billing_unavailable", message = "Payments are not configured yet." }, statusCode: 503);

        var priceId = request.Term switch
        {
            "yearly" => options.PriceYearly,
            _ => options.PriceMonthly,
        };
        if (priceId is null)
            return Results.Json(new { error = "billing_unavailable", message = "Plan prices are not configured." }, statusCode: 503);

        var user = await db.Users.FirstAsync(u => u.Id == userContext.UserId);
        var url = await stripe.CreateCheckoutSessionAsync(
            userContext.UserId!, user.Email ?? "", priceId, options.SuccessUrl, options.CancelUrl);
        return Results.Ok(new CheckoutResponse(url));
    }

    private static async Task<IResult> PortalAsync(
        IUserContext userContext,
        IStripeGateway stripe,
        SoloEatsDbContext db,
        BillingOptions options)
    {
        if (!stripe.IsConfigured)
            return Results.Json(new { error = "billing_unavailable", message = "Payments are not configured yet." }, statusCode: 503);

        var subscription = await db.Subscriptions.AsNoTracking()
            .FirstOrDefaultAsync(s => s.UserId == userContext.UserId);
        if (subscription?.StripeCustomerId is not { Length: > 0 } customerId)
            return Results.Json(new { error = "no_customer", message = "Subscribe first to manage your plan." }, statusCode: 409);

        var url = await stripe.CreatePortalSessionAsync(customerId, options.SuccessUrl);
        return Results.Ok(new CheckoutResponse(url));
    }

    /// <summary>Remaining quota for UI badges ("1 import left today").</summary>
    private static async Task<IResult> QuotaAsync(
        IUserContext userContext,
        IEntitlementService entitlements,
        ISubscriptionLimits limits)
    {
        var ent = await entitlements.GetAsync(userContext.UserId!);
        var remainingImports = await limits.RemainingImportsAsync(userContext.UserId!);
        return Results.Ok(new QuotaResponse(
            ent.IsPro,
            ent.MaxPlanDays,
            remainingImports == int.MaxValue ? (int?)null : remainingImports,
            ent.CanUseAiSubstitutions,
            ent.CanExportShoppingList,
            ent.CanArchivePlans,
            ent.CanUseAdvancedNutrition));
    }

    /// <summary>Signature-verified, idempotent webhook processing.</summary>
    private static async Task<IResult> WebhookAsync(
        HttpContext http,
        IStripeGateway stripe,
        BillingService billing,
        SoloEats.Notifications.NotificationService notifications)
    {
        string json;
        using (var reader = new StreamReader(http.Request.Body))
            json = await reader.ReadToEndAsync();

        var signature = http.Request.Headers["Stripe-Signature"].ToString();
        StripeEventEnvelope envelope;
        try
        {
            envelope = stripe.ParseWebhook(json, signature);
        }
        catch (Exception e) when (e is Stripe.StripeException or InvalidOperationException or System.Text.Json.JsonException)
        {
            return Results.BadRequest(new { error = "invalid_signature" });
        }

        var applied = await billing.ApplyAsync(envelope);

        // Transactional dunning emails (bypass optional-type preferences).
        if (applied)
        {
            var userId = await ResolveUserIdAsync(http, envelope);
            if (userId is not null)
            {
                switch (envelope.Type)
                {
                    case "invoice.payment_failed":
                        await notifications.SendPaymentFailedAsync(userId);
                        break;
                    case "customer.subscription.deleted":
                        await notifications.SendDowngradeNoticeAsync(userId);
                        break;
                }
            }
        }

        return Results.Ok(new WebhookResponse(envelope.Id, applied));
    }

    private static async Task<string?> ResolveUserIdAsync(HttpContext http, StripeEventEnvelope envelope)
    {
        if (envelope.UserId is not null) return envelope.UserId;
        if (envelope.SubscriptionId is null) return null;

        var db = http.RequestServices.GetRequiredService<SoloEatsDbContext>();
        return await db.Subscriptions
            .Where(s => s.StripeSubscriptionId == envelope.SubscriptionId)
            .Select(s => s.UserId)
            .FirstOrDefaultAsync();
    }
}

public sealed record CheckoutRequest(string Term);
public sealed record CheckoutResponse(string Url);
public sealed record WebhookResponse(string EventId, bool Applied);
public sealed record QuotaResponse(
    bool IsPro,
    int MaxPlanDays,
    int? ImportsRemainingToday,
    bool CanUseAiSubstitutions,
    bool CanExportShoppingList,
    bool CanArchivePlans,
    bool CanUseAdvancedNutrition);
