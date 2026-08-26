using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using SoloEats.Domain;
using SoloEats.DietEngine;
using SoloEats.Infrastructure;
using SoloEats.Infrastructure.Seeding;

namespace SoloEats.Tests;

/// <summary>
/// Golden tests: run the real embedded seed data through the seeder and engine,
/// then verify one compliant and one violating recipe per diet mode.
/// </summary>
public class GoldenSeedTests
{
    private static async Task<(SoloEatsDbContext Db, IDietaryRuleEngine Engine)> BuildAsync()
    {
        var options = new DbContextOptionsBuilder<SoloEatsDbContext>()
            .UseInMemoryDatabase($"golden-{Guid.NewGuid()}")
            .Options;
        var factory = new DbContextFactoryStub(options);
        var db = new SoloEatsDbContext(options);

        await new DietSeeder(db, NullLogger<DietSeeder>.Instance).ApplyAsync();

        var engine = new DietaryRuleEngine(
            new EfRuleSetProvider(factory),
            new AliasResolver(new EfAliasIndex(factory)));
        return (db, engine);
    }

    [Fact]
    public async Task Seeds_all_seven_modes_and_full_taxonomy()
    {
        var (db, _) = await BuildAsync();

        Assert.Equal(7, await db.DietRuleSets.CountAsync());
        Assert.True(await db.Ingredients.CountAsync() >= 200);
        Assert.True(await db.IngredientAliases.CountAsync() >= 300);

        foreach (DietMode mode in Enum.GetValues<DietMode>())
        {
            var rs = await db.DietRuleSets.Include(r => r.Macro)
                .FirstAsync(r => r.Mode == mode && r.IsActive);
            Assert.NotNull(rs.Macro);
        }
    }

    [Fact]
    public async Task Seeding_is_idempotent()
    {
        var options = new DbContextOptionsBuilder<SoloEatsDbContext>()
            .UseInMemoryDatabase($"idempotent-{Guid.NewGuid()}")
            .Options;
        var db = new SoloEatsDbContext(options);

        var first = await new DietSeeder(db).ApplyAsync();
        var second = await new DietSeeder(db).ApplyAsync();

        Assert.True(first.IngredientsAdded > 0);
        Assert.Equal(7, first.RuleSetsAdded);
        Assert.Equal(0, second.IngredientsAdded);
        Assert.Equal(0, second.RuleSetsAdded);
    }

    public static TheoryData<DietMode, string[], string[], VerdictType> Cases => new()
    {
        // Compliant plate, second plate, expected verdict for the second plate.
        // Standard mode has no restrictions, so both plates are compliant.
        { DietMode.Standard, new[] { "salmon", "rice", "broccoli" }, new[] { "bacon", "pasta" }, VerdictType.Compliant },
        { DietMode.Mediterranean, new[] { "salmon", "olive oil", "spinach", "chickpeas" }, new[] { "bacon", "sausage", "margarine" }, VerdictType.NonCompliant },
        { DietMode.Keto, new[] { "chicken breast", "olive oil", "spinach", "cheddar cheese" }, new[] { "wheat flour", "sugar" }, VerdictType.NonCompliant },
        { DietMode.Vegetarian, new[] { "eggs", "spinach", "feta", "tomato" }, new[] { "chicken breast" }, VerdictType.NonCompliant },
        { DietMode.Vegan, new[] { "tofu", "brown rice", "broccoli" }, new[] { "eggs", "honey" }, VerdictType.NonCompliant },
        { DietMode.GlutenFree, new[] { "rice", "cod", "carrot" }, new[] { "pasta", "rye bread" }, VerdictType.NonCompliant },
        { DietMode.LowFodmap, new[] { "rice", "eggs", "spinach", "cheddar cheese" }, new[] { "onion", "garlic" }, VerdictType.NonCompliant },
    };

    [Theory]
    [MemberData(nameof(Cases))]
    public async Task Golden_plates_per_mode(DietMode mode, string[] compliantPlate, string[] secondPlate, VerdictType expectedSecond)
    {
        var (_, engine) = await BuildAsync();
        var toParsed = (string[] names) => names.Select((n, i) => new ParsedIngredient(n, 100 + i * 10)).ToList();

        var ok = await engine.EvaluateAsync(mode, toParsed(compliantPlate));
        var second = await engine.EvaluateAsync(mode, toParsed(secondPlate));

        Assert.Equal(VerdictType.Compliant, ok.Type);
        Assert.Equal(expectedSecond, second.Type);
        if (expectedSecond != VerdictType.Compliant)
            Assert.NotEmpty(second.OffendingIngredients);
    }

    [Fact]
    public async Task Mediterranean_limit_flags_large_red_meat_portion()
    {
        var (_, engine) = await BuildAsync();

        // 200 g beef steak exceeds the 150 g limit and is primary -> NonCompliant.
        var heavy = await engine.EvaluateAsync(DietMode.Mediterranean, new[]
        {
            new ParsedIngredient("beef steak", 200),
            new ParsedIngredient("olive oil", 10),
        });

        // 100 g is within the limit -> no meat offender.
        var modest = await engine.EvaluateAsync(DietMode.Mediterranean, new[]
        {
            new ParsedIngredient("beef steak", 100),
            new ParsedIngredient("olive oil", 10),
            new ParsedIngredient("spinach", 100),
        });

        Assert.Contains(heavy.OffendingIngredients, o => o.Name == "beef steak");
        Assert.DoesNotContain(modest.OffendingIngredients, o => o.Name == "beef steak");
    }

    [Fact]
    public async Task Keto_macro_check_reports_near_for_15pct_carbs()
    {
        var (_, engine) = await BuildAsync();

        // Carbs ~14.6% (within keto max 10% + tolerance 5% -> Near),
        // fat ~56% (within min 60% - tolerance 5% -> Near), protein inside.
        var verdict = await engine.EvaluateAsync(DietMode.Keto, new[]
        {
            new ParsedIngredient("sweet potato", 150),
            new ParsedIngredient("olive oil", 45),
            new ParsedIngredient("chicken breast", 180),
        });

        Assert.True(verdict.Macro.HasData);
        Assert.Equal(MacroRangeStatus.Near, verdict.Macro.Status);
    }

    private sealed class DbContextFactoryStub(DbContextOptions<SoloEatsDbContext> options)
        : IDbContextFactory<SoloEatsDbContext>
    {
        public SoloEatsDbContext CreateDbContext() => new(options);
        public Task<SoloEatsDbContext> CreateDbContextAsync(CancellationToken ct = default) =>
            Task.FromResult(CreateDbContext());
    }
}
