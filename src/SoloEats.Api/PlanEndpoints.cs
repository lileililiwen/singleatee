using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SoloEats.Domain;
using SoloEats.Infrastructure;
using SoloEats.Planner;

namespace SoloEats.Api;

public static class PlanEndpoints
{
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);

    public static void MapPlanEndpoints(this WebApplication app)
    {
        var plans = app.MapGroup("/api/plans").RequireAuthorization().RequireDietProfile();

        plans.MapPost("/generate", GenerateAsync);
        plans.MapGet("/", ListAsync);
        plans.MapGet("/{id:int}", GetAsync);
        plans.MapPost("/{id:int}/regenerate", RegenerateAsync);
        plans.MapPost("/{id:int}/swap", SwapAsync);
        plans.MapPost("/{id:int}/mark-cooked", MarkCookedAsync);
        plans.MapGet("/{id:int}/shopping-list", ShoppingListAsync);
        plans.MapGet("/{id:int}/shopping-list.pdf", PdfExportAsync).RequirePro();
        plans.MapGet("/archived", ArchivedAsync).RequirePro();
        plans.MapGet("/{id:int}/nutrition", AdvancedNutritionAsync).RequirePro();
        plans.MapGet("/{id:int}/snack-options", SnackOptionsAsync);
        plans.MapPost("/{id:int}/snacks", AddSnackAsync);
        plans.MapPost("/{id:int}/sides/suggestions", SideSuggestionsAsync);
        plans.MapPost("/{id:int}/sides", AddSideAsync);
    }

    private static async Task<IResult> GenerateAsync(
        GeneratePlanRequest request,
        IUserContext userContext,
        PlanGenerator generator,
        SoloEatsDbContext db)
    {
        try
        {
            var plan = await generator.GenerateAsync(
                userContext.UserId!,
                request.StartDate ?? DateOnly.FromDateTime(DateTime.UtcNow),
                request.Days);
            return Results.Ok(await ToPlanResponse(db, plan));
        }
        catch (InvalidOperationException e) when (e.Message.Contains("profile", StringComparison.OrdinalIgnoreCase))
        {
            return Results.Json(new { error = "setup_required", messageKey = "error.setup_required", message = e.Message }, statusCode: 409);
        }
        catch (InvalidOperationException e)
        {
            return Results.Json(new { error = "no_candidates", messageKey = "error.no_candidates", message = e.Message }, statusCode: 422);
        }
    }

    private static async Task<IResult> ListAsync(IUserContext userContext, SoloEatsDbContext db)
    {
        var plans = await db.MealPlans.AsNoTracking()
            .Where(p => p.UserId == userContext.UserId && p.IsActive)
            .OrderByDescending(p => p.CreatedAtUtc)
            .Select(p => new PlanSummaryResponse(p.Id, p.StartDate, p.Days, p.Revision, p.Mode))
            .ToListAsync();
        return Results.Ok(plans);
    }

    private static async Task<IResult> GetAsync(int id, IUserContext userContext, SoloEatsDbContext db)
    {
        var plan = await LoadPlanAsync(db, id, userContext.UserId!);
        return plan is null ? Results.NotFound() : Results.Ok(await ToPlanResponse(db, plan));
    }

    private static async Task<IResult> RegenerateAsync(
        int id,
        IUserContext userContext,
        PlanGenerator generator,
        SoloEatsDbContext db)
    {
        var existing = await LoadPlanAsync(db, id, userContext.UserId!);
        if (existing is null) return Results.NotFound();

        var plan = await generator.GenerateAsync(userContext.UserId!, existing.StartDate, existing.Days);
        return Results.Ok(await ToPlanResponse(db, plan));
    }

    private static async Task<IResult> SwapAsync(
        int id,
        SwapMealRequest request,
        IUserContext userContext,
        PlanService planService,
        SoloEatsDbContext db)
    {
        var meal = await planService.SwapMealAsync(userContext.UserId!, id, request.PlannedMealId);
        if (meal is null) return Results.NotFound();

        var plan = await LoadPlanAsync(db, id, userContext.UserId!);
        return Results.Ok(await ToPlanResponse(db, plan!));
    }

    private static async Task<IResult> MarkCookedAsync(
        int id,
        SwapMealRequest request,
        IUserContext userContext,
        PlanService planService)
    {
        var result = await planService.MarkCookedAsync(userContext.UserId!, id, request.PlannedMealId);
        return Results.Ok(new MarkCookedResponse(result.Consumed, result.Shortfall));
    }

    private static async Task<IResult> ShoppingListAsync(int id, IUserContext userContext, SoloEatsDbContext db)
    {
        var plan = await LoadPlanAsync(db, id, userContext.UserId!);
        if (plan?.ShoppingListJson is null) return Results.NotFound();
        return Results.Content(plan.ShoppingListJson, "application/json");
    }

    /// <summary>Print-ready shopping list (browser Save-as-PDF). Pro only.</summary>
    private static async Task<IResult> PdfExportAsync(int id, IUserContext userContext, SoloEatsDbContext db)
    {
        var plan = await LoadPlanAsync(db, id, userContext.UserId!);
        if (plan?.ShoppingListJson is null) return Results.NotFound();

        var sections = JsonSerializer.Deserialize<List<ShoppingListSection>>(plan.ShoppingListJson, JsonOpts) ?? [];
        var rows = string.Join("", sections.Select(s =>
            $"<h2>{s.Aisle}</h2><ul>" +
            string.Join("", s.Items.Select(i => $"<li>{i.CanonicalName} — buy {i.GramsToBuy:0.#} g</li>")) +
            "</ul>"));

        return Results.Content(
            "<!DOCTYPE html><html><head><title>SoloEats shopping list</title>" +
            "<style>body{font-family:system-ui;max-width:640px;margin:2rem auto}h2{border-bottom:1px solid #ccc}</style>" +
            "</head><body><h1>Shopping list</h1>" + rows + "</body></html>",
            "text/html");
    }

    /// <summary>Past plan revisions. Pro only.</summary>
    private static async Task<IResult> ArchivedAsync(IUserContext userContext, SoloEatsDbContext db)
    {
        var archived = await db.MealPlans.AsNoTracking()
            .Where(p => p.UserId == userContext.UserId && !p.IsActive)
            .OrderByDescending(p => p.CreatedAtUtc)
            .Select(p => new PlanSummaryResponse(p.Id, p.StartDate, p.Days, p.Revision, p.Mode))
            .ToListAsync();
        return Results.Ok(archived);
    }

    /// <summary>Extended per-meal macro split with energy shares. Pro only.</summary>
    private static async Task<IResult> AdvancedNutritionAsync(int id, IUserContext userContext, SoloEatsDbContext db)
    {
        var plan = await LoadPlanAsync(db, id, userContext.UserId!);
        if (plan is null) return Results.NotFound();

        var recipeIds = plan.Meals.Select(m => m.RecipeId).Distinct().ToList();
        var recipes = await db.Recipes.AsNoTracking()
            .Include(r => r.Ingredients).ThenInclude(i => i.Ingredient)
            .Where(r => recipeIds.Contains(r.Id))
            .ToDictionaryAsync(r => r.Id);

        var analysis = plan.Meals.OrderBy(m => m.DayIndex).ThenBy(m => m.Type)
            .Select(m =>
            {
                var recipe = recipes[m.RecipeId];
                double kcal = 0, p = 0, c = 0, f = 0;
                foreach (var ri in recipe.Ingredients)
                {
                    if (ri.Ingredient?.KcalPer100g is null || ri.Grams is null) continue;
                    var factor = ri.Grams.Value / 100.0;
                    kcal += ri.Ingredient.KcalPer100g.Value * factor;
                    p += (ri.Ingredient.ProteinPer100g ?? 0) * factor;
                    c += (ri.Ingredient.CarbsPer100g ?? 0) * factor;
                    f += (ri.Ingredient.FatPer100g ?? 0) * factor;
                }
                var total = Math.Max(kcal, 1);
                return new AdvancedMealNutritionResponse(
                    m.DayIndex, m.Type.ToString(), recipe.Title, Math.Round(kcal),
                    Math.Round(100 * p * 4 / total, 1), Math.Round(100 * c * 4 / total, 1), Math.Round(100 * f * 9 / total, 1));
            }).ToList();

        return Results.Ok(analysis);
    }

    /// <summary>Lists diet-compliant snack candidates for the user's current plan context.</summary>
    private static async Task<IResult> SnackOptionsAsync(
        int id, MealType slot, IUserContext userContext,
        SoloEatsDbContext db, SoloEats.Planner.SnackCandidateService snacks)
    {
        var plan = await LoadPlanAsync(db, id, userContext.UserId!);
        if (plan is null) return Results.NotFound();
        var cands = await snacks.GetSnackCandidatesAsync(userContext.UserId!, slot, remainingDailyKcal: 2000);
        return Results.Ok(cands.Select(c => new SnackOptionResponse(
            c.Title, c.Names.Zip(c.Grams, (n, g) => new SnackItemResponse(n, g)).ToList(), c.Kcal)));
    }

    /// <summary>Adds a chosen snack as a new planned meal (persisted as a real Recipe).</summary>
    private static async Task<IResult> AddSnackAsync(
        int id, AddSnackRequest request, IUserContext userContext,
        SoloEatsDbContext db, SoloEats.Planner.SnackCandidateService snacks)
    {
        var plan = await LoadPlanAsync(db, id, userContext.UserId!);
        if (plan is null) return Results.NotFound();
        var candidate = new SoloEats.Planner.SnackCandidate(
            request.Title, request.Names, request.Grams, request.Kcal);
        var recipeId = await snacks.PersistSnackAsync(userContext.UserId!, candidate);
        plan.Meals.Add(new PlannedMeal
        {
            DayIndex = request.DayIndex, Type = request.Slot, RecipeId = recipeId,
        });
        await db.SaveChangesAsync();
        return Results.Created($"/api/plans/{plan.Id}/meals/{recipeId}", new SnackAddResponse(recipeId));
    }

    /// <summary>Returns up to 3 side suggestions ranked by reuse of week's other dinners.</summary>
    private static async Task<IResult> SideSuggestionsAsync(
        int id, SideSuggestionRequest request, IUserContext userContext,
        SoloEatsDbContext db, SoloEats.Planner.SideRecommender recommender)
    {
        var plan = await LoadPlanAsync(db, id, userContext.UserId!);
        if (plan is null) return Results.NotFound();
        var dinner = plan.Meals.FirstOrDefault(m => m.Id == request.DinnerMealId && m.Type == MealType.Dinner);
        if (dinner is null) return Results.NotFound();
        var suggestions = await recommender.SuggestForDinnerAsync(userContext.UserId!, dinner.RecipeId);
        return Results.Ok(suggestions.Select(s => new SideSuggestionResponse(
            s.RecipeTitle, s.MatchScore, s.Reason)));
    }

    /// <summary>Adds a single-ingredient side to a dinner; rebuilds shopping list.</summary>
    private static async Task<IResult> AddSideAsync(
        int id, AddSideRequest request, IUserContext userContext,
        SoloEatsDbContext db, SoloEats.Planner.ShoppingListBuilder shoppingList)
    {
        var plan = await LoadPlanAsync(db, id, userContext.UserId!);
        if (plan is null) return Results.NotFound();
        var dinner = plan.Meals.FirstOrDefault(m => m.Id == request.DinnerMealId && m.Type == MealType.Dinner);
        if (dinner is null) return Results.NotFound();

        var ingredient = await db.Ingredients.FirstOrDefaultAsync(i => i.CanonicalName == request.IngredientName);
        if (ingredient is null) return Results.NotFound();

        var url = $"manual://side/{Guid.NewGuid():N}";
        var recipe = new Recipe
        {
            UserId = userContext.UserId!, SourceUrl = url,
            Title = $"Side: {ingredient.CanonicalName}",
            PrepMinutes = 5, CookMinutes = 0, OriginalServings = 1,
            Steps = ["Prepare and serve alongside the main dish."],
            Verdict = VerdictType.Compliant, RuleSetVersion = plan.RuleSetVersion,
        };
        recipe.Ingredients.Add(new RecipeIngredient
        {
            Name = ingredient.CanonicalName, RawQuantity = $"{request.Grams:0.#} g",
            Grams = request.Grams, IngredientId = ingredient.Id, Category = ingredient.Category,
        });
        db.Recipes.Add(recipe);
        plan.Meals.Add(new PlannedMeal
        {
            DayIndex = dinner.DayIndex, Type = MealType.Side, RecipeId = recipe.Id,
        });
        await db.SaveChangesAsync();

        var sections = await shoppingList.BuildAsync(userContext.UserId!,
            plan.Meals.Select(m => m.RecipeId).Distinct().ToList());
        plan.ShoppingListJson = System.Text.Json.JsonSerializer.Serialize(sections, JsonOpts);
        await db.SaveChangesAsync();
        return Results.Ok(new { recipeId = recipe.Id });
    }

    private static async Task<MealPlan?> LoadPlanAsync(SoloEatsDbContext db, int id, string userId) =>
        await db.MealPlans
            .Include(p => p.Meals)
            .FirstOrDefaultAsync(p => p.Id == id && p.UserId == userId && p.IsActive);

    private static async Task<PlanResponse> ToPlanResponse(SoloEatsDbContext db, MealPlan plan)
    {
        var recipeIds = plan.Meals.Select(m => m.RecipeId).Distinct().ToList();
        var recipes = await db.Recipes.AsNoTracking()
            .Include(r => r.Ingredients).ThenInclude(i => i.Ingredient)
            .Where(r => recipeIds.Contains(r.Id))
            .ToDictionaryAsync(r => r.Id);

        var meals = plan.Meals
            .OrderBy(m => m.DayIndex).ThenBy(m => m.Type)
            .Select(m =>
            {
                var recipe = recipes[m.RecipeId];
                double kcal = 0, p = 0, c = 0, f = 0;
                foreach (var ri in recipe.Ingredients)
                {
                    if (ri.Ingredient?.KcalPer100g is null || ri.Grams is null) continue;
                    var factor = ri.Grams.Value / 100.0;
                    kcal += ri.Ingredient.KcalPer100g.Value * factor;
                    p += (ri.Ingredient.ProteinPer100g ?? 0) * factor;
                    c += (ri.Ingredient.CarbsPer100g ?? 0) * factor;
                    f += (ri.Ingredient.FatPer100g ?? 0) * factor;
                }
                return new PlannedMealResponse(
                    m.Id, m.DayIndex, m.Type.ToString(), recipe.Id, recipe.Title,
                    recipe.Verdict.ToString(),
                    Math.Round(kcal), Math.Round(p), Math.Round(c), Math.Round(f));
            }).ToList();

        var sections = plan.ShoppingListJson is null
            ? []
            : JsonSerializer.Deserialize<List<ShoppingListSection>>(plan.ShoppingListJson, JsonOpts) ?? [];

        var dailyMacros = meals
            .GroupBy(m => m.DayIndex)
            .OrderBy(g => g.Key)
            .Select(g => new DailyMacroResponse(
                g.Key,
                g.Sum(m => m.Kcal),
                g.Sum(m => m.ProteinGrams),
                g.Sum(m => m.CarbsGrams),
                g.Sum(m => m.FatGrams)))
            .ToList();

        return new PlanResponse(
            plan.Id, plan.StartDate, plan.Days, plan.Revision, plan.Mode.ToString(),
            meals, dailyMacros,
            sections.Select(s => new ShoppingListSectionResponse(s.Aisle,
                s.Items.Select(i => new ShoppingListItemResponse(i.CanonicalName, i.GramsNeeded, i.GramsToBuy)).ToList())).ToList());
    }
}

