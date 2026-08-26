using System.Text.Json;
using System.Text.RegularExpressions;
using SoloEats.Domain;
using SoloEats.Importer.Conversions;

namespace SoloEats.Importer.Discovery;

public sealed record OffProduct(
    string Barcode,
    string Name,
    string? Brand,
    double? QuantityGrams,
    IReadOnlyList<string> CategoryTags);

/// <summary>Open Food Facts v2 product lookup.</summary>
public interface IProductLookup
{
    /// <summary>Returns null when the barcode is unknown to OFF.</summary>
    Task<OffProduct?> FindAsync(string barcode, CancellationToken ct = default);
}

public sealed class OffClient(HttpClient http) : IProductLookup
{
    public const string BaseUrl = "https://world.openfoodfacts.org";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<OffProduct?> FindAsync(string barcode, CancellationToken ct = default)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(TimeSpan.FromSeconds(5));

        var url = $"{BaseUrl}/api/v2/product/{Uri.EscapeDataString(barcode)}.json" +
                  "?fields=product_name,brands,quantity,categories_tags";
        using var response = await http.GetAsync(url, cts.Token);
        if (!response.IsSuccessStatusCode) return null;

        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct);
        return Parse(doc.RootElement, barcode);
    }

    public static OffProduct? Parse(JsonElement root, string barcode)
    {
        if (root.ValueKind != JsonValueKind.Object) return null;
        if (root.TryGetProperty("status", out var status) && status.GetInt32() == 0) return null;
        if (!root.TryGetProperty("product", out var product) || product.ValueKind != JsonValueKind.Object)
            return null;

        var name = product.TryGetProperty("product_name", out var n) && n.ValueKind == JsonValueKind.String
            ? n.GetString()?.Trim()
            : null;
        if (string.IsNullOrWhiteSpace(name)) return null;

        var brand = product.TryGetProperty("brands", out var b) && b.ValueKind == JsonValueKind.String
            ? b.GetString()?.Split(',')[0].Trim()
            : null;

        double? grams = product.TryGetProperty("quantity", out var q) && q.ValueKind == JsonValueKind.String
            ? OffQuantityParser.ToGrams(q.GetString()!)
            : null;

        var tags = new List<string>();
        if (product.TryGetProperty("categories_tags", out var cats) && cats.ValueKind == JsonValueKind.Array)
            tags.AddRange(cats.EnumerateArray()
                .Where(t => t.ValueKind == JsonValueKind.String)
                .Select(t => t.GetString()!));

        return new OffProduct(barcode, name!, brand, grams, tags);
    }
}

/// <summary>Parses OFF "quantity" strings ("150 g", "1 kg", "500 ml", "16 oz") into grams.</summary>
public static partial class OffQuantityParser
{
    [GeneratedRegex(@"(?<qty>\d+(?:[.,]\d+)?)\s*(?<unit>kg|g|ml|l|cl|oz|lb|fl\.?\s*oz)\b", RegexOptions.IgnoreCase)]
    private static partial Regex QuantityRegex();

    public static double? ToGrams(string quantity)
    {
        var m = QuantityRegex().Match(quantity);
        if (!m.Success) return null;

        var qty = double.Parse(m.Groups["qty"].Value.Replace(',', '.'), System.Globalization.CultureInfo.InvariantCulture);
        return NormalizeUnit(m.Groups["unit"].Value.ToLowerInvariant()) switch
        {
            "g" => qty,
            "kg" => qty * 1000,
            "oz" => qty * 28.35,
            "lb" => qty * 453.59,
            "ml" => qty,          // assume ~1 g/ml for packaged liquids
            "l" or "cl" => qty * (NormalizeUnit(m.Groups["unit"].Value.ToLowerInvariant()) == "l" ? 1000 : 10),
            "floz" => qty * 29.57,
            _ => null,
        };
    }

    private static string NormalizeUnit(string u) => u switch
    {
        "fl oz" or "floz" => "floz",
        "cl" => "cl",
        var x => x.TrimEnd('s'),
    };
}
