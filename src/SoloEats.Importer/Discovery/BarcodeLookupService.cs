using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SoloEats.Domain;
using SoloEats.DietEngine;
using SoloEats.Infrastructure;

namespace SoloEats.Importer.Discovery;

public sealed record BarcodeLookupResult(
    string Barcode,
    string ProductName,
    string? Brand,
    double? SuggestedGrams,
    int? IngredientId,
    string? CanonicalName,
    bool Resolved);

/// <summary>
/// Barcode → product → taxonomy mapping with a 30-day read-through cache.
/// OFF outages degrade to manual entry; cached barcodes resolve without network.
/// </summary>
public class BarcodeLookupService(
    IDbContextFactory<SoloEatsDbContext> factory,
    IProductLookup lookup,
    IIngredientResolver resolver)
{
    private static readonly TimeSpan CacheTtl = TimeSpan.FromDays(30);

    public async Task<BarcodeLookupResult?> LookupAsync(string barcode, CancellationToken ct = default)
    {
        var normalized = NormalizeBarcode(barcode);
        if (normalized is null) return null;

        await using var db = await factory.CreateDbContextAsync(ct);

        // Read-through cache.
        var cached = await db.ProductLookupCaches.FirstOrDefaultAsync(c => c.Barcode == normalized, ct);
        OffProduct? product;
        if (cached is not null && DateTimeOffset.UtcNow - cached.FetchedAtUtc < CacheTtl)
        {
            product = JsonSerializer.Deserialize<OffProduct>(cached.PayloadJson);
        }
        else
        {
            product = await lookup.FindAsync(normalized, ct);
            if (product is null) return null; // unknown barcodes are not cached (OFF grows)

            var payload = JsonSerializer.Serialize(product);
            if (cached is null)
            {
                db.ProductLookupCaches.Add(new ProductLookupCache
                {
                    Barcode = normalized,
                    PayloadJson = payload,
                    FetchedAtUtc = DateTimeOffset.UtcNow,
                });
            }
            else
            {
                cached.PayloadJson = payload;
                cached.FetchedAtUtc = DateTimeOffset.UtcNow;
            }
            await db.SaveChangesAsync(ct);
        }

        if (product is null) return null;

        var resolution = resolver.Resolve(product.Name);
        if (resolution.Resolved)
        {
            return new BarcodeLookupResult(normalized, product.Name, product.Brand, product.QuantityGrams,
                resolution.IngredientId, resolution.CanonicalName, Resolved: true);
        }

        // Unresolved OFF product: create a canonical ingredient so it can be stocked.
        // The review queue curates/merges these later; category derives from OFF tags.
        var category = OffCategoryMapper.Map(product.CategoryTags);
        var existing = await db.Ingredients.FirstOrDefaultAsync(i => i.CanonicalName == product.Name, ct);
        if (existing is null)
        {
            existing = new Ingredient
            {
                CanonicalName = product.Name.Trim(),
                Category = category,
            };
            db.Ingredients.Add(existing);
            try
            {
                await db.SaveChangesAsync(ct); // assign id; unique index guards races
            }
            catch (DbUpdateException)
            {
                existing = await db.Ingredients.FirstAsync(i => i.CanonicalName == product.Name, ct);
            }
            db.IngredientAliases.Add(new IngredientAlias
            {
                Normalized = AliasResolver.Normalize(existing.CanonicalName),
                IngredientId = existing.Id,
            });
            await db.SaveChangesAsync(ct);
        }

        return new BarcodeLookupResult(normalized, product.Name, product.Brand, product.QuantityGrams,
            existing.Id, existing.CanonicalName, Resolved: false);
    }

    public static string? NormalizeBarcode(string barcode)
    {
        var digits = new string(barcode.Where(char.IsDigit).ToArray());
        return digits.Length is 8 or 12 or 13 or 14 ? digits : null;
    }
}