public sealed record GeneratePlanRequest(DateOnly? StartDate, int? Days);
public sealed record SwapMealRequest(int PlannedMealId);
public sealed record AddSnackRequest(int DayIndex, MealType Slot, string Title, IReadOnlyList<string> Names, IReadOnlyList<double> Grams, double Kcal);
public sealed record SnackAddResponse(int RecipeId);
public sealed record SnackItemResponse(string Name, double Grams);
public sealed record SnackOptionResponse(string Title, IReadOnlyList<SnackItemResponse> Items, double Kcal);
public sealed record SideSuggestionRequest(int DinnerMealId);
public sealed record SideSuggestionResponse(string RecipeTitle, double MatchScore, string Reason);
public sealed record AddSideRequest(int DinnerMealId, string IngredientName, double Grams);
public sealed record MarkCookedResponse(double Consumed, double Shortfall);

public sealed record PlanSummaryResponse(int Id, DateOnly StartDate, int Days, int Revision, DietMode Mode);

public sealed record AdvancedMealNutritionResponse(
    int DayIndex, string Type, string Title, double Kcal,
    double ProteinPct, double CarbsPct, double FatPct);

public sealed record PlannedMealResponse(
    int Id, int DayIndex, string Type, int RecipeId, string Title, string? Verdict,
    double Kcal, double ProteinGrams, double CarbsGrams, double FatGrams);

public sealed record DailyMacroResponse(int DayIndex, double Kcal, double ProteinGrams, double CarbsGrams, double FatGrams);

public sealed record ShoppingListItemResponse(string CanonicalName, double GramsNeeded, double GramsToBuy);
public sealed record ShoppingListSectionResponse(string Aisle, IReadOnlyList<ShoppingListItemResponse> Items);

public sealed record PlanResponse(
    int Id, DateOnly StartDate, int Days, int Revision, string Mode,
    IReadOnlyList<PlannedMealResponse> Meals,
    IReadOnlyList<DailyMacroResponse> DailyMacros,
    IReadOnlyList<ShoppingListSectionResponse> ShoppingList);
