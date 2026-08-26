using SoloEats.Domain;

namespace SoloEats.Importer.Discovery;

/// <summary>Maps Open Food Facts category tags to the internal ingredient taxonomy.</summary>
public static class OffCategoryMapper
{
    private static readonly (string Tag, IngredientCategory Category)[] Mappings =
    [
        ("en:dairies", IngredientCategory.Dairy),
        ("en:meats", IngredientCategory.Meat),
        ("en:fishes", IngredientCategory.Meat),
        ("en:seafood", IngredientCategory.Meat),
        ("en:vegetables", IngredientCategory.Vegetable),
        ("en:fresh-vegetables", IngredientCategory.Vegetable),
        ("en:fruits", IngredientCategory.Fruit),
        ("en:canned-foods", IngredientCategory.Staple),
        ("en:pastas", IngredientCategory.Staple),
        ("en:rices", IngredientCategory.Staple),
        ("en:cereals-and-potatoes", IngredientCategory.Staple),
        ("en:breads", IngredientCategory.Staple),
        ("en:fats", IngredientCategory.Fat),
        ("en:oils", IngredientCategory.Fat),
        ("en:spices", IngredientCategory.Spice),
        ("en:sauces", IngredientCategory.Seasoning),
        ("en:sweeteners", IngredientCategory.Sweetener),
        ("en:snacks", IngredientCategory.Additive),
        ("en:beverages", IngredientCategory.Additive),
    ];

    public static IngredientCategory Map(IReadOnlyList<string> tags)
    {
        foreach (var (tag, category) in Mappings)
            if (tags.Any(t => t.Contains(tag, StringComparison.OrdinalIgnoreCase)))
                return category;
        return IngredientCategory.Additive;
    }
}
