using SoloEats.Domain;

namespace SoloEats.Planner;

/// <summary>Maps ingredient categories to supermarket aisle names (shopping-list grouping).</summary>
public static class AisleMap
{
    private static readonly Dictionary<IngredientCategory, string> ByCategory = new()
    {
        [IngredientCategory.Meat] = "Meat & Seafood",
        [IngredientCategory.Dairy] = "Dairy & Eggs",
        [IngredientCategory.Vegetable] = "Produce",
        [IngredientCategory.Fruit] = "Produce",
        [IngredientCategory.Staple] = "Grains & Pantry",
        [IngredientCategory.Fat] = "Oils & Spreads",
        [IngredientCategory.Spice] = "Spices & Baking",
        [IngredientCategory.Seasoning] = "Condiments & Sauces",
        [IngredientCategory.Sweetener] = "Spices & Baking",
        [IngredientCategory.Additive] = "Condiments & Sauces",
    };

    // Named overrides where the canonical item lives elsewhere in the store.
    private static readonly Dictionary<string, string> Overrides = new(StringComparer.OrdinalIgnoreCase)
    {
        ["eggs"] = "Dairy & Eggs",
        ["tofu"] = "Produce",         // commonly in the produce cooler
        ["tempeh"] = "Produce",
        ["bread"] = "Bakery",
        ["tortilla"] = "Bakery",
        ["rye bread"] = "Bakery",
    };

    public static readonly IReadOnlySet<string> KnownAisles =
        ByCategory.Values.Concat(Overrides.Values).ToHashSet();

    public static string AisleFor(string canonicalName, IngredientCategory? category) =>
        Overrides.TryGetValue(canonicalName, out var aisle) ? aisle
        : category is { } cat && ByCategory.TryGetValue(cat, out var mapped) ? mapped
        : "Other";
}
