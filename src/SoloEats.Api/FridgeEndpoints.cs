using Microsoft.EntityFrameworkCore;
using SoloEats.Domain;
using SoloEats.DietEngine;
using SoloEats.Importer.Discovery;
using SoloEats.Infrastructure;

namespace SoloEats.Api;

public static class FridgeEndpoints
{
    public static void MapFridgeEndpoints(this WebApplication app)
    {
        var fridge = app.MapGroup("/api/fridge").RequireAuthorization().RequireDietProfile();

        fridge.MapGet("/", ListAsync);
        fridge.MapPost("/", AddAsync);
        fridge.MapPut("/{id:int}", UpdateAsync);
        fridge.MapDelete("/{id:int}", DeleteAsync);
        fridge.MapPost("/consume", ConsumeAsync);
        fridge.MapGet("/conflicts", ConflictsAsync);
        fridge.MapGet("/lookup", LookupBarcodeAsync);
    }

    /// <summary>Barcode → product candidate (Open Food Facts, cached). Null when unknown.</summary>
    private static async Task<IResult> LookupBarcodeAsync(
        string barcode,
        BarcodeLookupService lookups)
    {
        var result = await lookups.LookupAsync(barcode);
        return result is null
            ? Results.NotFound(new { error = "unknown_barcode", message = "Product not found in Open Food Facts — add it manually." })
            : Results.Ok(new BarcodeLookupResponse(
                result.Barcode, result.ProductName, result.Brand, result.SuggestedGrams,
                result.IngredientId, result.CanonicalName, result.Resolved));
    }

    private static async Task<IResult> ListAsync(IUserContext userContext, SoloEatsDbContext db)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var items = await db.StockItems.AsNoTracking()
            .Include(i => i.Ingredient)
            .Where(i => i.UserId == userContext.UserId)
            .OrderBy(i => i.ExpiresOn ?? DateOnly.MaxValue)
            .ThenByDescending(i => i.CreatedAtUtc)
            .ToListAsync();

        var response = items.Select(i => new StockItemResponse(
            i.Id,
            i.IngredientId,
            i.Ingredient.CanonicalName,
            i.Quantity,
            i.ExpiresOn,
            i.Location,
            ExpiryBuckets.Classify(i.ExpiresOn, today).ToString())).ToList();

