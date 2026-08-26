using Microsoft.EntityFrameworkCore;
using SoloEats.Domain;
using SoloEats.DietEngine;

namespace SoloEats.Infrastructure;

/// <summary>EF-backed rule-set provider reading the active versioned seed.</summary>
public class EfRuleSetProvider(IDbContextFactory<SoloEatsDbContext> factory) : IRuleSetProvider
{
    public async Task<DietRuleSet?> GetActiveRuleSetAsync(DietMode mode, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.DietRuleSets
            .Include(r => r.Rules)
            .Include(r => r.Macro)
            .FirstOrDefaultAsync(r => r.Mode == mode && r.IsActive, ct);
    }
}

/// <summary>In-memory alias index built once from the ingredient taxonomy.</summary>
public class EfAliasIndex : IAliasIndex
{
    private readonly Lazy<IReadOnlyDictionary<string, Ingredient>> _index;

    public EfAliasIndex(IDbContextFactory<SoloEatsDbContext> factory)
    {
        _index = new Lazy<IReadOnlyDictionary<string, Ingredient>>(() => Load(factory).GetAwaiter().GetResult());
    }

    public Ingredient? Find(string normalized) =>
        _index.Value.TryGetValue(normalized, out var ingredient) ? ingredient : null;

    private static async Task<IReadOnlyDictionary<string, Ingredient>> Load(
        IDbContextFactory<SoloEatsDbContext> factory)
    {
        await using var db = await factory.CreateDbContextAsync();
        var aliases = await db.IngredientAliases
            .Include(a => a.Ingredient)
            .ToDictionaryAsync(a => a.Normalized, a => a.Ingredient);
        return aliases;
    }
}
