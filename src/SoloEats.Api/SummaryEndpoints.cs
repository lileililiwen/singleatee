using Microsoft.EntityFrameworkCore;
using SoloEats.Domain;
using SoloEats.Infrastructure;

namespace SoloEats.Api;

public static class SummaryEndpoints
{
    public static void MapSummaryEndpoints(this WebApplication app)
    {
        app.MapGet("/api/me/summary", async (
            IUserContext userContext,
            SoloEatsDbContext db,
            IEntitlementService entitlements,
            ISubscriptionLimits limits) =>
        {
            var userId = userContext.UserId!;
            var profile = await db.DietProfiles.AsNoTracking()
                .Include(p => p.BlacklistItems).ThenInclude(b => b.Ingredient)
                .FirstOrDefaultAsync(p => p.UserId == userId);
            var ent = await entitlements.GetAsync(userId);
            var remainingImports = await limits.RemainingImportsAsync(userId);

            var activePlan = await db.MealPlans.AsNoTracking()
                .Where(p => p.UserId == userId && p.IsActive)
                .OrderByDescending(p => p.CreatedAtUtc)
                .Select(p => new { p.Id, p.StartDate, p.Days, p.Revision })
                .FirstOrDefaultAsync();

            var recipeCount = await db.Recipes.CountAsync(r => r.UserId == userId);
            var stockCount = await db.StockItems.CountAsync(i => i.UserId == userId && i.Quantity > 0);

            return Results.Ok(new MeSummaryResponse(
                HasProfile: profile is not null,
                DietMode: profile?.Mode.ToString(),
                Preference: profile?.Preference.ToString(),
                DailyCalorieTarget: profile?.DailyCalorieTarget,
                Blacklist: profile?.BlacklistItems.Select(b => b.Ingredient.CanonicalName).ToList() ?? [],
                IsPro: ent.IsPro,
                MaxPlanDays: ent.MaxPlanDays,
                ImportsRemainingToday: remainingImports == int.MaxValue ? null : remainingImports,
                RecipeCount: recipeCount,
                StockItemCount: stockCount,
                ActivePlan: activePlan is null ? null : new ActivePlanInfo(activePlan.Id, activePlan.StartDate, activePlan.Days, activePlan.Revision)));
        }).RequireAuthorization();
    }
}

public sealed record ActivePlanInfo(int Id, DateOnly StartDate, int Days, int Revision);

public sealed record MeSummaryResponse(
    bool HasProfile,
    string? DietMode,
    string? Preference,
    int? DailyCalorieTarget,
    IReadOnlyList<string> Blacklist,
    bool IsPro,
    int MaxPlanDays,
    int? ImportsRemainingToday,
    int RecipeCount,
    int StockItemCount,
    ActivePlanInfo? ActivePlan);
