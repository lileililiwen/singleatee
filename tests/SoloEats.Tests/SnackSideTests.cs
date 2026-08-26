using Microsoft.EntityFrameworkCore;
using SoloEats.Domain;
using SoloEats.DietEngine;
using SoloEats.Infrastructure;
using SoloEats.Infrastructure.Seeding;
using SoloEats.Planner;

namespace SoloEats.Tests;

/// <summary>
/// SnackCandidateService and SideRecommender coverage: compliance filtering,
/// kcal budget, persist-as-recipe, ranking by ingredient reuse, and API integration.
/// </summary>
public class SnackSideTests : IAsyncLifetime
{
    private readonly DbContextOptions<SoloEatsDbContext> _options = new DbContextOptionsBuilder<SoloEatsDbContext>()
        .UseInMemoryDatabase($"snack-side-{Guid.NewGuid()}")
        .Options;

    private const string KetoUser = "keto-user";
    private const string StandardUser = "standard-user";

    public async Task InitializeAsync()
    {
        await using var db = new SoloEatsDbContext(_options);
        await new DietSeeder(db).ApplyAsync();
        db.DietProfiles.Add(new DietProfile { UserId = KetoUser, Mode = DietMode.Keto });
        db.DietProfiles.Add(new DietProfile { UserId = StandardUser, Mode = DietMode.Standard });
        await db.SaveChangesAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private (SnackCandidateService snacks, SideRecommender sides) Build(string userId)
    {
        var factory = new SingleDbContextFactory(_options);
        var resolver = new AliasResolver(new EfAliasIndex(factory));
        var composite = new CompositeRuleSetProvider(factory);
        var engine = new DietaryRuleEngine(composite, resolver);
        var evaluator = new UserComplianceEvaluator(factory, engine, composite);
        var snacks = new SnackCandidateService(factory, evaluator, resolver);
        var sides = new SideRecommender(factory, evaluator);
        return (snacks, sides);
    }

    // ---- SnackCandidateService ----

    [Fact]
    public async Task Keto_excludes_honey_based_snacks()
    {
        var (snacks, _) = Build(KetoUser);
        var candidates = await snacks.GetSnackCandidatesAsync(KetoUser, MealType.SnackMorning, remainingDailyKcal: 2000);

        Assert.DoesNotContain(candidates, c => c.Title.Contains("honey", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Keto_includes_almonds_walnuts()
    {
        var (snacks, _) = Build(KetoUser);
        var candidates = await snacks.GetSnackCandidatesAsync(KetoUser, MealType.SnackMorning, remainingDailyKcal: 2000);

        Assert.Contains(candidates, c => c.Title == "Almonds");
        Assert.Contains(candidates, c => c.Title == "Walnuts");
    }

    [Fact]
    public async Task Keto_excludes_fruit_heavy_snacks_when_portion_exceeds_limit()
    {
        var (snacks, _) = Build(KetoUser);
        var candidates = await snacks.GetSnackCandidatesAsync(KetoUser, MealType.SnackMorning, remainingDailyKcal: 2000);

        // Apple 150g > 80g fruit limit → excluded; banana 120g > 80g → excluded
        Assert.DoesNotContain(candidates, c => c.Title.Contains("Apple"));
        Assert.DoesNotContain(candidates, c => c.Title.Contains("Banana"));
    }

    [Fact]
    public async Task Keto_includes_low_portion_fruit_snacks()
    {
        var (snacks, _) = Build(KetoUser);
        var candidates = await snacks.GetSnackCandidatesAsync(KetoUser, MealType.SnackAfternoon, remainingDailyKcal: 2000);

        // Greek yogurt (dairy, whitelisted) + blueberries (fruit, 60g < 80g limit)
        Assert.Contains(candidates, c => c.Title == "Greek yogurt + berries");
    }

    [Fact]
    public async Task Keto_includes_dairy_nut_combos()
    {
        var (snacks, _) = Build(KetoUser);
        var candidates = await snacks.GetSnackCandidatesAsync(KetoUser, MealType.SnackMorning, remainingDailyKcal: 2000);

        Assert.Contains(candidates, c => c.Title == "Cheese + almonds");
        Assert.Contains(candidates, c => c.Title == "Mozzarella + walnuts");
        Assert.Contains(candidates, c => c.Title == "Cottage cheese + berries");
        Assert.Contains(candidates, c => c.Title == "Boiled egg + almonds");
    }

    [Fact]
    public async Task Standard_mode_includes_all_snacks()
    {
        var (snacks, _) = Build(StandardUser);
        var candidates = await snacks.GetSnackCandidatesAsync(StandardUser, MealType.SnackMorning, remainingDailyKcal: 5000);

        // Standard has no blacklist rules; all 13 templates should resolve and pass
        Assert.True(candidates.Count >= 10, $"Expected ≥10 snack candidates, got {candidates.Count}");
    }

    [Fact]
    public async Task Respects_kcal_budget()
    {
        var (snacks, _) = Build(KetoUser);
        // Very tight budget: only snacks under ~80 kcal (budget + 80 slack)
        var candidates = await snacks.GetSnackCandidatesAsync(KetoUser, MealType.SnackMorning, remainingDailyKcal: 1);

        // All returned candidates should have kcal ≤ 1 + 80 = 81
        Assert.All(candidates, c => Assert.True(c.Kcal <= 81, $"Snack '{c.Title}' has {c.Kcal} kcal, exceeds budget"));
    }

    [Fact]
    public async Task Returns_empty_for_non_snack_slot()
    {
        var (snacks, _) = Build(KetoUser);
        var candidates = await snacks.GetSnackCandidatesAsync(KetoUser, MealType.Breakfast, remainingDailyKcal: 2000);
        Assert.Empty(candidates);
    }

    [Fact]
    public async Task PersistSnack_creates_recipe_with_ingredients()
    {
        var (snacks, _) = Build(KetoUser);
        var candidate = new SnackCandidate("Almonds", ["almonds"], [30], 174);

        var recipeId = await snacks.PersistSnackAsync(KetoUser, candidate);

        await using var db = new SoloEatsDbContext(_options);
        var recipe = await db.Recipes
            .Include(r => r.Ingredients).ThenInclude(i => i.Ingredient)
            .FirstOrDefaultAsync(r => r.Id == recipeId);

        Assert.NotNull(recipe);
        Assert.Equal("Almonds", recipe!.Title);
        Assert.StartsWith("llm://snack/", recipe.SourceUrl);
        Assert.Equal(VerdictType.Compliant, recipe.Verdict);
        var ingredients = recipe.Ingredients.ToList();
        Assert.Single(ingredients);
        Assert.Equal("almonds", ingredients[0].Ingredient!.CanonicalName);
        Assert.Equal(30, ingredients[0].Grams);
    }

    // ---- SideRecommender ----

    [Fact]
    public async Task Sides_ranked_by_ingredient_reuse()
    {
        // Seed: 3 dinners sharing "olive oil" across recipes, 1 dinner using "butter".
        await using (var db = new SoloEatsDbContext(_options))
        {
            var oliveId = await db.Ingredients.Where(i => i.CanonicalName == "olive oil").Select(i => i.Id).SingleAsync();
            var butterId = await db.Ingredients.Where(i => i.CanonicalName == "butter").Select(i => i.Id).SingleAsync();
            var spinachId = await db.Ingredients.Where(i => i.CanonicalName == "spinach").Select(i => i.Id).SingleAsync();

            db.Recipes.Add(new Recipe
            {
                UserId = KetoUser, SourceUrl = "https://test/d1", Title = "Dinner 1",
                Verdict = VerdictType.Compliant, PrepMinutes = 10, CookMinutes = 15, OriginalServings = 1, Steps = ["Cook."],
                Ingredients = [new() { Name = "olive oil", Grams = 15, IngredientId = oliveId }]
            });
            db.Recipes.Add(new Recipe
            {
                UserId = KetoUser, SourceUrl = "https://test/d2", Title = "Dinner 2",
                Verdict = VerdictType.Compliant, PrepMinutes = 10, CookMinutes = 15, OriginalServings = 1, Steps = ["Cook."],
                Ingredients = [new() { Name = "olive oil", Grams = 18, IngredientId = oliveId }]
            });
            db.Recipes.Add(new Recipe
            {
                UserId = KetoUser, SourceUrl = "https://test/d3", Title = "Dinner 3",
                Verdict = VerdictType.Compliant, PrepMinutes = 10, CookMinutes = 15, OriginalServings = 1, Steps = ["Cook."],
                Ingredients = [
                    new() { Name = "olive oil", Grams = 20, IngredientId = oliveId },
                    new() { Name = "butter", Grams = 10, IngredientId = butterId }
                ]
            });
            // The target dinner: uses spinach, NOT olive oil or butter.
            db.Recipes.Add(new Recipe
            {
                UserId = KetoUser, SourceUrl = "https://test/target", Title = "Target Dinner",
                Verdict = VerdictType.Compliant, PrepMinutes = 10, CookMinutes = 15, OriginalServings = 1, Steps = ["Cook."],
                Ingredients = [new() { Name = "spinach", Grams = 120, IngredientId = spinachId }]
            });

            var plan = new MealPlan
            {
                UserId = KetoUser, StartDate = DateOnly.FromDateTime(DateTime.UtcNow),
                Days = 3, IsActive = true, Mode = DietMode.Keto, RuleSetVersion = "1.0.0"
            };
            db.MealPlans.Add(plan);
            await db.SaveChangesAsync();

            // All 4 recipes are planned dinners.
            var dinnerRecipes = await db.Recipes.Where(r => r.SourceUrl.StartsWith("https://test/")).ToListAsync();
            foreach (var r in dinnerRecipes)
                plan.Meals.Add(new PlannedMeal { DayIndex = 0, Type = MealType.Dinner, RecipeId = r.Id });
            await db.SaveChangesAsync();

            var targetRecipeId = dinnerRecipes.First(r => r.Title == "Target Dinner").Id;
            var (_, sides) = Build(KetoUser);
            var suggestions = await sides.SuggestForDinnerAsync(KetoUser, targetRecipeId);

            Assert.NotEmpty(suggestions);
            // "olive oil" used in 3 other dinners → should rank first
            Assert.Equal("olive oil", suggestions[0].RecipeTitle.Replace("Side: ", ""));
            Assert.True(suggestions[0].MatchScore >= 2);
        }
    }

    [Fact]
    public async Task Sides_exclude_ingredients_already_in_dinner()
    {
        await using (var db = new SoloEatsDbContext(_options))
        {
            var oliveId = await db.Ingredients.Where(i => i.CanonicalName == "olive oil").Select(i => i.Id).SingleAsync();
            var spinachId = await db.Ingredients.Where(i => i.CanonicalName == "spinach").Select(i => i.Id).SingleAsync();

            // Other dinner uses olive oil.
            db.Recipes.Add(new Recipe
            {
                UserId = KetoUser, SourceUrl = "https://test/other", Title = "Other Dinner",
                Verdict = VerdictType.Compliant, PrepMinutes = 10, CookMinutes = 15, OriginalServings = 1, Steps = ["Cook."],
                Ingredients = [new() { Name = "olive oil", Grams = 15, IngredientId = oliveId }]
            });
            // Target dinner ALSO uses olive oil.
            db.Recipes.Add(new Recipe
            {
                UserId = KetoUser, SourceUrl = "https://test/target2", Title = "Target Dinner 2",
                Verdict = VerdictType.Compliant, PrepMinutes = 10, CookMinutes = 15, OriginalServings = 1, Steps = ["Cook."],
                Ingredients = [new() { Name = "olive oil", Grams = 20, IngredientId = oliveId }]
            });

            var plan = new MealPlan
            {
                UserId = KetoUser, StartDate = DateOnly.FromDateTime(DateTime.UtcNow),
                Days = 3, IsActive = true, Mode = DietMode.Keto, RuleSetVersion = "1.0.0"
            };
            db.MealPlans.Add(plan);
            await db.SaveChangesAsync();

            var recipes = await db.Recipes.Where(r => r.SourceUrl.StartsWith("https://test/")).ToListAsync();
            foreach (var r in recipes)
                plan.Meals.Add(new PlannedMeal { DayIndex = 0, Type = MealType.Dinner, RecipeId = r.Id });
            await db.SaveChangesAsync();

            var targetRecipeId = recipes.First(r => r.Title == "Target Dinner 2").Id;
            var (_, sides) = Build(KetoUser);
            var suggestions = await sides.SuggestForDinnerAsync(KetoUser, targetRecipeId);

            // olive oil is in the target dinner → should NOT appear as a side
            Assert.DoesNotContain(suggestions, s => s.RecipeTitle.Contains("olive oil"));
        }
    }

    [Fact]
    public async Task Sides_filters_out_non_compliant_for_keto()
    {
        await using (var db = new SoloEatsDbContext(_options))
        {
            var honeyId = await db.Ingredients.Where(i => i.CanonicalName == "honey").Select(i => i.Id).SingleAsync();
            var almondId = await db.Ingredients.Where(i => i.CanonicalName == "almonds").Select(i => i.Id).SingleAsync();
            var spinachId = await db.Ingredients.Where(i => i.CanonicalName == "spinach").Select(i => i.Id).SingleAsync();

            // Other dinner uses honey and almonds.
            db.Recipes.Add(new Recipe
            {
                UserId = KetoUser, SourceUrl = "https://test/other2", Title = "Other Dinner 2",
                Verdict = VerdictType.Compliant, PrepMinutes = 10, CookMinutes = 15, OriginalServings = 1, Steps = ["Cook."],
                Ingredients = [
                    new() { Name = "honey", Grams = 10, IngredientId = honeyId },
                    new() { Name = "almonds", Grams = 30, IngredientId = almondId }
                ]
            });
            // Target dinner.
            db.Recipes.Add(new Recipe
            {
                UserId = KetoUser, SourceUrl = "https://test/target3", Title = "Target Dinner 3",
                Verdict = VerdictType.Compliant, PrepMinutes = 10, CookMinutes = 15, OriginalServings = 1, Steps = ["Cook."],
                Ingredients = [new() { Name = "spinach", Grams = 120, IngredientId = spinachId }]
            });

            var plan = new MealPlan
            {
                UserId = KetoUser, StartDate = DateOnly.FromDateTime(DateTime.UtcNow),
                Days = 3, IsActive = true, Mode = DietMode.Keto, RuleSetVersion = "1.0.0"
            };
            db.MealPlans.Add(plan);
            await db.SaveChangesAsync();

            var recipes = await db.Recipes.Where(r => r.SourceUrl.StartsWith("https://test/")).ToListAsync();
            foreach (var r in recipes)
                plan.Meals.Add(new PlannedMeal { DayIndex = 0, Type = MealType.Dinner, RecipeId = r.Id });
            await db.SaveChangesAsync();

            var targetRecipeId = recipes.First(r => r.Title == "Target Dinner 3").Id;
            var (_, sides) = Build(KetoUser);
            var suggestions = await sides.SuggestForDinnerAsync(KetoUser, targetRecipeId);

            // honey is blacklisted on keto → should NOT appear; almonds are fine
            Assert.DoesNotContain(suggestions, s => s.RecipeTitle.Contains("honey"));
        }
    }

    [Fact]
    public async Task Sides_returns_empty_for_unknown_recipe()
    {
        var (_, sides) = Build(KetoUser);
        var suggestions = await sides.SuggestForDinnerAsync(KetoUser, 99999);
        Assert.Empty(suggestions);
    }
}
