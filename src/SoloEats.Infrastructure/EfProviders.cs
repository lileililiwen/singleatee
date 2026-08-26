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

/// <summary>In-memory alias index built once from the ingredient taxonomy; reloads after Invalidate().</summary>
public class EfAliasIndex : IAliasIndex, IAliasIndexInvalidator
{
    private readonly IDbContextFactory<SoloEatsDbContext> _factory;
    private Lazy<IReadOnlyDictionary<string, Ingredient>>? _index;

    public EfAliasIndex(IDbContextFactory<SoloEatsDbContext> factory)
    {
        _factory = factory;
        _index = CreateLazy(factory);
    }

    public Ingredient? Find(string normalized) =>
        _index.Value.TryGetValue(normalized, out var ingredient) ? ingredient : null;

    public void Invalidate() => _index = CreateLazy(_factory);

    private static Lazy<IReadOnlyDictionary<string, Ingredient>> CreateLazy(
        IDbContextFactory<SoloEatsDbContext> factory) =>
        new(() => Load(factory).GetAwaiter().GetResult());

    private static async Task<IReadOnlyDictionary<string, Ingredient>> Load(
        IDbContextFactory<SoloEatsDbContext> factory)
    {
        await using var db = await factory.CreateDbContextAsync();
        return await db.IngredientAliases
            .Include(a => a.Ingredient)
            .ToDictionaryAsync(a => a.Normalized, a => a.Ingredient);
    }
}
