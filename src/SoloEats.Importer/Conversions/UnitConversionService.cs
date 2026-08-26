using SoloEats.Domain;

namespace SoloEats.Importer.Conversions;

public sealed record VolumeOverride(string CanonicalName, double GramsPerCup);
public sealed record PieceWeight(string CanonicalName, double GramsPerPiece);

/// <summary>
/// Converts parsed quantities to gram weights. Mass units are exact; volumetric units use
/// per-ingredient overrides (grams-per-cup) falling back to category densities; countable
/// units use a piece-weight table.
/// </summary>
public class UnitConversionService
{
    private const double MlPerCup = 236.6;
    private const double MlPerTbsp = 14.79;
    private const double MlPerTsp = 4.93;

    private static readonly Dictionary<string, double> CategoryDensity = new()
    {
        [nameof(IngredientCategory.Fat)] = 0.91,      // oils
        [nameof(IngredientCategory.Dairy)] = 1.03,    // milk-ish
        [nameof(IngredientCategory.Sweetener)] = 1.35, // honey/syrups
        [nameof(IngredientCategory.Staple)] = 0.53,   // flour/granular ~125 g/cup
        [nameof(IngredientCategory.Spice)] = 0.5,     // ground spices are light
        [nameof(IngredientCategory.Meat)] = 1.05,
        [nameof(IngredientCategory.Vegetable)] = 0.55,
        [nameof(IngredientCategory.Fruit)] = 0.6,
    };

    private readonly Dictionary<string, double> _volumeOverrides;
    private readonly Dictionary<string, double> _pieceWeights;

    public UnitConversionService(IEnumerable<VolumeOverride>? volumeOverrides = null, IEnumerable<PieceWeight>? pieceWeights = null)
    {
        _volumeOverrides = (volumeOverrides ?? DefaultVolumeOverrides())
            .ToDictionary(v => v.CanonicalName, v => v.GramsPerCup, StringComparer.OrdinalIgnoreCase);
        _pieceWeights = (pieceWeights ?? DefaultPieceWeights())
            .ToDictionary(p => p.CanonicalName, p => p.GramsPerPiece, StringComparer.OrdinalIgnoreCase);
    }

    public double? ToGrams(double? amount, string? unit, string canonicalName, IngredientCategory? category)
    {
        if (amount is null || unit is null) return null;
        var qty = amount.Value;

        return NormalizeUnit(unit) switch
        {
            "g" => qty,
            "kg" => qty * 1000,
            "oz" => qty * 28.35,
            "lb" => qty * 453.59,
            "ml" => qty * DensityFor(canonicalName, category),
            "l" => qty * 1000 * DensityFor(canonicalName, category),
            "floz" => qty * 29.57 * DensityFor(canonicalName, category),
            "cup" => qty * GramsPerCup(canonicalName, category),
            "tbsp" => qty * GramsPerCup(canonicalName, category) / 16,
            "tsp" => qty * GramsPerCup(canonicalName, category) / 48,
            "pinch" => qty * 0.36,
            "clove" => qty * PieceWeightOr(canonicalName, 3),
            "can" => qty * 400,
            "slice" => qty * 25,
            "stick" => qty * 113, // butter stick
            "sprig" => qty * 2,
            "piece" or "handful" or "bunch" or "packet" or "pack" or "sheet" or "ear" or "head" or "stalk"
                => qty * PieceWeightOr(canonicalName, fallback: null),
            _ => null,
        };
    }

    private static string NormalizeUnit(string unit) => unit.ToLowerInvariant() switch
    {
        "gr" or "gram" or "grams" or "gm" or "gms" => "g",
        "kilogram" or "kilograms" or "kgs" => "kg",
        "ounce" or "ounces" => "oz",
        "pound" or "pounds" or "lbs" => "lb",
        "millilitre" or "millilitres" or "milliliter" or "milliliters" => "ml",
        "litre" or "litres" or "liter" or "liters" => "l",
        "fl oz" or "fluid ounce" or "fluid ounces" => "floz",
        "tbs" or "tbsp" or "tablespoon" or "tablespoons" => "tbsp",
        "tsp" or "teaspoon" or "teaspoons" => "tsp",
        "pinch" or "pinches" => "pinch",
        "clove" or "cloves" => "clove",
        "can" or "cans" => "can",
        "slice" or "slices" => "slice",
        "stick" or "sticks" => "stick",
        "sprig" or "sprigs" => "sprig",
        "piece" or "pieces" => "piece",
        "handful" or "handfuls" => "handful",
        "bunch" or "bunches" => "bunch",
        "packet" or "packets" or "pack" or "packs" => "packet",
        "sheet" or "sheets" => "sheet",
        "ear" or "ears" => "ear",
        "head" or "heads" => "head",
        "stalk" or "stalks" => "stalk",
        var u => u,
    };

    internal double GramsPerCup(string canonicalName, IngredientCategory? category)
    {
        if (_volumeOverrides.TryGetValue(canonicalName, out var grams)) return grams;
        if (category is { } cat && CategoryDensity.TryGetValue(cat.ToString(), out var density))
            return density * MlPerCup;
        return MlPerCup; // water-like default
    }

    private double DensityFor(string canonicalName, IngredientCategory? category) =>
        GramsPerCup(canonicalName, category) / MlPerCup;

    /// <summary>Public lookup so scaling features can round countables to half pieces.</summary>
    public double? GetPieceWeight(string canonicalName) =>
        PieceWeightOr(canonicalName, fallback: null);

    private double? PieceWeightOr(string canonicalName, double? fallback)
    {
        if (_pieceWeights.TryGetValue(canonicalName, out var w)) return w;
        if (canonicalName.Contains("egg") && !canonicalName.Contains("plant")) return 50;
        return fallback;
    }

    internal static IEnumerable<VolumeOverride> DefaultVolumeOverrides() =>
    [
        new("wheat flour", 125), new("all-purpose flour", 125), new("whole wheat flour", 120),
        new("sugar", 200), new("brown sugar", 213),
        new("butter", 227), new("olive oil", 216), new("vegetable oil", 218), new("coconut oil", 218),
        new("rice", 185), new("white rice", 185), new("brown rice", 190),
        new("milk", 244), new("water", 240),
        new("cocoa powder", 100), new("rolled oats", 90), new("oats", 90),
        new("almond milk", 240), new("plant milk", 240),
        new("honey", 340), new("maple syrup", 322),
        new("yogurt", 245), new("greek yogurt", 245),
        new("peanut butter", 258), new("mayonnaise", 215),
        new("cornstarch", 120), new("cornmeal", 122),
        new("grated parmesan", 90), new("parmesan", 90),
        new("chocolate chips", 170), new("breadcrumbs", 108),
    ];

    internal static IEnumerable<PieceWeight> DefaultPieceWeights() =>
    [
        new("eggs", 50), new("onion", 110), new("potato", 163), new("sweet potato", 130),
        new("carrot", 61), new("apple", 182), new("banana", 118), new("lemon", 58), new("lime", 67),
        new("orange", 131), new("tomato", 123), new("bell pepper", 120), new("chicken breast", 174),
        new("beef steak", 220), new("pork chop", 145), new("salmon", 170), new("cod", 150),
        new("avocado", 150), new("kiwi", 75), new("pear", 178), new("peach", 150),
        new("bay leaf", 0.2), new("shallot", 45), new("garlic", 3), new("chicken thigh", 110),
        new("tortilla", 45), new("bread", 30), new("corn tortilla", 26), new("hot dog", 98),
        new("sausage", 75), new("stock cube", 10), new("chili pepper", 15),
    ];
}
