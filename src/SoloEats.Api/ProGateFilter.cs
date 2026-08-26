using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using SoloEats.Domain;

namespace SoloEats.Api;

/// <summary>
/// Pro-only gate: returns 402 with upgrade metadata instead of executing the handler.
/// Mirrors the RequireDietProfile pattern for uniform limit semantics.
/// </summary>
public sealed class ProGateFilter : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var entitlements = context.HttpContext.RequestServices.GetRequiredService<IEntitlementService>();
        var userId = context.HttpContext.RequestServices.GetRequiredService<IUserContext>().UserId;
        if (userId is null) return Results.Unauthorized();

        var ent = await entitlements.GetAsync(userId, context.HttpContext.RequestAborted);
        if (!ent.IsPro)
            return Results.Json(new UpgradeRequiredResponse(
                "upgrade_required",
                "This feature is part of SoloEats Pro ($5.99/month or $49.99/year).",
                new[] { "ai_substitutions", "pdf_export", "plan_archiving", "advanced_nutrition" }), statusCode: 402);

        return await next(context);
    }
}

public static class ProGateExtensions
{
    public static RouteHandlerBuilder RequirePro(this RouteHandlerBuilder builder) =>
        builder.AddEndpointFilter<ProGateFilter>();
}
