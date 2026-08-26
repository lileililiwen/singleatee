using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using SoloEats.Importer.Fetching;

namespace SoloEats.Importer.Extraction;

/// <summary>
/// Extracts recipes from schema.org structured data: JSON-LD script tags first,
/// then HTML microdata attributes. Returns null when neither is present.
/// </summary>
public sealed partial class SchemaOrgExtractor : IRecipeExtractor
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public Task<ExtractedRecipe?> ExtractAsync(RecipePage page, CancellationToken ct = default)
    {
        var parser = new HtmlParser();
        using var document = parser.ParseDocument(page.Html);

        var recipe = FromJsonLd(document) ?? FromMicrodata(document);
        return Task.FromResult(recipe);
    }

    internal static ExtractedRecipe? FromJsonLd(IDocument document)
    {
        foreach (var script in document.QuerySelectorAll("script[type='application/ld+json']"))
        {
            JsonElement root;
            try
            {
                using var doc = JsonDocument.Parse(script.TextContent);
                root = doc.RootElement.Clone();
            }
            catch (JsonException)
            {
                continue;
            }

            foreach (var node in EnumerateCandidateNodes(root))
            {
                if (TryBuildRecipe(node) is { } recipe)
                    return recipe;
            }
        }
        return null;
    }

    /// <summary>Yields every object node: the root, @graph members, and array elements.</summary>
    private static IEnumerable<JsonElement> EnumerateCandidateNodes(JsonElement root)
    {
        var stack = new Stack<JsonElement>();
        stack.Push(root);
        while (stack.Count > 0)
        {
            var current = stack.Pop();
            if (current.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in current.EnumerateArray()) stack.Push(item);
                continue;
            }
            if (current.ValueKind != JsonValueKind.Object) continue;

            yield return current;

            if (current.TryGetProperty("@graph", out var graph))
                stack.Push(graph);
        }
    }

    private static bool IsRecipe(JsonElement node)
    {
        if (!node.TryGetProperty("@type", out var type)) return false;
        return type.ValueKind switch
        {
            JsonValueKind.String => type.GetString() is { } s && s.Contains("Recipe", StringComparison.OrdinalIgnoreCase),
            JsonValueKind.Array => type.EnumerateArray().Any(t =>
                t.ValueKind == JsonValueKind.String &&
                t.GetString() is { } s && s.Contains("Recipe", StringComparison.OrdinalIgnoreCase)),
            _ => false,
        };
    }

    private static ExtractedRecipe? TryBuildRecipe(JsonElement node)
    {
        if (!IsRecipe(node)) return null;

        var title = GetString(node, "name");
        if (string.IsNullOrWhiteSpace(title)) return null;

        var servings = ParseServings(GetString(node, "recipeYield"));
        var steps = ParseInstructions(node);
        var ingredients = (GetStringArray(node, "recipeIngredient") ?? [])
            .Select(line => ToExtractedIngredient(line))
            .ToList();

        if (ingredients.Count == 0 || steps.Count == 0) return null;

        return new ExtractedRecipe(
            Title: title.Trim(),
            Servings: servings ?? 1,
            PrepMinutes: ParseDurationMinutes(GetString(node, "prepTime")),
            CookMinutes: ParseDurationMinutes(GetString(node, "cookTime")),
            Steps: steps,
            Ingredients: ingredients);
    }

    internal static ExtractedIngredient ToExtractedIngredient(string line)
    {
        var trimmed = line.Trim();
        return trimmed.Length > 0
            ? ToIngredient(Parsing.IngredientLineParser.Parse(trimmed))
            : new ExtractedIngredient(trimmed, trimmed, null, null);
    }

    private static ExtractedIngredient ToIngredient(Parsing.ParsedQuantity parsed) =>
        new(parsed.RawLine, parsed.Name, parsed.Amount, parsed.Unit);

    private static string? GetString(JsonElement node, string property) =>
        node.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static string[]? GetStringArray(JsonElement node, string property)
    {
        if (!node.TryGetProperty(property, out var value)) return null;
        return value.ValueKind switch
        {
            JsonValueKind.String => [value.GetString()!],
            JsonValueKind.Array => value.EnumerateArray()
                .Where(i => i.ValueKind == JsonValueKind.String)
                .Select(i => i.GetString()!)
                .ToArray(),
            _ => null,
        };
    }

    public static int? ParseServings(string? yield)
    {
        if (string.IsNullOrWhiteSpace(yield)) return null;
        var digits = DigitsRegex().Match(yield);
        return digits.Success ? int.Parse(digits.Groups[1].Value) : null;
    }

    public static int? ParseDurationMinutes(string? iso8601)
    {
        if (string.IsNullOrWhiteSpace(iso8601)) return null;
        try
        {
            return (int)Math.Round(XmlConvert.ToTimeSpan(iso8601).TotalMinutes);
        }
        catch (FormatException)
        {
            return null;
        }
    }

    internal static List<string> ParseInstructions(JsonElement node)
    {
        if (!node.TryGetProperty("recipeInstructions", out var value))
            return [];

        var steps = new List<string>();
        CollectSteps(value, steps);
        return steps.Where(s => !string.IsNullOrWhiteSpace(s)).ToList();
    }

    private static void CollectSteps(JsonElement element, List<string> steps)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.String:
                steps.Add(element.GetString()!);
                break;

            case JsonValueKind.Array:
                foreach (var item in element.EnumerateArray())
                    CollectSteps(item, steps);
                break;

            case JsonValueKind.Object:
                var type = element.TryGetProperty("@type", out var t) ? t.GetString() : null;
                if (type is not null && type.Contains("Section", StringComparison.OrdinalIgnoreCase)
                    && element.TryGetProperty("itemListElement", out var sectionItems))
                {
                    CollectSteps(sectionItems, steps);
                }
                else if (element.TryGetProperty("text", out var text) && text.ValueKind == JsonValueKind.String)
                {
                    steps.Add(text.GetString()!);
                }
                else if (element.TryGetProperty("itemListElement", out var items))
                {
                    CollectSteps(items, steps);
                }
                break;
        }
    }

    private static ExtractedRecipe? FromMicrodata(IDocument document)
    {
        var scope = document.QuerySelector("[itemtype*='schema.org/Recipe']");
        if (scope is null) return null;

        string? Text(string itemprop)
        {
            // Prefer meta/content values; fall back to the first non-empty element text.
            foreach (var el in scope.QuerySelectorAll($"[itemprop='{itemprop}']"))
            {
                var content = el.GetAttribute("content");
                if (!string.IsNullOrWhiteSpace(content)) return content;
                var text = el.TextContent.Trim();
                if (!string.IsNullOrWhiteSpace(text)) return text;
            }
            return null;
        }

        var title = Text("name");
        var ingredients = scope.QuerySelectorAll("[itemprop='recipeIngredient']")
            .Select(el => el.GetAttribute("content") ?? el.TextContent.Trim())
            .Where(t => !string.IsNullOrWhiteSpace(t))
            .ToList();

        var steps = scope.QuerySelectorAll("[itemprop='recipeInstruction'], [itemprop='recipeInstructions']")
            .Select(el => el.GetAttribute("content") ?? el.TextContent.Trim())
            .Where(t => !string.IsNullOrWhiteSpace(t))
            .ToList();

        if (string.IsNullOrWhiteSpace(title) || ingredients.Count == 0 || steps.Count == 0)
            return null;

        return new ExtractedRecipe(
            Title: title!.Trim(),
            Servings: ParseServings(Text("recipeYield")) ?? 1,
            PrepMinutes: ParseDurationMinutes(Text("prepTime")),
            CookMinutes: ParseDurationMinutes(Text("cookTime")),
            Steps: steps,
            Ingredients: ingredients.Select(ToExtractedIngredient).ToList());
    }

    [GeneratedRegex(@"(\d+)")]
    private static partial Regex DigitsRegex();
}
