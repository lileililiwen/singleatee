using Microsoft.EntityFrameworkCore;
using SoloEats.Domain;
using SoloEats.DietEngine;
using SoloEats.Importer.Scaling;
using SoloEats.Infrastructure;

namespace SoloEats.Tests;

/// <summary>
/// Spec: scaling MUST NOT alter ingredient identity, so a recipe's dietary verdict
/// is invariant under any supported scaling.
/// </summary>
public class ScalingVerdictInvarianceTests
{
    [Fact]
    public async Task Verdict_unchanged_when_recipe_scaled_from_4_to_1()
    {
        var (dbFactory, engine) = await TestHost.BuildAsync();
        await using var db = await dbFactory.CreateDbContextAsync();

        // Keto-compliant plate at 4 servings.
        var ingredients4 = new ParsedIngredient[]
        {
            new("chicken breast", 600),
            new("olive oil", 60),
            new("spinach", 400),
            new("cheddar cheese", 200),
        };
        var at4 = await engine.EvaluateAsync(DietMode.Keto, ingredients4);

        // Same plate scaled to 1 serving via the linear path (all linear-class foods).
        var scaler = new ServingScaler();
        var ingredients1 = ingredients4
            .Select(i => new ParsedIngredient(i.Name, scaler.ScaleGrams(i.Grams, ScalingClass.Linear, 4, 1)))
            .ToList();
        var at1 = await engine.EvaluateAsync(DietMode.Keto, ingredients1);

        Assert.Equal(at4.Type, at1.Type);
        Assert.Equal(VerdictType.Compliant, at1.Type);
    }

    [Fact]
    public async Task Snapshot_backfill_creates_one_serving_snapshot_per_recipe()
    {
        var (dbFactory, _) = await TestHost.BuildAsync();
        await using var db = await dbFactory.CreateDbContextAsync();

        var recipe = new Recipe
        {
            UserId = "scaler-test",
            SourceUrl = $"https://test/{Guid.NewGuid():N}",
            Title = "Four-Serving Stir Fry",
            OriginalServings = 4,
            Verdict = VerdictType.Compliant,
        };
        recipe.Ingredients.Add(new RecipeIngredient { Name = "rice", RawQuantity = "320 g rice", Grams = 320 });
        recipe.Ingredients.Add(new RecipeIngredient { Name = "soy sauce", RawQuantity = "4 tbsp soy sauce", Grams = 60 });
        db.Recipes.Add(recipe);
        await db.SaveChangesAsync();

        var resolver = new AliasResolver(new EfAliasIndex(dbFactory));
        var snapshotService = new ServingSnapshotService(
            dbFactory, resolver, new Importer.Conversions.UnitConversionService(), new ServingScaler());

        var backfilled = await snapshotService.BackfillAllAsync();
        Assert.True(backfilled >= 1);

        var snapshot = await db.RecipeServingSnapshots.AsNoTracking().SingleAsync(s => s.RecipeId == recipe.Id);
        Assert.Equal(1, snapshot.Servings);
        var items = snapshot.GetItems();

        // Rice scales linearly: 320 g / 4 = 80 g.
        Assert.Equal(80, items.Single(i => i.Name.Contains("rice")).ScaledGrams!.Value, precision: 0);
        // Soy sauce scales sub-linearly: more than 15 g (pure division), less than 60 g.
        var soy = items.Single(i => i.Name.Contains("soy sauce"));
        Assert.True(soy.ScaledGrams!.Value > 15 && soy.ScaledGrams.Value < 60);
    }

    private static class TestHost
    {
        public static async Task<(IDbContextFactory<SoloEats.Infrastructure.SoloEatsDbContext>, IDietaryRuleEngine)> BuildAsync()
        {
            var options = new DbContextOptionsBuilder<SoloEats.Infrastructure.SoloEatsDbContext>()
                .UseInMemoryDatabase($"scaling-{Guid.NewGuid()}")
                .Options;
            var factory = new SoloEats.Tests.SingleDbContextFactory(options);
            using var db = factory.CreateDbContext();
            await new SoloEats.Infrastructure.Seeding.DietSeeder(db).ApplyAsync();
            var resolver = new AliasResolver(new EfAliasIndex(factory));
            return (factory, new DietaryRuleEngine(new EfRuleSetProvider(factory), resolver));
        }
    }
}
