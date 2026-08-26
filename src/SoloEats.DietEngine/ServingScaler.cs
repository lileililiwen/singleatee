using SoloEats.Domain;

namespace SoloEats.DietEngine;

public sealed record ScaleIngredientInput(
    string Name,
    string? CanonicalName,
    IngredientCategory? Category,
    double? Grams,
    bool IsCountable = false,
    double? PieceWeightGrams = null);

public sealed record ScaledIngredientResult(
    string Name,
    double? OriginalGrams,
    double? ScaledGrams,
    ScalingClass ScalingClass,
    bool ToTaste,
    string? Guidance);

/// <summary>
/// Scales recipe quantities to any serving count. Staples/vegetables/meat/fats scale
/// linearly; salt, sugar, spices and seasonings follow a sub-linear power curve
/// (q × ratio^k, k = 0.5) so dishes for one don't turn bland or over-salted.
/// This is deliberately NOT "divide by N" — that is the product's core differentiator.
/// </summary>
public sealed class ServingScaler
{
    public const double SeasoningExponent = 0.5;
    public const double SeasoningFloorGrams = 0.5;   // ≈ ⅛ tsp fine salt
    private const double ToTasteThresholdGrams = 2.0;

    private readonly ScalingClassResolver _classes;

    public ServingScaler(ScalingClassResolver? classes = null) =>
        _classes = classes ?? new ScalingClassResolver();

    /// <summary>Raw curve math: grams scaled by the class-appropriate exponent.</summary>
    public double ScaleGrams(double grams, ScalingClass scalingClass, int originalServings, int targetServings)
    {
        if (originalServings < 1 || targetServings < 1)
            throw new ArgumentOutOfRangeException(nameof(targetServings), "Serving counts must be >= 1.");
        var k = scalingClass == ScalingClass.NonLinear ? SeasoningExponent : 1.0;
        return grams * Math.Pow((double)targetServings / originalServings, k);
    }

    public ScaledIngredientResult ScaleIngredient(ScaleIngredientInput input, int originalServings, int targetServings)
    {
        var cls = _classes.Resolve(input.CanonicalName, input.Category);

        if (input.Grams is not { } grams)
            return new ScaledIngredientResult(input.Name, null, null, cls, ToTaste: false, null);

        if (input.IsCountable)
            return ScaleCountable(input, grams, cls, originalServings, targetServings);

        var scaled = ScaleGrams(grams, cls, originalServings, targetServings);
        var floored = Math.Max(scaled, cls == ScalingClass.NonLinear ? SeasoningFloorGrams : 0);
        var toTaste = cls == ScalingClass.NonLinear && scaled < ToTasteThresholdGrams;

        return new ScaledIngredientResult(input.Name, grams, floored, cls, toTaste,
            toTaste ? "to taste" : null);
    }

    private static ScaledIngredientResult ScaleCountable(
        ScaleIngredientInput input, double grams, ScalingClass cls, int originalServings, int targetServings)
    {
        // Round to the nearest half piece so instructions stay practical.
        var pieceWeight = input.PieceWeightGrams ?? 100;
        var pieces = grams / pieceWeight * Math.Pow((double)targetServings / originalServings, 1.0);
        var rounded = Math.Round(pieces * 2, MidpointRounding.AwayFromZero) / 2.0;
        var scaledGrams = rounded * pieceWeight;

        string? guidance = rounded switch
        {
            0 => "omit or use a pinch",
            0.5 => "use half; store the remainder",
            var r when r > 0 && r < 1 => "use less than one",
            var r when Math.Abs(r % 1) == 0.5 => $"use {r:0.#} (store any remainder)",
            _ => null,
        };

        return new ScaledIngredientResult(input.Name, grams, scaledGrams, cls, ToTaste: false, guidance);
    }
}
