using SoloEats.Domain;
using SoloEats.DietEngine;

namespace SoloEats.Tests;

public class ServingScalerTests
{
    private readonly ServingScaler _scaler = new();

    [Fact]
    public void Linear_class_scales_exactly_proportionally()
    {
        // 320 g rice over 4 servings → 80 g for 1.
        Assert.Equal(80, _scaler.ScaleGrams(320, ScalingClass.Linear, 4, 1), precision: 6);
        // And back up: 1 → 3 servings triples it.
        Assert.Equal(240, _scaler.ScaleGrams(80, ScalingClass.Linear, 1, 3), precision: 6);
    }

    [Fact]
    public void Seasoning_downscale_stays_between_pure_division_and_original()
    {
        // 2 tsp salt ≈ 12 g over 4 servings. Pure division = 3 g; curve must land above that.
        var scaled = _scaler.ScaleGrams(12, ScalingClass.NonLinear, 4, 1);

        Assert.True(scaled > 12 / 4.0, $"expected > 3 g but was {scaled}");
        Assert.True(scaled < 12, $"expected < 12 g but was {scaled}");
        Assert.Equal(12 * Math.Pow(0.25, ServingScaler.SeasoningExponent), scaled, precision: 6);
    }

    [Fact]
    public void Seasoning_upscale_grows_sublinearly()
    {
        // 1 tsp paprika ≈ 2.3 g for 1 serving → 3 servings must be less than triple.
        var scaled = _scaler.ScaleGrams(2.3, ScalingClass.NonLinear, 1, 3);

        Assert.True(scaled > 2.3);
        Assert.True(scaled < 3 * 2.3);
    }

    [Fact]
    public void Tiny_seasoning_quantities_are_floored_and_flagged_to_taste()
    {
        var result = _scaler.ScaleIngredient(
            new ScaleIngredientInput("salt", "salt", IngredientCategory.Spice, Grams: 0.8),
            originalServings: 8, targetServings: 1);

        // Curve gives ~0.28 g → floored to 0.5 g and flagged.
        Assert.Equal(ServingScaler.SeasoningFloorGrams, result.ScaledGrams!.Value, precision: 2);
        Assert.True(result.ToTaste);
        Assert.Equal("to taste", result.Guidance);
    }

    [Fact]
    public void Countables_round_to_half_pieces_with_guidance()
    {
        var halfOnion = _scaler.ScaleIngredient(
            new ScaleIngredientInput("onion", "onion", IngredientCategory.Vegetable,
                Grams: 220, IsCountable: true, PieceWeightGrams: 110),
            originalServings: 4, targetServings: 1);

        Assert.Equal(55, halfOnion.ScaledGrams!.Value, precision: 0); // half of 110 g
        Assert.Equal("use half; store the remainder", halfOnion.Guidance);

        var oneAndHalf = _scaler.ScaleIngredient(
            new ScaleIngredientInput("onion", "onion", IngredientCategory.Vegetable,
                Grams: 330, IsCountable: true, PieceWeightGrams: 110),
            originalServings: 2, targetServings: 1);

        Assert.Equal(1.5, oneAndHalf.ScaledGrams!.Value / 110, precision: 2);
        Assert.Contains("1.5", oneAndHalf.Guidance);
    }

    [Fact]
    public void Eggs_scale_by_whole_or_half_pieces()
    {
        var eggs = _scaler.ScaleIngredient(
            new ScaleIngredientInput("eggs", "eggs", IngredientCategory.Dairy,
                Grams: 200, IsCountable: true, PieceWeightGrams: 50),
            originalServings: 4, targetServings: 1);

        Assert.Equal(50, eggs.ScaledGrams!.Value, precision: 0); // exactly 1 egg
        Assert.Null(eggs.Guidance);
    }

    [Fact]
    public void Stocks_override_to_linear_despite_seasoning_category()
    {
        var resolver = new ScalingClassResolver();
        Assert.Equal(ScalingClass.Linear, resolver.Resolve("chicken stock", IngredientCategory.Seasoning));
        Assert.Equal(ScalingClass.NonLinear, resolver.Resolve("soy sauce", IngredientCategory.Seasoning));
        Assert.Equal(ScalingClass.NonLinear, resolver.Resolve("sugar", IngredientCategory.Sweetener));
        Assert.Equal(ScalingClass.Linear, resolver.Resolve("rice", IngredientCategory.Staple));
    }

    [Fact]
    public void Invalid_serving_counts_throw()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            _scaler.ScaleGrams(100, ScalingClass.Linear, 0, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            _scaler.ScaleGrams(100, ScalingClass.Linear, 1, 0));
    }
}
