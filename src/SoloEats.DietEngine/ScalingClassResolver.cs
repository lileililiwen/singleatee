using SoloEats.Domain;

namespace SoloEats.DietEngine;

/// <summary>Resolves the scaling class for an ingredient: category defaults plus named overrides.</summary>
public sealed class ScalingClassResolver
{
    private const ScalingClass Default = ScalingClass.Linear;

    // Seasonings, spices and sweeteners scale sub-linearly so flavor intensity survives
    // downsizing; bulk liquids that read as seasonings (stocks) stay linear.
    private static readonly HashSet<IngredientCategory> NonLinearCategories =
        [IngredientCategory.Spice, IngredientCategory.Seasoning, IngredientCategory.Sweetener];

    private static readonly HashSet<string> LinearOverrides = new(StringComparer.OrdinalIgnoreCase)
    {
        "chicken stock", "vegetable stock", "beef stock", "stock cube",
        "water", "coconut water",
    };

    private static readonly HashSet<string> NonLinearOverrides = new(StringComparer.OrdinalIgnoreCase)
    {
        "sugar", "brown sugar", // sweetener category already covers these; explicit for clarity
    };

    public ScalingClass Resolve(string? canonicalName, IngredientCategory? category)
    {
        if (canonicalName is not null && LinearOverrides.Contains(canonicalName))
            return ScalingClass.Linear;
        if (canonicalName is not null && NonLinearOverrides.Contains(canonicalName))
            return ScalingClass.NonLinear;
        if (category is { } cat && NonLinearCategories.Contains(cat))
            return ScalingClass.NonLinear;
        return Default;
    }
}
