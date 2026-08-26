using Microsoft.EntityFrameworkCore;
using SoloEats.Domain;
using SoloEats.DietEngine;
using SoloEats.DietEngine;
using SoloEats.Importer;
using SoloEats.Importer.Conversions;
using SoloEats.Infrastructure;

namespace SoloEats.Api;

public static class RecipeEndpoints
{
    public static void MapRecipeEndpoints(this WebApplication app)
    {
        var recipes = app.MapGroup("/api/recipes").RequireAuthorization().RequireDietProfile();
        var imports = app.MapGroup("/api/imports").RequireAuthorization();

        imports.MapPost("/", ImportFromUrlAsync);
        imports.MapPost("/text", ImportFromTextAsync);
        imports.MapGet("/{id:guid}", GetImportStatusAsync);

        recipes.MapGet("/", ListRecipesAsync);
        recipes.MapGet("/{id:int}", GetRecipeAsync);
        recipes.MapGet("/{id:int}/servings", GetServingsAsync);
        recipes.MapDelete("/{id:int}", DeleteRecipeAsync);
        recipes.MapGet("/{id:int}/substitutions", GetSubstitutionsAsync).RequirePro();
        recipes.MapPost("/{id:int}/substitute", ApplySubstituteAsync);
    }

    private static async Task<IResult> ImportFromUrlAsync(
        ImportUrlRequest request,
        IUserContext userContext,
        SoloEatsDbContext db,
        IImportJobQueue queue,
        ISubscriptionLimits limits)
    {
        if (!Uri.TryCreate(request.Url, UriKind.Absolute, out var uri)
            || uri.Scheme is not ("http" or "https"))
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["url"] = ["A valid http(s) URL is required."] });

        // Server-side enforcement BEFORE any expensive work (fetch/LLM).
        var remaining = await limits.RemainingImportsAsync(userContext.UserId!);
        if (remaining <= 0)
            return Results.Json(UpgradeRequiredResponse.ForImports(), statusCode: 402);

        var job = new ImportJob { UserId = userContext.UserId!, SourceUrl = request.Url.Trim() };
        db.ImportJobs.Add(job);
        await db.SaveChangesAsync();

        await limits.RecordImportAsync(userContext.UserId!);
        await queue.EnqueueAsync(job.Id);
        return Results.Accepted($"/api/imports/{job.Id}", new ImportJobResponse(job.Id, job.Status, null, null));
    }

    private static async Task<IResult> ImportFromTextAsync(
        ImportTextRequest request,
        IUserContext userContext,
        SoloEatsDbContext db,
        RecipeImportPipeline pipeline)
    {
        if (string.IsNullOrWhiteSpace(request.Text))
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["text"] = ["Paste the recipe text."] });

        var job = new ImportJob { UserId = userContext.UserId!, SourceUrl = $"manual://{Guid.NewGuid():N}" };
        db.ImportJobs.Add(job);
        await db.SaveChangesAsync();

        await pipeline.RunTextImportAsync(job.Id, request.Text);
        return Results.Ok(BuildJobResponse(job));
    }

    private static async Task<IResult> GetImportStatusAsync(
        Guid id,
        IUserContext userContext,
        SoloEatsDbContext db)
    {
        var job = await db.ImportJobs.AsNoTracking()
            .FirstOrDefaultAsync(j => j.Id == id && j.UserId == userContext.UserId);
        return job is null ? Results.NotFound() : Results.Ok(BuildJobResponse(job));
    }

    private static ImportJobResponse BuildJobResponse(ImportJob job) =>
        new(job.Id, job.Status, job.Error, job.RecipeId);

    private static async Task<IResult> ListRecipesAsync(
        IUserContext userContext,
        SoloEatsDbContext db)
    {
        var recipes = await db.Recipes.AsNoTracking()
            .Where(r => r.UserId == userContext.UserId)
            .OrderByDescending(r => r.CreatedAtUtc)
            .Select(r => new RecipeSummaryResponse(r.Id, r.Title, r.SourceUrl, r.OriginalServings, r.Verdict))
            .ToListAsync();
        return Results.Ok(recipes);
    }

    private static async Task<IResult> GetRecipeAsync(
        int id,
        IUserContext userContext,
        SoloEatsDbContext db)
    {
        var recipe = await LoadRecipeAsync(db, id, userContext.UserId!);
        return recipe is null ? Results.NotFound() : Results.Ok(ToResponse(recipe));
    }

    private static async Task<IResult> GetServingsAsync(
        int id,
        int? n,
        IUserContext userContext,
        SoloEatsDbContext db,
        IIngredientResolver resolver,
        UnitConversionService conversions,
        ServingScaler scaler)
    {
        var target = n ?? 1;
        if (target is < 1 or > 4)
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["n"] = ["Servings must be between 1 and 4."] });

        var recipe = await LoadRecipeAsync(db, id, userContext.UserId!);
        if (recipe is null) return Results.NotFound();

        var items = new List<ScaledIngredientResponse>();
        foreach (var ingredient in recipe.Ingredients.OrderBy(i => i.Id))
        {
            var canonicalName = ingredient.Ingredient?.CanonicalName ?? ingredient.Name;
            var resolution = resolver.Resolve(canonicalName);
            var isCountable = ingredient.Ingredient?.IsCountable ?? false;
            var pieceWeight = isCountable ? conversions.GetPieceWeight(resolution.CanonicalName ?? canonicalName) : null;

            var result = scaler.ScaleIngredient(
                new ScaleIngredientInput(
                    ingredient.Name,
                    resolution.CanonicalName,
                    ingredient.Category ?? resolution.Category,
                    ingredient.Grams,
                    isCountable,
                    pieceWeight),
                Math.Max(1, recipe.OriginalServings),
                target);

            items.Add(new ScaledIngredientResponse(
                ingredient.RawQuantity ?? ingredient.Name,
                result.ScaledGrams,
                result.ToTaste,
                result.Guidance));
        }

        return Results.Ok(new ScaledRecipeResponse(recipe.Id, recipe.Title, recipe.OriginalServings, target, items));
    }

    private static async Task<IResult> DeleteRecipeAsync(
        int id,
        IUserContext userContext,
        SoloEatsDbContext db)
    {
        var recipe = await db.Recipes.FirstOrDefaultAsync(r => r.Id == id && r.UserId == userContext.UserId);
        if (recipe is null) return Results.NotFound();
        db.Recipes.Remove(recipe);
        await db.SaveChangesAsync();
        return Results.NoContent();
    }

    private static async Task<IResult> GetSubstitutionsAsync(
        int id,
        int ingredientId,
        IUserContext userContext,
        SoloEatsDbContext db,
        SubstitutionService substitutions)
    {
        var recipe = await LoadRecipeAsync(db, id, userContext.UserId!);
        var ingredient = recipe?.Ingredients.FirstOrDefault(i => i.Id == ingredientId);
        if (recipe is null || ingredient is null) return Results.NotFound();

        var profile = await db.DietProfiles.AsNoTracking()
            .FirstAsync(p => p.UserId == userContext.UserId);

        var suggestions = await substitutions.SuggestAsync(
            userContext.UserId!, profile.Mode, ingredient.Name, ingredient.Grams);

        return Results.Ok(suggestions.Select(s => new SubstitutionResponse(s.Name, s.IngredientId, s.EquivalentGrams)));
    }

    private static async Task<IResult> ApplySubstituteAsync(
        int id,
        ApplySubstitutionRequest request,
        IUserContext userContext,
        SoloEatsDbContext db,
        IIngredientResolver resolver,
        IDietaryRuleEngine engine)
    {
        var recipe = await db.Recipes
            .Include(r => r.Ingredients)
            .FirstOrDefaultAsync(r => r.Id == id && r.UserId == userContext.UserId);
        var target = recipe?.Ingredients.FirstOrDefault(i => i.Id == request.RecipeIngredientId);
        if (recipe is null || target is null) return Results.NotFound();

        var resolution = resolver.Resolve(request.SubstituteName);
        if (!resolution.Resolved)
            return Results.Json(new { error = "unknown_ingredient", message = $"Could not resolve '{request.SubstituteName}'." }, statusCode: 422);

        // Swap the ingredient in place; keep the original quantity.
        target.Name = resolution.CanonicalName!;
        target.IngredientId = resolution.IngredientId;
        target.Category = resolution.Category;

        // Re-validate the whole recipe after substitution.
        var blacklistIds = await db.ProfileBlacklistItems
            .Where(i => i.UserId == userContext.UserId)
            .Select(i => i.IngredientId)
            .ToListAsync();
        var profile = await db.DietProfiles.AsNoTracking()
            .FirstAsync(p => p.UserId == userContext.UserId);

        var parsed = recipe.Ingredients
            .Select(i => new ParsedIngredient(i.Ingredient?.CanonicalName ?? i.Name, i.Grams ?? 0))
            .ToList();
        var verdict = await engine.EvaluateAsync(profile.Mode, parsed, blacklistIds);

        recipe.Verdict = verdict.Type;
        recipe.RuleSetVersion = verdict.RuleSetVersion;
        recipe.ConflictSummary = verdict.OffendingIngredients
            .Select(o => $"{o.Name} ({o.Grams:0.#} g): {o.Reason}")
            .ToList();

        await db.SaveChangesAsync();
        return Results.Ok(ToResponse(recipe));
    }

    private static async Task<Recipe?> LoadRecipeAsync(SoloEatsDbContext db, int id, string userId) =>
        await db.Recipes.AsNoTracking()
            .Include(r => r.Ingredients)
            .ThenInclude(i => i.Ingredient)
            .FirstOrDefaultAsync(r => r.Id == id && r.UserId == userId);

    internal static RecipeResponse ToResponse(Recipe recipe) =>
        new(
            recipe.Id,
            recipe.Title,
            recipe.SourceUrl,
            recipe.PrepMinutes,
            recipe.CookMinutes,
            recipe.OriginalServings,
            recipe.Steps,
            recipe.Verdict,
            recipe.ConflictSummary,
            recipe.Ingredients.OrderBy(i => i.Id).Select(i => new RecipeIngredientResponse(
                i.Id, i.RawQuantity ?? i.Name, i.Name, i.Grams, i.Category)).ToList());
}

