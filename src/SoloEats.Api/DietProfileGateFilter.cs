using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace SoloEats.Api;

/// <summary>
/// Blocks diet-dependent endpoints until the user completed profile setup.
/// Returns 409 with an error code the UI maps to the onboarding flow.
/// </summary>
public sealed class DietProfileGateFilter : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var userContext = context.HttpContext.RequestServices.GetRequiredService<IUserContext>();
        if (userContext.UserId is null)
            return Results.Unauthorized();

        var profile = await userContext.GetProfileAsync(context.HttpContext.RequestAborted);
        if (profile is null)
            return Results.Json(new SetupRequiredResponse("setup_required", "Complete your diet profile before using this feature."), statusCode: StatusCodes.Status409Conflict);

        return await next(context);
    }
}

public static class DietProfileGateExtensions
{
    public static RouteHandlerBuilder RequireDietProfile(this RouteHandlerBuilder builder) =>
        builder.AddEndpointFilter<DietProfileGateFilter>();

    public static RouteGroupBuilder RequireDietProfile(this RouteGroupBuilder builder) =>
        builder.AddEndpointFilter<DietProfileGateFilter>();
}

public sealed record SetupRequiredResponse(string Error, string Message);

public sealed record UpgradeRequiredResponse(string Error, string Message, string[] Features)
{
    public static UpgradeRequiredResponse ForImports() => new(
        "upgrade_required",
        "You've used all 3 free imports today. Upgrade to Pro for unlimited imports.",
        ["unlimited_imports"]);
}
