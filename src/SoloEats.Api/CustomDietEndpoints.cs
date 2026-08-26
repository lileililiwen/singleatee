using Microsoft.EntityFrameworkCore;
using SoloEats.Domain;
using SoloEats.DietEngine;
using SoloEats.Infrastructure;

namespace SoloEats.Api;

public static class CustomDietEndpoints
{
    private const int MaxCustomModesPerUser = 5;

    public static void MapCustomDietEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/diets/custom").RequireAuthorization().RequireDietProfile();
        group.MapGet("/", ListAsync);
        group.MapPost("/", CreateAsync).RequirePro();
        group.MapGet("/{id:int}", GetAsync);
        group.MapDelete("/{id:int}", DeleteAsync);
        group.MapPost("/{id:int}/rules", AddRuleAsync).RequirePro();
        group.MapDelete("/{id:int}/rules/{ruleId:int}", DeleteRuleAsync).RequirePro();
        group.MapPost("/{id:int}/activate", ActivateAsync).RequirePro();
    }

    private static async Task<IResult> ListAsync(IUserContext userContext, SoloEatsDbContext db)
    {
        var items = await db.CustomDietModes.AsNoTracking()
            .Where(m => m.UserId == userContext.UserId)
            .OrderBy(m => m.CreatedAtUtc)
            .Select(m => new CustomDietModeSummaryResponse(
                m.Id, m.Name, m.Version, m.Rules.Count, m.UpdatedAtUtc, m.IsActive))
            .ToListAsync();
        return Results.Ok(items);
    }

    private static async Task<IResult> GetAsync(int id, IUserContext userContext, SoloEatsDbContext db)
    {
        var mode = await LoadAsync(id, userContext.UserId!, db);
        return mode is null ? Results.NotFound() : Results.Ok(ToDetail(mode));
    }

    private static async Task<IResult> CreateAsync(
        CreateCustomModeRequest request,
        IUserContext userContext,
        SoloEatsDbContext db)
    {
        if (string.IsNullOrWhiteSpace(request.Name) || request.Name.Length > 40)
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["name"] = ["Name is required (≤40 chars)."] });
        if (await db.CustomDietModes.CountAsync(m => m.UserId == userContext.UserId) >= MaxCustomModesPerUser)
            return Results.Json(new { error = "quota_exceeded", messageKey = "error.quota_exceeded", message = $"Free and Pro accounts may hold up to {MaxCustomModesPerUser} custom modes." }, statusCode: 409);

        var exists = await db.CustomDietModes.AnyAsync(m => m.UserId == userContext.UserId && m.Name == request.Name.Trim());
        if (exists)
            return Results.Json(new { error = "duplicate", message = "You already have a mode with that name." }, statusCode: 409);

        var mode = new CustomDietMode { UserId = userContext.UserId!, Name = request.Name.Trim() };
        db.CustomDietModes.Add(mode);
        await db.SaveChangesAsync();
        return Results.Created($"/api/diets/custom/{mode.Id}", ToDetail(mode));
    }

    private static async Task<IResult> AddRuleAsync(
        int id,
        AddCustomRuleRequest request,
        IUserContext userContext,
        SoloEatsDbContext db,
        IIngredientResolver resolver)
    {
        var mode = await LoadAsync(id, userContext.UserId!, db);
        if (mode is null) return Results.NotFound();

        if (!Enum.TryParse<RuleKind>(request.Kind, ignoreCase: true, out var kind))
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["kind"] = ["Unknown rule kind."] });

        int? ingredientId = null;
        IngredientCategory? category = null;
        if (request.IngredientName is { Length: > 0 } ingredientName)
        {
            var res = resolver.Resolve(ingredientName);
            if (res.Unresolved)
                return Results.Json(new { error = "unknown_ingredient", message = $"Could not resolve '{ingredientName}'." }, statusCode: 422);
            ingredientId = res.IngredientId;
        }
        else if (request.Category is { Length: > 0 } categoryName)
        {
            if (!Enum.TryParse<IngredientCategory>(categoryName, ignoreCase: true, out var cat))
                return Results.ValidationProblem(new Dictionary<string, string[]> { ["category"] = ["Unknown category."] });
            category = cat;
        }
        else
        {
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["ingredientName|category"] = ["Specify ingredientName or category."] });
        }

        if (kind == RuleKind.Limit && (!request.ThresholdGrams.HasValue || request.ThresholdGrams <= 0))
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["thresholdGrams"] = ["Limit rules require a positive thresholdGrams."] });

        // Contradiction guard: same target cannot be in both lists.
        if (ingredientId is { } iid)
        {
            var duplicate = mode.Rules.Any(r =>
                r.IngredientId == iid &&
                ((kind == RuleKind.Blacklist && r.Kind == RuleKind.Whitelist) ||
                 (kind == RuleKind.Whitelist && r.Kind == RuleKind.Blacklist)));
            if (duplicate)
                return Results.Json(new { error = "contradiction", message = "This ingredient is already on the opposite list." }, statusCode: 409);
        }

        // Snapshot prior version for provenance.
        db.CustomDietModeVersions.Add(new CustomDietModeVersion
        {
            ModeId = mode.Id,
            Version = mode.Version,
            RulesJson = System.Text.Json.JsonSerializer.Serialize(mode.Rules),
        });

        var rule = new CustomDietRule
        {
            ModeId = mode.Id,
            Kind = kind,
            IngredientId = ingredientId,
            Category = category,
            ThresholdGrams = request.ThresholdGrams,
            Reason = request.Reason ?? "",
        };
        mode.Rules.Add(rule);
        mode.Version = BumpVersion(mode.Version);
        mode.UpdatedAtUtc = DateTimeOffset.UtcNow;

        await db.SaveChangesAsync();
        return Results.Created($"/api/diets/custom/{mode.Id}/rules/{rule.Id}", new CustomRuleResponse(
            rule.Id, rule.Kind.ToString(), rule.IngredientId, rule.Category?.ToString(), rule.ThresholdGrams, rule.Reason));
    }

    private static async Task<IResult> DeleteRuleAsync(int id, int ruleId, IUserContext userContext, SoloEatsDbContext db)
    {
        var mode = await LoadAsync(id, userContext.UserId!, db);
        if (mode is null) return Results.NotFound();
        var rule = mode.Rules.FirstOrDefault(r => r.Id == ruleId);
        if (rule is null) return Results.NotFound();

        db.CustomDietModeVersions.Add(new CustomDietModeVersion
        {
            ModeId = mode.Id, Version = mode.Version,
            RulesJson = System.Text.Json.JsonSerializer.Serialize(mode.Rules),
        });
        mode.Rules.Remove(rule);
        mode.Version = BumpVersion(mode.Version);
        mode.UpdatedAtUtc = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync();
        return Results.NoContent();
    }

    private static async Task<IResult> ActivateAsync(int id, IUserContext userContext, SoloEatsDbContext db, ISubscriptionLimits limits)
    {
        var mode = await LoadAsync(id, userContext.UserId!, db);
        if (mode is null) return Results.NotFound();

        // Switching to/from custom counts toward the pattern-switch limit.
        var decision = await limits.CheckPatternSwitchAsync(userContext.UserId!);
        if (!decision.Allowed)
            return Results.Json(new { error = "upgrade_required", message = decision.Reason }, statusCode: 402);

        var profile = await db.DietProfiles.FirstOrDefaultAsync(p => p.UserId == userContext.UserId);
        if (profile is null) return Results.NotFound();
        profile.CustomModeId = id;
        // Reset switch window so the new activation starts a fresh count.
        profile.PatternSwitchCount = 0;
        profile.SwitchWindowStartUtc = null;
        await db.SaveChangesAsync();
        await limits.RecordPatternSwitchAsync(userContext.UserId!);
        return Results.NoContent();
    }

    private static async Task<IResult> DeleteAsync(int id, IUserContext userContext, SoloEatsDbContext db)
    {
        var mode = await LoadAsync(id, userContext.UserId!, db);
        if (mode is null) return Results.NotFound();
        db.CustomDietModes.Remove(mode);
        await db.DietProfiles
            .Where(p => p.UserId == userContext.UserId && p.CustomModeId == id)
            .ExecuteUpdateAsync(set => set.SetProperty(p => p.CustomModeId, (int?)null));
        return Results.NoContent();
    }

    private static async Task<CustomDietMode?> LoadAsync(int id, string userId, SoloEatsDbContext db) =>
        await db.CustomDietModes
            .Include(m => m.Rules).ThenInclude(r => r.Ingredient)
            .FirstOrDefaultAsync(m => m.Id == id && m.UserId == userId);

    private static CustomDietModeDetailResponse ToDetail(CustomDietMode m) => new(
        m.Id, m.Name, m.Version, m.UpdatedAtUtc,
        m.Rules.Select(r => new CustomRuleResponse(
            r.Id, r.Kind.ToString(), r.IngredientId, r.Category?.ToString(), r.ThresholdGrams, r.Reason)).ToList());

    /// <summary>1.0.0 -> 1.0.1 (or 1.1.0 for bigger edits — bumped on every mutation).</summary>
    private static string BumpVersion(string v)
    {
        var tokens = v.Split('.');
        if (tokens.Length == 3 && int.TryParse(tokens[2], out var patch))
            return $"{tokens[0]}.{tokens[1]}.{patch + 1}";
        return $"{v}.1";
    }
}

public sealed record CreateCustomModeRequest(string Name);
public sealed record AddCustomRuleRequest(
    string Kind,
    string? IngredientName,
    string? Category,
    double? ThresholdGrams,
    string? Reason);

public sealed record CustomDietModeSummaryResponse(int Id, string Name, string Version, int RuleCount, DateTimeOffset UpdatedAtUtc, bool IsActive);
public sealed record CustomRuleResponse(int Id, string Kind, int? IngredientId, string? Category, double? ThresholdGrams, string Reason);
public sealed record CustomDietModeDetailResponse(int Id, string Name, string Version, DateTimeOffset UpdatedAtUtc, IReadOnlyList<CustomRuleResponse> Rules);