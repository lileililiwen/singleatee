using Microsoft.EntityFrameworkCore;
using SoloEats.Domain;
using SoloEats.DietEngine;
using SoloEats.Infrastructure;

namespace SoloEats.Api;

public static class AdminEndpoints
{
    public static void MapAdminEndpoints(this WebApplication app)
    {
        var admin = app.MapGroup("/api/admin").RequireAuthorization().RequireAdmin();
        admin.MapGet("/queue/unresolved", UnresolvedListAsync);
        admin.MapPost("/queue/unresolved/{id:int}/map", MapAsync);
        admin.MapPost("/queue/unresolved/{id:int}/create", CreateCanonicalAsync);
        admin.MapPost("/queue/unresolved/{id:int}/dismiss", DismissAsync);
        admin.MapGet("/queue/rejections", RejectionsAsync);
    }

    private static async Task<IResult> UnresolvedListAsync(
        int page,
        SoloEatsDbContext db)
    {
        var pageSize = 50;
        var items = await db.UnresolvedIngredientNames.AsNoTracking()
            .Where(u => !u.Dismissed)
            .OrderByDescending(u => u.HitCount)
            .ThenByDescending(u => u.LastSeenUtc)
            .Skip(Math.Max(0, page) * pageSize)
            .Take(pageSize)
            .Select(u => new UnresolvedNameResponse(
                u.Id, u.NormalizedName, u.ExampleRaw, u.HitCount, u.LastSeenUtc))
            .ToListAsync();
        return Results.Ok(items);
    }

    /// <summary>Maps a queued name onto an existing canonical ingredient (adds an alias).</summary>
    private static async Task<IResult> MapAsync(
        int id,
        MapUnresolvedRequest request,
        SoloEatsDbContext db,
        IAliasIndexInvalidator invalidator)
    {
        var row = await db.UnresolvedIngredientNames.FirstOrDefaultAsync(u => u.Id == id && !u.Dismissed);
        if (row is null) return Results.NotFound();

        var target = await db.Ingredients.FirstOrDefaultAsync(i => i.Id == request.IngredientId);
        if (target is null)
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["ingredientId"] = ["Unknown canonical ingredient."] });

        var alias = row.NormalizedName;
        var exists = await db.IngredientAliases.AnyAsync(a => a.Normalized == alias);
        if (!exists)
        {
            db.IngredientAliases.Add(new IngredientAlias { Normalized = alias, IngredientId = target.Id });
            await db.SaveChangesAsync();
            invalidator.Invalidate();
        }

        row.Dismissed = true; // resolved: leave the queue
        await db.SaveChangesAsync();
        return Results.Ok(new MapResult(row.Id, target.CanonicalName));
    }

    /// <summary>Promotes a queued name to a brand-new canonical ingredient.</summary>
    private static async Task<IResult> CreateCanonicalAsync(
        int id,
        CreateCanonicalRequest request,
        SoloEatsDbContext db,
        IAliasIndexInvalidator invalidator)
    {
        var row = await db.UnresolvedIngredientNames.FirstOrDefaultAsync(u => u.Id == id && !u.Dismissed);
        if (row is null) return Results.NotFound();

        if (!Enum.TryParse<IngredientCategory>(request.Category, ignoreCase: true, out var category))
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["category"] = ["Unknown category."] });

        var displayName = string.IsNullOrWhiteSpace(request.DisplayName)
            ? Prettify(row.NormalizedName)
            : request.DisplayName.Trim();

        var ingredient = new Ingredient
        {
            CanonicalName = displayName,
            Category = category,
        };
        db.Ingredients.Add(ingredient);
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            return Results.Json(new { error = "duplicate", message = "A canonical ingredient with that name already exists." }, statusCode: 409);
        }

        db.IngredientAliases.Add(new IngredientAlias
        {
            Normalized = row.NormalizedName,
            IngredientId = ingredient.Id,
        });
        row.Dismissed = true;
        await db.SaveChangesAsync();
        invalidator.Invalidate();
        return Results.Ok(new MapResult(row.Id, ingredient.CanonicalName));
    }

    private static async Task<IResult> DismissAsync(int id, SoloEatsDbContext db)
    {
        var row = await db.UnresolvedIngredientNames.FirstOrDefaultAsync(u => u.Id == id && !u.Dismissed);
        if (row is null) return Results.NotFound();
        row.Dismissed = true;
        await db.SaveChangesAsync();
        return Results.NoContent();
    }

    /// <summary>Discovery rejections grouped by reason prefix with sample URLs.</summary>
    private static async Task<IResult> RejectionsAsync(
        int page,
        SoloEatsDbContext db)
    {
        var pageSize = 20;
        var recent = await db.DiscoveryRejections.AsNoTracking()
            .OrderByDescending(r => r.CreatedAtUtc)
            .ToListAsync();

        var groups = recent
            .GroupBy(r => r.Reason.Length <= 60 ? r.Reason : r.Reason[..60])
            .OrderByDescending(g => g.Count())
            .ToList();

        var response = groups
            .Skip(Math.Max(0, page) * pageSize)
            .Take(pageSize)
            .Select(g => new RejectionGroupResponse(
                g.Key,
                g.Count(),
                g.Select(r => r.SourceUrl).Distinct().Take(5).ToList()))
            .ToList();

        return Results.Ok(new { total = groups.Count, groups = response });
    }

    private static string Prettify(string normalized) =>
        System.Globalization.CultureInfo.InvariantCulture.TextInfo.ToTitleCase(normalized.Replace('-', ' '));
}

/// <summary>Admin gate: user id must appear in the configured Admin:UserIds list.</summary>
public sealed class RequireAdminFilter : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var config = context.HttpContext.RequestServices.GetRequiredService<IConfiguration>();
        var allowed = (config["Admin:UserIds"] ?? "")
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToHashSet(StringComparer.Ordinal);

        var userId = context.HttpContext.RequestServices.GetRequiredService<IUserContext>().UserId;
        if (userId is null || !allowed.Contains(userId))
            return Results.StatusCode(StatusCodes.Status403Forbidden);

        return await next(context);
    }
}

public static class RequireAdminExtensions
{
    public static RouteHandlerBuilder RequireAdmin(this RouteHandlerBuilder builder) =>
        builder.AddEndpointFilter<RequireAdminFilter>();

    public static RouteGroupBuilder RequireAdmin(this RouteGroupBuilder builder) =>
        builder.AddEndpointFilter<RequireAdminFilter>();
}

public sealed record MapUnresolvedRequest(int IngredientId);
public sealed record CreateCanonicalRequest(string Category, string? DisplayName);
public sealed record MapResult(int QueueId, string CanonicalName);
public sealed record UnresolvedNameResponse(int Id, string NormalizedName, string? ExampleRaw, int HitCount, DateTimeOffset LastSeenUtc);
public sealed record RejectionGroupResponse(string ReasonPrefix, int Count, IReadOnlyList<string> SampleUrls);