public sealed record ImportUrlRequest(string Url);
public sealed record ImportTextRequest(string Text);
public sealed record ImportJobResponse(Guid Id, ImportStatus Status, string? Error, int? RecipeId);
public sealed record ApplySubstitutionRequest(int RecipeIngredientId, string SubstituteName);
public sealed record SubstitutionResponse(string Name, int IngredientId, double? EquivalentGrams);

public sealed record RecipeSummaryResponse(int Id, string Title, string SourceUrl, int OriginalServings, VerdictType? Verdict);

public sealed record RecipeResponse(
    int Id,
    string Title,
    string SourceUrl,
    int? PrepMinutes,
    int? CookMinutes,
    int OriginalServings,
    IReadOnlyList<string> Steps,
    VerdictType? Verdict,
    IReadOnlyList<string> ConflictSummary,
    IReadOnlyList<RecipeIngredientResponse> Ingredients);

public sealed record RecipeIngredientResponse(
    int Id,
    string RawLine,
    string Name,
    double? Grams,
    IngredientCategory? Category);

public sealed record ScaledIngredientResponse(
    string RawLine,
    double? ScaledGrams,
    bool ToTaste,
    string? Guidance);

public sealed record ScaledRecipeResponse(
    int RecipeId,
    string Title,
    int OriginalServings,
    int TargetServings,
    IReadOnlyList<ScaledIngredientResponse> Ingredients);
