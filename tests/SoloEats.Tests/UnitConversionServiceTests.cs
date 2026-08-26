using SoloEats.Domain;
using SoloEats.Importer.Conversions;

namespace SoloEats.Tests;

public class UnitConversionServiceTests
{
    private readonly UnitConversionService _svc = new();

    [Theory]
    [InlineData(1, "kg", 1000)]
    [InlineData(8, "oz", 226.8)]
    [InlineData(1, "lb", 453.59)]
    public void Mass_units_convert_exactly(double qty, string unit, double expected)
    {
        var grams = _svc.ToGrams(qty, unit, "chicken breast", IngredientCategory.Meat);
        Assert.Equal(expected, grams!.Value, precision: 1);
    }

    [Fact]
    public void Cup_flour_uses_named_override()
    {
        var grams = _svc.ToGrams(1, "cup", "all-purpose flour", IngredientCategory.Staple);
        Assert.Equal(125, grams!.Value, precision: 0);
    }

    [Fact]
    public void Tablespoon_oil_converts_via_density()
    {
        var grams = _svc.ToGrams(2, "tbsp", "olive oil", IngredientCategory.Fat);

        // 2 tbsp = 1/8 cup; olive oil override 216 g/cup → 27 g.
        Assert.Equal(27, grams!.Value, precision: 0);
    }

    [Fact]
    public void Countable_eggs_use_piece_weight()
    {
        var grams = _svc.ToGrams(2, "piece", "eggs", IngredientCategory.Dairy);
        Assert.Equal(100, grams!.Value, precision: 0);
    }

    [Fact]
    public void Clove_garlic_is_three_grams()
    {
        var grams = _svc.ToGrams(3, "clove", "garlic", IngredientCategory.Vegetable);
        Assert.Equal(9, grams!.Value, precision: 0);
    }

    [Fact]
    public void Unknown_countable_unit_returns_null()
    {
        Assert.Null(_svc.ToGrams(1, "handful", "mystery greens", null));
    }

    [Fact]
    public void Missing_amount_or_unit_returns_null()
    {
        Assert.Null(_svc.ToGrams(null, "cup", "rice", IngredientCategory.Staple));
        Assert.Null(_svc.ToGrams(1, null, "rice", IngredientCategory.Staple));
    }
}