        return Results.Ok(new FridgeListResponse(
            Items: response,
            Recent: response.Take(5).Select(r => r.CanonicalName).ToList()));
    }

    private static async Task<IResult> AddAsync(
        AddStockItemRequest request,
        IUserContext userContext,
        SoloEatsDbContext db,
        IIngredientResolver resolver)
    {
        if (request.QuantityGrams <= 0)
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["quantityGrams"] = ["Quantity must be positive."] });

        int ingredientId;
        string displayName;
        var unresolved = false;

        if (request.IngredientId is { } directId)
        {
            // Barcode path: the lookup already created/linked the canonical ingredient.
            var ingredient = await db.Ingredients.FirstOrDefaultAsync(i => i.Id == directId);
            if (ingredient is null)
                return Results.Json(new { error = "unknown_ingredient", message = "Unknown ingredient reference." }, statusCode: 422);
            ingredientId = directId;
            displayName = ingredient.CanonicalName;
            // The lookup response reports whether the product matched the seeded taxonomy.
            unresolved = request.Barcode != null && request.MarkUnresolved;
        }
        else
        {
            var resolution = resolver.Resolve(request.IngredientName);
            if (resolution.Unresolved)
                return Results.Json(new { error = "unknown_ingredient", message = $"Could not resolve '{request.IngredientName}'." }, statusCode: 422);
            ingredientId = resolution.IngredientId!.Value;
            displayName = resolution.CanonicalName!;
        }

        var item = new StockItem
        {
            UserId = userContext.UserId!,
            IngredientId = ingredientId,
            Quantity = request.QuantityGrams,
            ExpiresOn = request.ExpiresOn,
            Location = request.Location ?? StockLocation.Unknown,
            Barcode = string.IsNullOrWhiteSpace(request.Barcode) ? null : request.Barcode.Trim(),
            IsUnresolvedName = unresolved,
        };
        db.StockItems.Add(item);
        await db.SaveChangesAsync();
        return Results.Created($"/api/fridge/{item.Id}", new StockItemResponse(
            item.Id, item.IngredientId, displayName,
            item.Quantity, item.ExpiresOn, item.Location,
            ExpiryBuckets.Classify(item.ExpiresOn, DateOnly.FromDateTime(DateTime.UtcNow)).ToString()));
    }

    private static async Task<IResult> UpdateAsync(
        int id,
        UpdateStockItemRequest request,
        IUserContext userContext,
        SoloEatsDbContext db)
    {
        var item = await db.StockItems.FirstOrDefaultAsync(i => i.Id == id && i.UserId == userContext.UserId);
        if (item is null) return Results.NotFound();

        if (request.QuantityGrams is { } qty && qty <= 0)
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["quantityGrams"] = ["Quantity must be positive."] });

        item.Quantity = request.QuantityGrams ?? item.Quantity;
        item.ExpiresOn = request.ExpiresOn ?? item.ExpiresOn;
        item.Location = request.Location ?? item.Location;
        await db.SaveChangesAsync();
        return Results.NoContent();
    }

    private static async Task<IResult> DeleteAsync(int id, IUserContext userContext, SoloEatsDbContext db)
    {
        var item = await db.StockItems.FirstOrDefaultAsync(i => i.Id == id && i.UserId == userContext.UserId);
        if (item is null) return Results.NotFound();
        db.StockItems.Remove(item);
        await db.SaveChangesAsync();
        return Results.NoContent();
    }

    /// <summary>
    /// Marks ingredients as cooked: decrements across all stock entries of the ingredient,
    /// oldest expiry first; removes entries that reach zero.
    /// </summary>
    private static async Task<IResult> ConsumeAsync(
        ConsumeRequest request,
        IUserContext userContext,
        SoloEatsDbContext db)
    {
        if (request.Grams <= 0)
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["grams"] = ["Amount must be positive."] });

        var items = await db.StockItems
            .Where(i => i.UserId == userContext.UserId && i.IngredientId == request.IngredientId && i.Quantity > 0)
            .OrderBy(i => i.ExpiresOn ?? DateOnly.MaxValue)
            .ToListAsync();

        var remaining = request.Grams;
        foreach (var item in items)
        {
            var take = Math.Min(item.Quantity, remaining);
            item.Quantity -= take;
            remaining -= take;
            if (item.Quantity <= 0.0001)
                db.StockItems.Remove(item);
            if (remaining <= 0) break;
        }

        await db.SaveChangesAsync();
        return Results.Ok(new ConsumeResponse(Consumed: request.Grams - Math.Max(remaining, 0), Shortfall: Math.Max(remaining, 0)));
    }

    /// <summary>Diet-conflict alerts: rule-engine verdict per stocked item plus guidance.</summary>
    private static async Task<IResult> ConflictsAsync(
        IUserContext userContext,
        SoloEatsDbContext db,
        IDietaryRuleEngine engine)
    {
        var profile = await db.DietProfiles.AsNoTracking()
            .FirstOrDefaultAsync(p => p.UserId == userContext.UserId);
        if (profile is null) return Results.Ok(Array.Empty<ConflictAlertResponse>());

        var blacklistIds = await db.ProfileBlacklistItems
            .Where(i => i.UserId == userContext.UserId)
            .ToListAsync();

        var items = await db.StockItems.AsNoTracking()
            .Include(i => i.Ingredient)
            .Where(i => i.UserId == userContext.UserId && i.Quantity > 0)
            .ToListAsync();

        var alerts = new List<ConflictAlertResponse>();
        foreach (var item in items)
        {
            var canonical = item.Ingredient.CanonicalName;
            var blacklisted = blacklistIds.Any(b => b.IngredientId == item.IngredientId);

            VerdictType type;
            string reason;
            string guidance;
            if (blacklisted)
            {
                type = VerdictType.NonCompliant;
                reason = $"'{canonical}' is on your personal blacklist.";
                guidance = "Avoid entirely — dispose, gift, or swap it.";
            }
            else
            {
                var verdict = await engine.EvaluateAsync(profile.Mode, [new ParsedIngredient(canonical, 100)], blacklistIds.Select(b => b.IngredientId).ToList());
                if (verdict.Type == VerdictType.Compliant) continue;
                type = verdict.Type;
                reason = string.Join("; ", verdict.OffendingIngredients.Select(o => o.Reason));
                guidance = type == VerdictType.NonCompliant
                    ? "Not usable in your meal plans — use up outside the plan, gift, or replace."
                    : "Borderline for your diet — fine in small amounts; prefer substitutes when possible.";
            }

            alerts.Add(new ConflictAlertResponse(
                item.Id, canonical, item.Quantity, type.ToString(), reason, guidance));
        }

        // Highest severity first.
        return Results.Ok(alerts
            .OrderByDescending(a => a.Severity == VerdictType.NonCompliant.ToString())
            .ThenBy(a => a.CanonicalName)
            .ToList());
    }
}

public sealed record AddStockItemRequest(string IngredientName, double QuantityGrams, DateOnly? ExpiresOn, StockLocation? Location, string? Barcode = null, int? IngredientId = null, bool MarkUnresolved = false);
public sealed record UpdateStockItemRequest(double? QuantityGrams, DateOnly? ExpiresOn, StockLocation? Location);
public sealed record ConsumeRequest(int IngredientId, double Grams);
public sealed record ConsumeResponse(double Consumed, double Shortfall);
public sealed record StockItemResponse(int Id, int IngredientId, string CanonicalName, double QuantityGrams, DateOnly? ExpiresOn, StockLocation Location, string ExpiryBucket);
public sealed record FridgeListResponse(IReadOnlyList<StockItemResponse> Items, IReadOnlyList<string> Recent);
public sealed record ConflictAlertResponse(int StockItemId, string CanonicalName, double QuantityGrams, string Severity, string Reason, string Guidance);

public sealed record BarcodeLookupResponse(
    string Barcode, string ProductName, string? Brand, double? SuggestedGrams,
    int? IngredientId, string? CanonicalName, bool Resolved);
