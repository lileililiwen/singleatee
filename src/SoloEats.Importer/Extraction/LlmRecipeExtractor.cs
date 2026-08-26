using System.Text.Json;

namespace SoloEats.Importer.Extraction;

/// <summary>
/// LLM-based extraction fallback for recipe pages without structured data,
/// and the parser behind the paste-recipe-text option.
/// </summary>
public sealed class LlmRecipeExtractor(ILlmClient llm) : IRecipeTextExtractor
{
    private const string SystemPrompt =
        """
        You extract structured recipe data. Respond with a single JSON object only, no prose.
        Schema:
        {
          "title": string,
          "servings": number (default 1 if unclear),
          "prepMinutes": number | null,
          "cookMinutes": number | null,
          "steps": string[] (in order, each step self-contained),
          "ingredients": [{ "rawLine": string (original line), "name": string (ingredient name without quantities/units), "amount": number | null, "unit": string | null }]
        }
        Units must be short tokens like: g, kg, oz, lb, cup, tbsp, tsp, ml, l, fl oz, pinch, clove, can, slice, stick, piece.
        If the text is not a recipe, respond with {"title": null}.
        """;

    public async Task<ExtractedRecipe> ExtractFromTextAsync(string recipeText, CancellationToken ct = default)
    {
        var content = await llm.CompleteJsonAsync(SystemPrompt, recipeText, ct)
                      ?? throw new ExtractionException("The AI service did not return a result. Try again.");

        using var doc = JsonDocument.Parse(content);
        var root = doc.RootElement;
        if (!root.TryGetProperty("title", out var titleEl) || titleEl.ValueKind != JsonValueKind.String)
            throw new ExtractionException("The provided text does not look like a recipe.");

        int? Num(string prop) =>
            root.TryGetProperty(prop, out var el) && el.ValueKind == JsonValueKind.Number && el.TryGetInt32(out var n)
                ? n : null;

        static List<string> Strings(string prop, JsonElement r) =>
            r.TryGetProperty(prop, out var el) && el.ValueKind == JsonValueKind.Array
                ? el.EnumerateArray().Where(i => i.ValueKind == JsonValueKind.String).Select(i => i.GetString()!).ToList()
                : [];

        var ingredients = new List<ExtractedIngredient>();
        if (root.TryGetProperty("ingredients", out var ingArray) && ingArray.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in ingArray.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Object) continue;
                ingredients.Add(new ExtractedIngredient(
                    RawLine: item.TryGetProperty("rawLine", out var raw) && raw.ValueKind == JsonValueKind.String ? raw.GetString()! : "",
                    Name: item.TryGetProperty("name", out var name) && name.ValueKind == JsonValueKind.String ? name.GetString()!.Trim() : "",
                    Amount: item.TryGetProperty("amount", out var amount) && amount.ValueKind == JsonValueKind.Number ? amount.GetDouble() : null,
                    Unit: item.TryGetProperty("unit", out var unit) && unit.ValueKind == JsonValueKind.String ? unit.GetString() : null));
            }
        }

        var steps = Strings("steps", root);
        if (ingredients.Count == 0 || steps.Count == 0)
            throw new ExtractionException("Could not find complete ingredients and steps in the text.");

        return new ExtractedRecipe(
            Title: titleEl.GetString()!.Trim(),
            Servings: Num("servings") ?? 1,
            PrepMinutes: Num("prepMinutes"),
            CookMinutes: Num("cookMinutes"),
            Steps: steps,
            Ingredients: ingredients.Where(i => !string.IsNullOrWhiteSpace(i.Name)).ToList());
    }
}
