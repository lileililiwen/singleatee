using System.Text.RegularExpressions;

namespace SoloEats.Importer.Parsing;

public sealed record ParsedQuantity(double? Amount, string? Unit, string Name, string RawLine);

/// <summary>
/// Splits a recipe ingredient line ("1 1/2 cups flour", "200g chicken breast", "Salt to taste")
/// into an amount, a unit, and the ingredient name.
/// </summary>
public static partial class IngredientLineParser
{
    private const string UnitsPattern =
        @"(kilograms?|kgs?|grams?|gms?|g|millilitres?|milliliters?|litres?|liters?|pounds?|lbs?|ounces?|fluid ounces|fl\.?\s*oz|" +
        @"cups?|tablespoons?|tbsp?s?|teaspoons?|tsps?|quarts?|pints?|ml|kg|l|" +
        @"pinches?|cloves?|cans?|slices?|sticks?|pieces?|sprigs?|handfuls?|bunches?|packets?|packs?|sheets?|ears?|heads?|stalks?)";

    [GeneratedRegex(
        @"^\s*(?<qty>\d+\s+\d+\/\d+|\d+\/\d+|[½¾⅔⅓⅛⅜⅝⅞]|\d+(?:\.\d+)?)\s*(?:-\s*\d+(?:\.\d+)?)?\s*(?:(?<unit>" + UnitsPattern + @")\b\s*)?(?:of\s+)?,?\s*(?<name>.+?)\s*$",
        RegexOptions.ExplicitCapture | RegexOptions.IgnoreCase)]
    private static partial Regex LeadingQuantityRegex();

    [GeneratedRegex(@"^\s*(?<name>.+?)\s*[,:;]?\s*(?:to taste|as needed|for (?:garnish|frying|drizzling)|optional)?\s*$", RegexOptions.ExplicitCapture)]
    private static partial Regex NoQuantityRegex();

    [GeneratedRegex(@"\((?<paren>[^)]*)\)")]
    private static partial Regex ParentheticalRegex();

    [GeneratedRegex(@"^\d+\s*x\s*(?<qty>\d+)\s*(?<unit>[a-z]+)\s+(?<name>.+)$", RegexOptions.IgnoreCase)]
    private static partial Regex MultiPackRegex();

    public static ParsedQuantity Parse(string line)
    {
        var raw = line.Trim();

        // "2 x 400g cans tomatoes"
        var multi = MultiPackRegex().Match(raw);
        if (multi.Success)
            return Build(ParseAmount(multi.Groups["qty"].Value), multi.Groups["unit"].Value, multi.Groups["name"].Value, raw);

        // Prefer explicit gram weights in parentheses: "2 cups (250g) flour".
        foreach (var paren in ParentheticalRegex().Matches(raw).Cast<Match>())
        {
            var inner = paren.Groups["paren"].Value;
            var m = LeadingQuantityRegex().Match(inner);
            if (m.Success && m.Groups["unit"].Value.StartsWith('g') is var isGram && (isGram || inner.Contains('g')))
            {
                if (TryParseWeightInParentheses(inner, out var grams))
                {
                    var without = ParentheticalRegex().Replace(raw, " ").Trim();
                    var rest = LeadingQuantityRegex().Match(without);
                    var name = rest.Success ? rest.Groups["name"].Value : without;
                    return new ParsedQuantity(grams, "g", Clean(name), raw);
                }
            }
        }

        var match = LeadingQuantityRegex().Match(raw);
        if (match.Success)
        {
            var unit = CanonicalizeUnit(match.Groups["unit"].Value);
            return Build(ParseAmount(match.Groups["qty"].Value),
                string.IsNullOrEmpty(unit) ? null : unit,
                match.Groups["name"].Value, raw);
        }

        var noQty = NoQuantityRegex().Match(raw);
        if (noQty.Success && !string.IsNullOrWhiteSpace(noQty.Groups["name"].Value))
            return new ParsedQuantity(null, null, Clean(noQty.Groups["name"].Value), raw);

        return new ParsedQuantity(null, null, Clean(raw), raw);
    }

