using Microsoft.EntityFrameworkCore;
using SoloEats.Domain;
using SoloEats.DietEngine;
using SoloEats.Infrastructure;
using SoloEats.Infrastructure.Seeding;
using SoloEats.Planner;

namespace SoloEats.Tests;

/// <summary>
/// Generator-level tests over real seed data: hard-constraint property checks,
/// tier horizon, stock-first shopping list netting.
/// </summary>
public class PlanGeneratorTests : IAsyncLifetime
{
    private readonly DbContextOptions<SoloEatsDbContext> _options = new DbContextOptionsBuilder<SoloEatsDbContext>()
        .UseInMemoryDatabase($"planner-{Guid.NewGuid()}")
        .Options;

    private const string UserId = "planner-user";

    public async Task InitializeAsync()
    {
        await using var db = new SoloEatsDbContext(_options);
        await new DietSeeder(db).ApplyAsync();
        db.DietProfiles.Add(new DietProfile { UserId = UserId, Mode = DietMode.Keto, DailyCalorieTarget = 1800 });
        db.Recipes.Add(KetoRecipe("Keto Salmon Plate", ("salmon", 180), ("olive oil", 20), ("spinach", 120)));
        db.Recipes.Add(KetoRecipe("Keto Chicken Bowl", ("chicken breast", 200), ("cheddar cheese", 60), ("broccoli", 100)));
        db.Recipes.Add(KetoRecipe("Keto Egg Scramble", ("eggs", 150), ("butter", 15), ("spinach", 80)));
        db.Recipes.Add(KetoRecipe("Keto Beef Skillet", ("ground beef", 200), ("olive oil", 15), ("kale", 100)));
        db.Recipes.Add(KetoRecipe("Keto Trout & Greens", ("trout", 170), ("olive oil", 18), ("lettuce", 90)));
        db.Recipes.Add(KetoRecipe("Keto Shrimp Pan", ("shrimp", 160), ("butter", 12), ("zucchini", 120)));
        db.Recipes.Add(KetoRecipe("Keto Mackerel Mash", ("mackerel", 150), ("olive oil", 14), ("cauliflower", 80)));
        await db.SaveChangesAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private static Recipe KetoRecipe(string title, params (string Name, double Grams)[] ingredients)
    {
        var recipe = new Recipe
        {
            UserId = UserId,
            SourceUrl = $"https://test/{Guid.NewGuid():N}",
            Title = title,
            PrepMinutes = 10,
            CookMinutes = 15,
            OriginalServings = 1,
            Verdict = VerdictType.Compliant,
            Steps = ["Cook."],
        };
        foreach (var (name, grams) in ingredients)
            recipe.Ingredients.Add(new RecipeIngredient { Name = name, Grams = grams });
        return recipe;
    }

    private PlanGenerator BuildGenerator(int maxPlanDays = 3, UserComplianceEvaluator? evalOverride = null)
    {
        var factory = new SingleDbContextFactory(_options);
        var resolver = new AliasResolver(new EfAliasIndex(factory));
        var composite = new CompositeRuleSetProvider(factory);
        var engine = new DietaryRuleEngine(composite, resolver);
        var evaluator = evalOverride ?? new UserComplianceEvaluator(factory, engine, composite);
        var limits = new StubLimits(maxPlanDays);
        var conversions = new SoloEats.Importer.Conversions.UnitConversionService();
        var packs = new PackSizeCatalog();
        var candidates = new CandidatePoolProvider(factory, evaluator,
            new Microsoft.Extensions.Caching.Memory.MemoryCache(
                Microsoft.Extensions.Options.Options.Create(new Microsoft.Extensions.Caching.Memory.MemoryCacheOptions())));
        var shoppingList = new ShoppingListBuilder(factory, resolver, packs);
        return new PlanGenerator(factory, candidates, limits, packs, shoppingList, evaluator: evaluator);
    }

    [Fact]
    public async Task Generates_plan_within_tier_horizon_with_all_slots_filled()
    {
        var generator = BuildGenerator(maxPlanDays: 3);
        var plan = await generator.GenerateAsync(UserId, DateOnly.FromDateTime(DateTime.UtcNow));

        Assert.Equal(3, plan.Days); // free-tier stub caps at 3 even if 7 requested
        Assert.Equal(9, plan.Meals.Count);
        Assert.All(plan.Meals, m => Assert.True(m.DayIndex >= 0 && m.DayIndex < 3));
    }

    [Fact]
    public async Task Hard_constraints_hold_across_many_generations()
    {
        var generator = BuildGenerator();
        var recipeIds = new[] { 1, 2, 3, 4, 5, 6, 7 };

        for (var iteration = 0; iteration < 5; iteration++)
        {
            var plan = await generator.GenerateAsync(UserId, DateOnly.FromDateTime(DateTime.UtcNow));

            // Every planned recipe exists and was compliant at pool build time.
            Assert.All(plan.Meals, m => Assert.Contains(m.RecipeId, recipeIds));

            // Repeat cap: no recipe more than twice.
            Assert.All(plan.Meals.GroupBy(m => m.RecipeId), g => Assert.True(g.Count() <= PlanScoring.MaxRepeatsPerRecipe));

            // No adjacent-day dinner repetition.
            for (var day = 1; day < plan.Days; day++)
            {
                var todayDinner = plan.Meals.Single(m => m.DayIndex == day && m.Type == MealType.Dinner).RecipeId;
                var yesterdayDinner = plan.Meals.Single(m => m.DayIndex == day - 1 && m.Type == MealType.Dinner).RecipeId;
                Assert.NotEqual(todayDinner, yesterdayDinner);
            }
        }
    }

    [Fact]
    public async Task Shopping_list_nets_against_fridge_stock()
    {
        await using var db = new SoloEatsDbContext(_options);
        var spinachId = await db.Ingredients.Where(i => i.CanonicalName == "spinach").Select(i => i.Id).SingleAsync();
        db.StockItems.Add(new StockItem { UserId = UserId, IngredientId = spinachId, Quantity = 500 }); // plenty of spinach
        await db.SaveChangesAsync();

        var generator = BuildGenerator();
        var plan = await generator.GenerateAsync(UserId, DateOnly.FromDateTime(DateTime.UtcNow));

        var sections = System.Text.Json.JsonSerializer.Deserialize<List<ShoppingListSection>>(plan.ShoppingListJson!)!;
        Assert.NotEmpty(sections);

        // Spinach is fully covered by stock → must not appear on the list.
        Assert.DoesNotContain(sections.SelectMany(s => s.Items), i => i.CanonicalName == "spinach");

        // Every listed item has toBuy >= needed and grouped under a valid aisle.
        Assert.All(sections.SelectMany(s => s.Items), i => Assert.True(i.GramsToBuy >= i.GramsNeeded));
        Assert.All(sections, s => Assert.Contains(s.Aisle, AisleMap.KnownAisles));
    }

    [Fact]
    public async Task Regeneration_creates_new_revision_and_deactivates_old()
    {
        var generator = BuildGenerator();
        var first = await generator.GenerateAsync(UserId, DateOnly.FromDateTime(DateTime.UtcNow));
        var second = await generator.GenerateAsync(UserId, DateOnly.FromDateTime(DateTime.UtcNow));

        Assert.Equal(2, second.Revision);

        await using var db = new SoloEatsDbContext(_options);
        var activeCount = await db.MealPlans.CountAsync(p => p.UserId == UserId && p.IsActive);
        Assert.Equal(1, activeCount);
    }

    private sealed class StubLimits(int maxDays) : ISubscriptionLimits
    {
        public ValueTask<LimitDecision> CheckPatternSwitchAsync(string userId, CancellationToken ct = default) =>
            ValueTask.FromResult(new LimitDecision(true, "ok", 1));
        public Task RecordPatternSwitchAsync(string userId, CancellationToken ct = default) => Task.CompletedTask;
        public ValueTask<int> GetMaxPlanDaysAsync(string userId, CancellationToken ct = default) => ValueTask.FromResult(maxDays);
        public ValueTask<int> RemainingImportsAsync(string userId, CancellationToken ct = default) => ValueTask.FromResult(int.MaxValue);
        public ValueTask RecordImportAsync(string userId, CancellationToken ct = default) => ValueTask.CompletedTask;
    }
}
