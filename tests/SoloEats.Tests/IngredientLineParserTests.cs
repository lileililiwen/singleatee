using SoloEats.Importer.Parsing;

namespace SoloEats.Tests;

public class IngredientLineParserTests
{
    [Theory]
    [InlineData("200 g chicken breast", 200, "g", "chicken breast")]
    [InlineData("1 1/2 cups flour", 1.5, "cup", "flour")]
    [InlineData("2 tbsp olive oil", 2, "tbsp", "olive oil")]
    [InlineData("½ tsp salt", 0.5, "tsp", "salt")]
    [InlineData("1 large onion, chopped", 1, null, "large onion, chopped")]
    public void Parses_amount_unit_and_name(string line, double amount, string? unit, string name)
    {
        var parsed = IngredientLineParser.Parse(line);

        Assert.Equal(amount, parsed.Amount);
        Assert.Equal(unit, parsed.Unit);
        Assert.Equal(name, parsed.Name);
    }

    [Fact]
    public void Handles_metric_grams_with_no_space()
    {
        var parsed = IngredientLineParser.Parse("300g rice");

        Assert.Equal(300, parsed.Amount);
        Assert.Equal("rice", parsed.Name);
    }

    [Fact]
    public void Quantity_to_taste_has_no_amount()
    {
        var parsed = IngredientLineParser.Parse("Salt to taste");

        Assert.Null(parsed.Amount);
        Assert.Contains("Salt", parsed.Name);
    }

    [Fact]
    public void Range_takes_first_value()
    {
        var parsed = IngredientLineParser.Parse("2-3 carrots, sliced");

        Assert.Equal(2, parsed.Amount);
        Assert.Contains("carrot", parsed.Name);
    }

    [Fact]
    public void Explicit_grams_in_parentheses_win()
    {
        var parsed = IngredientLineParser.Parse("1 cup (250 g) cooked rice");

        Assert.Equal(250, parsed.Amount);
        Assert.Equal("g", parsed.Unit);
    }
}
