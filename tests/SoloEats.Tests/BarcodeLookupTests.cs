using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SoloEats.Domain;
using SoloEats.Infrastructure;
using SoloEats.DietEngine;
using SoloEats.Importer.Discovery;

namespace SoloEats.Tests;

public class BarcodeLookupTests
{
    // ---- OFF JSON parsing (task 4.1) ----

    private static JsonElement Fixture(string name)
    {
        var assembly = typeof(BarcodeLookupTests).Assembly;
        using var stream = assembly.GetManifestResourceStream($"SoloEats.Tests.Fixtures.{name}")!;
        return JsonDocument.Parse(stream).RootElement.Clone();
    }

    [Fact]
    public void Parses_found_product_with_quantity_brand_and_categories()
    {
        var product = OffClient.Parse(Fixture("off-found.json"), "4008400402222");

        Assert.NotNull(product);
        Assert.Equal("Müller Joghurt Erdbeere", product!.Name);
        Assert.Equal("Müller", product.Brand);
        Assert.Equal(150, product.QuantityGrams);
        Assert.Contains("en:dairies", product.CategoryTags);
    }

    [Fact]
    public void Not_found_status_returns_null()
    {
        Assert.Null(OffClient.Parse(Fixture("off-notfound.json"), "1234567890123"));
    }

    [Fact]
    public void Unparseable_quantity_yields_null_grams_but_keeps_product()
    {
        var product = OffClient.Parse(Fixture("off-noquantity.json"), "1234567890123");
        Assert.NotNull(product);
        Assert.Equal("Mystery Sauce", product!.Name);
        Assert.Null(product.QuantityGrams);
    }

    [Theory]
    [InlineData("150 g", 150.0)]
    [InlineData("1 kg", 1000.0)]
    [InlineData("500 ml", 500.0)]
    [InlineData("1,5 l", 1500.0)]
    [InlineData("16 oz", 453.6)]
    [InlineData("one bottle", null)]
    public void Quantity_parser_handles_common_formats(string raw, double? expected)
    {
        var grams = OffQuantityParser.ToGrams(raw);
        if (expected is null) Assert.Null(grams);
        else Assert.Equal(expected!.Value, grams!.Value, precision: 1);
    }

    [Theory]
    [InlineData("4008400402222", "4008400402222")]
    [InlineData("EAN 4008400402222", "4008400402222")]
    [InlineData("12345", null)]           // wrong length
    [InlineData("", null)]
    public void Barcode_normalization_accepts_ean_upc_lengths(string input, string? expected)
    {
        Assert.Equal(expected, BarcodeLookupService.NormalizeBarcode(input));
    }

    // ---- Cache behaviour (task 4.2) ----

    [Fact]
    public async Task Second_lookup_hits_cache_without_http_call()
    {
        var (service, client) = Build();
        var first = await service.LookupAsync("4008400402222");
        var second = await service.LookupAsync("4008400402222");

        Assert.NotNull(first);
        Assert.NotNull(second);
        Assert.Equal(1, client.CallCount); // read-through cache served the second

        // Brand+flavor product names don't match seeded aliases: unresolved by design,
        // but a canonical ingredient is created (Dairy from en:dairies) so it can stock.
        Assert.False(second!.Resolved);
        Assert.Equal("Müller Joghurt Erdbeere", second.CanonicalName);
        Assert.Equal(150, second.SuggestedGrams);

        await using var db = new SoloEatsDbContext(_options);
        var ingredient = await db.Ingredients.SingleAsync(i => i.Id == second.IngredientId);
        Assert.Equal(IngredientCategory.Dairy, ingredient.Category);
    }

    [Fact]
    public async Task Stale_cache_entry_refetches()
    {
        var (service, client) = Build();
        await service.LookupAsync("4008400402222");

        // Age the cache entry beyond TTL.
        await using (var db = new SoloEatsDbContext(_options))
        {
            var entry = await db.ProductLookupCaches.SingleAsync();
            entry.FetchedAtUtc = DateTimeOffset.UtcNow - TimeSpan.FromDays(31);
            await db.SaveChangesAsync();
        }

        await service.LookupAsync("4008400402222");
        Assert.Equal(2, client.CallCount);
    }

    [Fact]
    public async Task Unknown_barcode_is_not_cached()
    {
        var (service, client) = Build();
        Assert.Null(await service.LookupAsync("9999999999999"));
        Assert.Null(await service.LookupAsync("9999999999999"));
        Assert.Equal(2, client.CallCount); // both attempts hit OFF
    }

    // ---- End-to-end: lookup creates canonical for unknown products ----

    [Fact]
    public async Task Unknown_product_creates_canonical_with_off_category()
    {
        var (service, _) = Build();

        // Fixture product "Mystery Sauce" resolves to nothing in the seed taxonomy.
        var result = await service.LookupAsync("5555555555555");

        Assert.NotNull(result);
        Assert.False(result!.Resolved);
        Assert.Equal("Mystery Sauce", result.CanonicalName);

        // The created canonical is now resolvable and categorized from OFF tags.
        await using var db = new SoloEatsDbContext(_options);
        var ingredient = await db.Ingredients.SingleAsync(i => i.Id == result.IngredientId);
        Assert.Equal(IngredientCategory.Seasoning, ingredient.Category); // en:sauces
    }

    // ---- Infrastructure ----

    private readonly DbContextOptions<SoloEatsDbContext> _options = new DbContextOptionsBuilder<SoloEatsDbContext>()
        .UseInMemoryDatabase($"barcode-{Guid.NewGuid()}")
        .Options;

    private (BarcodeLookupService Service, CountingOffClient Client) Build()
    {
        var factory = new SingleDbContextFactory(_options);
        using var db = factory.CreateDbContext();
        new SoloEats.Infrastructure.Seeding.DietSeeder(db).ApplyAsync().GetAwaiter().GetResult();

        var resolver = new AliasResolver(new EfAliasIndex(factory));
        var client = new CountingOffClient();
        return (new BarcodeLookupService(factory, client, resolver), client);
    }

    internal sealed class CountingOffClient : IProductLookup
    {
        public int CallCount { get; private set; }

        public Task<OffProduct?> FindAsync(string barcode, CancellationToken ct = default)
        {
            CallCount++;
            if (barcode == "9999999999999") return Task.FromResult<OffProduct?>(null);
            if (barcode == "5555555555555")
                return Task.FromResult<OffProduct?>(OffClient.Parse(Fixture("off-noquantity.json"), barcode));
            return Task.FromResult<OffProduct?>(OffClient.Parse(Fixture("off-found.json"), barcode));
        }
    }
}
