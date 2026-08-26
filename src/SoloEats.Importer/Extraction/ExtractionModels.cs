using SoloEats.Domain;
using SoloEats.Importer.Fetching;

namespace SoloEats.Importer.Extraction;

public sealed record ExtractedIngredient(string RawLine, string Name, double? Amount, string? Unit);

public sealed record ExtractedRecipe(
    string Title,
    int Servings,
    int? PrepMinutes,
    int? CookMinutes,
    IReadOnlyList<string> Steps,
    IReadOnlyList<ExtractedIngredient> Ingredients);

public sealed class ExtractionException(string message) : Exception(message);

/// <summary>Turns recipe HTML into structured data. Implementations: schema.org markup first, LLM fallback.</summary>
public interface IRecipeExtractor
{
    /// <summary>Attempts extraction; returns null when the source is not recognizable as a recipe.</summary>
    Task<ExtractedRecipe?> ExtractAsync(RecipePage page, CancellationToken ct = default);
}

/// <summary>LLM text extraction used by the paste-recipe-text fallback.</summary>
public interface IRecipeTextExtractor
{
    Task<ExtractedRecipe> ExtractFromTextAsync(string recipeText, CancellationToken ct = default);
}

/// <summary>Minimal chat-completion abstraction over an OpenAI-compatible API.</summary>
public interface ILlmClient
{
    bool IsConfigured { get; }
    Task<string?> CompleteJsonAsync(string systemPrompt, string userPrompt, CancellationToken ct = default);
}