    private static bool TryParseWeightInParentheses(string text, out double grams)
    {
        grams = 0;
        var m = Regex.Match(text, @"^(?<qty>\d+(?:\.\d+)?)\s*(?<unit>g|kg|oz|lb)\b");
        if (!m.Success) return false;
        var qty = double.Parse(m.Groups["qty"].Value);
        grams = m.Groups["unit"].Value switch
        {
            "g" => qty,
            "kg" => qty * 1000,
            "oz" => qty * 28.35,
            "lb" => qty * 453.59,
            _ => 0,
        };
        return grams > 0;
    }

    private static ParsedQuantity Build(double? amount, string? unit, string name, string raw) =>
        new(amount, unit, Clean(name), raw);

    private static string Clean(string name) =>
        Regex.Replace(name.Trim().TrimStart(',').Trim(), @"\s{2,}", " ");

    /// <summary>Maps plural/variant unit tokens to the canonical singular token.</summary>
    internal static string? CanonicalizeUnit(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        var u = raw.ToLowerInvariant().Replace(".", "").Trim();
        return u switch
        {
            "g" or "gr" or "gram" or "grams" or "gm" or "gms" => "g",
            "kg" or "kgs" or "kilogram" or "kilograms" => "kg",
            "oz" or "ounce" or "ounces" => "oz",
            "lb" or "lbs" or "pound" or "pounds" => "lb",
            "cup" or "cups" => "cup",
            "tbsp" or "tbs" or "tablespoon" or "tablespoons" => "tbsp",
            "tsp" or "tsps" or "teaspoon" or "teaspoons" => "tsp",
            "ml" or "millilitre" or "millilitres" or "milliliter" or "milliliters" => "ml",
            "l" or "litre" or "litres" or "liter" or "liters" => "l",
            "fl oz" or "floz" or "fluid ounce" or "fluid ounces" => "fl oz",
            "pinch" or "pinches" => "pinch",
            "clove" or "cloves" => "clove",
            "can" or "cans" => "can",
            "slice" or "slices" => "slice",
            "stick" or "sticks" => "stick",
            "piece" or "pieces" => "piece",
            "sprig" or "sprigs" => "sprig",
            "handful" or "handfuls" => "handful",
            "bunch" or "bunches" => "bunch",
            "packet" or "packets" or "pack" or "packs" => "pack",
            "sheet" or "sheets" => "sheet",
            "ear" or "ears" => "ear",
            "head" or "heads" => "head",
            "stalk" or "stalks" => "stalk",
            _ => null, // not a unit; belongs to the name
        };
    }

    internal static bool IsKnownUnit(string token) => CanonicalizeUnit(token) is not null;

    public static double ParseAmount(string text)
    {
        text = text.Trim();
        // Unicode fractions.
        if (text.Length == 1 && Fractions.TryGetValue(text, out var uni)) return uni;

        // Mixed number: "1 1/2".
        var mixed = Regex.Match(text, @"^(\d+)\s+(\d+)\/(\d+)$");
        if (mixed.Success)
            return int.Parse(mixed.Groups[1].Value) + int.Parse(mixed.Groups[2].Value) / (double)int.Parse(mixed.Groups[3].Value);

        // Simple fraction: "1/2".
        var frac = Regex.Match(text, @"^(\d+)\/(\d+)$");
        if (frac.Success)
            return int.Parse(frac.Groups[1].Value) / (double)int.Parse(frac.Groups[2].Value);

        return double.TryParse(text, out var d) ? d : 0;
    }

    private static readonly Dictionary<string, double> Fractions = new()
    {
        ["¼"] = 0.25, ["½"] = 0.5, ["¾"] = 0.75, ["⅓"] = 1.0 / 3,
        ["⅔"] = 2.0 / 3, ["⅛"] = 0.125, ["⅜"] = 0.375, ["⅝"] = 0.625, ["⅞"] = 0.875,
    };
}
