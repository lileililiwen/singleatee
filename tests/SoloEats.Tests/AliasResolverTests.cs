using SoloEats.Domain;
using SoloEats.DietEngine;

namespace SoloEats.Tests;

public class AliasResolverTests
{
    private static IIngredientResolver ResolverWith(params (string Alias, string Canonical)[] entries)
    {
        var index = new Dictionary<string, Ingredient>();
        var id = 1;
        foreach (var (alias, canonical) in entries)
        {
            var key = AliasResolver.Normalize(alias);
            if (!index.TryGetValue(key, out var ing))
            {
                ing = new Ingredient { Id = id++, CanonicalName = canonical };
                index[key] = ing;
            }
        }
        return new AliasResolver(new StubIndex(index));
    }

    [Fact]
    public void Resolves_alias_to_canonical_ingredient()
    {
        var resolver = ResolverWith(("green onion", "scallion"), ("scallion", "scallion"));

        var result = resolver.Resolve("green onion");

        Assert.True(result.Resolved);
        Assert.Equal("scallion", result.CanonicalName);
    }

    [Fact]
    public void Normalizes_case_and_punctuation()
    {
        Assert.Equal("extra virgin olive oil", AliasResolver.Normalize("  Extra-Virgin Olive Oil! "));
    }

    [Fact]
    public void Handles_plural_variants()
    {
        var resolver = ResolverWith(("cherry tomato", "tomato"));

        var result = resolver.Resolve("Cherry Tomatoes");

        Assert.True(result.Resolved);
        Assert.Equal("tomato", result.CanonicalName);
    }

    [Fact]
    public void Unknown_name_returns_unresolved_flag()
    {
        var resolver = ResolverWith(("salt", "salt"));

        var result = resolver.Resolve("dragonfruit powder");

        Assert.True(result.Unresolved);
        Assert.Null(result.IngredientId);
    }

    [Fact]
    public void Empty_or_whitespace_is_unresolved()
    {
        var resolver = ResolverWith(("salt", "salt"));
        Assert.True(resolver.Resolve("").Unresolved);
        Assert.True(resolver.Resolve("   ").Unresolved);
    }

    private sealed class StubIndex(Dictionary<string, Ingredient> map) : IAliasIndex
    {
        public Ingredient? Find(string normalized) =>
            map.TryGetValue(normalized, out var i) ? i : null;
    }
}
