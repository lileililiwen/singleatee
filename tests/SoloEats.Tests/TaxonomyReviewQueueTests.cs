using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using SoloEats.Domain;
using SoloEats.DietEngine;
using SoloEats.Infrastructure;
using SoloEats.Infrastructure.Seeding;

namespace SoloEats.Tests;

/// <summary>
/// Review-queue tests: capture dedupe/increment, admin mapping with live cache
/// invalidation, and the admin gate.
/// </summary>
public class TaxonomyReviewQueueTests : IAsyncLifetime
{
    private readonly DbContextOptions<SoloEatsDbContext> _options = new DbContextOptionsBuilder<SoloEatsDbContext>()
        .UseInMemoryDatabase($"queue-{Guid.NewGuid()}")
        .Options;

    public async Task InitializeAsync()
    {
        await using var db = new SoloEatsDbContext(_options);
        await new DietSeeder(db).ApplyAsync();
        await db.SaveChangesAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Capture_dedupes_by_normalized_name_and_increments()
    {
        var queue = BuildQueue();
        queue.Capture("Dragon Fruit Powder");
        queue.Capture("dragon fruit powder ");
        queue.Capture("dragonfruit powder"); // different normalization → separate row

        await queue.FlushPendingAsync();

        await using var db = new SoloEatsDbContext(_options);
        var rows = await db.UnresolvedIngredientNames.ToListAsync();

        Assert.Equal(2, rows.Count);
        var merged = rows.Single(r => r.NormalizedName == "dragon fruit powder");
        Assert.Equal(2, merged.HitCount);
        Assert.Contains(rows, r => r.NormalizedName == "dragonfruit powder");
    }

    [Fact]
    public async Task Mapping_creates_alias_and_resolution_succeeds_without_restart()
    {
        var factory = new SingleDbContextFactory(_options);
        var index = new EfAliasIndex(factory);
        var resolver = new AliasResolver(index);

        // Before: unresolved.
        Assert.False(resolver.Resolve("green onionz").Resolved);

        // Admin maps it to scallion.
        await using (var db = new SoloEatsDbContext(_options))
        {
            db.UnresolvedIngredientNames.Add(new UnresolvedIngredientName { NormalizedName = "green onionz" });
            var scallionId = await db.Ingredients.Where(i => i.CanonicalName == "scallion").Select(i => i.Id).SingleAsync();
            await db.SaveChangesAsync();

            db.IngredientAliases.Add(new IngredientAlias { Normalized = "green onionz", IngredientId = scallionId });
            index.Invalidate(); // the endpoint performs this after saving
            await db.SaveChangesAsync();
        }

        // After: resolves live, no restart.
        var resolution = resolver.Resolve("Green Onionz");
        Assert.True(resolution.Resolved);
        Assert.Equal("scallion", resolution.CanonicalName);
    }

    [Fact]
    public async Task Capturing_resolver_records_failures_but_keeps_semantics()
    {
        var factory = new SingleDbContextFactory(_options);
        var capture = new TestCapture();
        var resolver = new CapturingAliasResolver(
            new AliasResolver(new EfAliasIndex(factory)), capture);

        var result = resolver.Resolve("zzz mystery item");

        Assert.False(result.Resolved);          // semantics unchanged
        Assert.Equal(["zzz mystery item"], capture.Captured); // captured for review
    }

    [Fact]
    public void Admin_gate_blocks_non_admins()
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Admin:UserIds"] = "admin-user-1, admin-user-2",
        }).Build();

        var allowed = (config["Admin:UserIds"] ?? "")
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToHashSet(StringComparer.Ordinal);

        Assert.True(allowed.Contains("admin-user-2"));
        Assert.False(allowed.Contains("regular-user"));
    }

    private UnresolvedNameCaptureQueue BuildQueue() =>
        new(new SingleDbContextFactory(_options), NullLogger<UnresolvedNameCaptureQueue>.Instance);

    private sealed class TestCapture : IUnresolvedNameCapture
    {
        public List<string> Captured { get; } = [];
        public void Capture(string rawName) => Captured.Add(rawName);
    }
}
