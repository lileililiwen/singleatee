using SoloEats.Domain;
using SoloEats.DietEngine;
using SoloEats.Importer.Extraction;
using SoloEats.Importer.Fetching;

namespace SoloEats.Tests;

public class SchemaOrgExtractorTests
{
    private readonly SchemaOrgExtractor _extractor = new();

    [Fact]
    public async Task Extracts_from_jsonld_with_graph()
    {
        var page = new RecipePage("https://test/recipe", await Fixture.ReadAsync("schemaorg-recipe.html"));

        var recipe = await _extractor.ExtractAsync(page);

        Assert.NotNull(recipe);
        Assert.Equal("Garlic Butter Salmon", recipe!.Title);
        Assert.Equal(2, recipe.Servings);
        Assert.Equal(10, recipe.PrepMinutes);
        Assert.Equal(15, recipe.CookMinutes);
        Assert.Equal(3, recipe.Steps.Count);
        Assert.Equal(5, recipe.Ingredients.Count);
        Assert.Contains(recipe.Ingredients, i => i.Name.Contains("salmon"));
    }

    [Fact]
    public async Task Extracts_from_microdata()
    {
        var page = new RecipePage("https://test/pasta", await Fixture.ReadAsync("microdata-recipe.html"));

        var recipe = await _extractor.ExtractAsync(page);

        Assert.NotNull(recipe);
        Assert.Equal("One-Pan Tomato Pasta", recipe!.Title);
        Assert.Equal(2, recipe.Servings);
        Assert.Equal(5, recipe.PrepMinutes);
        Assert.Equal(4, recipe.Ingredients.Count);
    }

    [Fact]
    public async Task Non_recipe_page_returns_null()
    {
        var page = new RecipePage("https://test/news", await Fixture.ReadAsync("not-a-recipe.html"));

        var recipe = await _extractor.ExtractAsync(page);

        Assert.Null(recipe);
    }

    [Theory]
    [InlineData("4 servings", 4)]
    [InlineData("Serves 6", 6)]
    [InlineData("8", 8)]
    [InlineData("", null)]
    public void Parses_yield_variants(string yield, int? expected) =>
        Assert.Equal(expected, SchemaOrgExtractor.ParseServings(yield));

    [Theory]
    [InlineData("PT1H30M", 90)]
    [InlineData("PT15M", 15)]
    [InlineData("P1H", null)]
    public void Parses_iso_durations(string duration, int? expected) =>
        Assert.Equal(expected, SchemaOrgExtractor.ParseDurationMinutes(duration));

    internal static class Fixture
    {
        public static async Task<string> ReadAsync(string name)
        {
            var assembly = typeof(SchemaOrgExtractorTests).Assembly;
            var resourceName = $"SoloEats.Tests.Fixtures.{name}";
            await using var stream = assembly.GetManifestResourceStream(resourceName)
                ?? throw new InvalidOperationException($"Missing fixture '{resourceName}'.");
            using var reader = new StreamReader(stream);
            return await reader.ReadToEndAsync();
        }
    }
}
