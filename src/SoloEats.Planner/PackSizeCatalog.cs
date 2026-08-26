using SoloEats.Domain;

namespace SoloEats.Planner;

public sealed record PackSize(string CanonicalName, double GramsPerPack);

/// <summary>
/// Typical supermarket purchase units per ingredient. Waste is computed as the
/// unconsumed fraction of opened packs across the plan horizon.
/// </summary>
public class PackSizeCatalog
{
    private readonly Dictionary<string, double> _packs;
    private readonly Dictionary<IngredientCategory, double> _categoryDefaults;

    public PackSizeCatalog(IEnumerable<PackSize>? overrides = null)
    {
        _packs = (overrides ?? DefaultPacks())
            .ToDictionary(p => p.CanonicalName, p => p.GramsPerPack, StringComparer.OrdinalIgnoreCase);

        _categoryDefaults = new()
        {
            [IngredientCategory.Meat] = 450,
            [IngredientCategory.Dairy] = 250,
            [IngredientCategory.Vegetable] = 250,
            [IngredientCategory.Fruit] = 300,
            [IngredientCategory.Staple] = 500,
            [IngredientCategory.Fat] = 500,
            [IngredientCategory.Spice] = 25,
            [IngredientCategory.Seasoning] = 150,
            [IngredientCategory.Sweetener] = 250,
            [IngredientCategory.Additive] = 200,
        };
    }

    /// <summary>Purchase granularity for an ingredient; falls back to category defaults.</summary>
    public double PackFor(string canonicalName, IngredientCategory? category) =>
        _packs.TryGetValue(canonicalName, out var grams) ? grams
        : category is { } cat && _categoryDefaults.TryGetValue(cat, out var fallback) ? fallback
        : 250;

    internal static IEnumerable<PackSize> DefaultPacks() =>
    [
        // Proteins — typical US tray / UK pack sizes.
        new("chicken breast", 450), new("chicken thigh", 450), new("ground beef", 500),
        new("beef steak", 400), new("pork chop", 400), new("salmon", 300), new("cod", 300),
        new("shrimp", 250), new("tuna", 160), new("eggs", 300), // half-dozen carton
        new("tofu", 400), new("tempeh", 200),
        // Dairy.
        new("milk", 946), new("greek yogurt", 450), new("cheddar cheese", 250),
        new("feta", 200), new("mozzarella", 125), new("butter", 227), new("heavy cream", 240),
        // Staples & grains.
        new("rice", 1000), new("brown rice", 1000), new("pasta", 500), new("bread", 400),
        new("oats", 500), new("quinoa", 400), new("wheat flour", 1000), new("tortilla", 350),
        // Produce (typical bag/clamshell).
        new("spinach", 250), new("lettuce", 300), new("tomato", 400), new("onion", 500),
        new("potato", 1500), new("carrot", 340), new("bell pepper", 300), new("broccoli", 320),
        new("cherry tomatoes", 330), new("cucumber", 400),
        // Fats & pantry.
        new("olive oil", 500), new("vegetable oil", 950), new("peanut butter", 340),
        new("soy sauce", 250), new("chickpeas", 400), new("lentils", 500), new("black beans", 400),
    ];
}
