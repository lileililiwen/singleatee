using System.Text.RegularExpressions;
using SoloEats.Domain;

namespace SoloEats.DietEngine;

public interface IAliasIndex
{
    /// <summary>Looks up an already-normalized alias. Returns null when unknown.</summary>
    Ingredient? Find(string normalized);
}

public sealed partial class AliasResolver : IIngredientResolver
{
    private readonly IAliasIndex _index;

    public AliasResolver(IAliasIndex index) => _index = index;

    public IngredientResolution Resolve(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return new IngredientResolution(name ?? string.Empty, null, Resolved: false);

        var normalized = Normalize(name);

        // Full-name candidates first, then progressively shorter word prefixes
        // ("salmon fillets" → "salmon") so descriptors don't block resolution.
        foreach (var candidate in Candidates(normalized))
        {
            foreach (var variant in Variants(candidate))
            {
                var ingredient = _index.Find(variant);
                if (ingredient is not null)
                    return new IngredientResolution(name, ingredient, Resolved: true);
            }
        }

        return new IngredientResolution(name, null, Resolved: false);
    }

    public static string Normalize(string name)
    {
        var cleaned = JunkRegex().Replace(name.ToLowerInvariant(), " ");
        return MultipleSpacesRegex().Replace(cleaned, " ").Trim();
    }

    private static IEnumerable<string> Candidates(string normalized)
    {
        yield return normalized;

        var words = normalized.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        // Longest prefix first: "green onion" before "green".
        for (var take = words.Length - 1; take >= 1; take--)
            yield return string.Join(' ', words.Take(take));
    }

    private static IEnumerable<string> Variants(string normalized)
    {
        yield return normalized;
        if (normalized.EndsWith("es") && normalized.Length > 4)
            yield return normalized[..^2];
        if (normalized.EndsWith("s") && normalized.Length > 2)
            yield return normalized[..^1];
        if (normalized.EndsWith("oes"))
            yield return normalized[..^2] + "o";
        if (normalized.EndsWith("ies") && normalized.Length > 3)
            yield return normalized[..^3] + "y";
    }

    [GeneratedRegex(@"[^a-z\s]")]
    private static partial Regex JunkRegex();

    [GeneratedRegex(@"\s+")]
    private static partial Regex MultipleSpacesRegex();
}
