using Microsoft.EntityFrameworkCore;
using SoloEats.Domain;
using SoloEats.DietEngine;
using SoloEats.Infrastructure;

namespace SoloEats.Infrastructure;

public sealed record UserDietContext(
    string UserId,
    DietMode? BuiltInMode,
    int? CustomModeId,
    string? CustomModeName,
    string RuleSetVersion,
    IReadOnlyList<int> BlacklistIds);

/// <summary>
/// Centralizes per-user diet context loading and evaluation so every feature
/// (import, substitution, planning, fridge alerts) honors custom diet modes
/// uniformly.
/// </summary>
public interface IUserComplianceEvaluator
{
    Task<UserDietContext> GetContextAsync(string userId, CancellationToken ct = default);
    Task<ComplianceVerdict> EvaluateAsync(UserDietContext ctx, IReadOnlyList<ParsedIngredient> ingredients, CancellationToken ct = default);
    Task<ComplianceVerdict> EvaluateOneAsync(string userId, ParsedIngredient ingredient, CancellationToken ct = default);
}

public class UserComplianceEvaluator(
    IDbContextFactory<SoloEatsDbContext> factory,
    IDietaryRuleEngine engine,
    CompositeRuleSetProvider ruleSets) : IUserComplianceEvaluator
{
    public async Task<UserDietContext> GetContextAsync(string userId, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var profile = await db.DietProfiles.AsNoTracking().FirstOrDefaultAsync(p => p.UserId == userId, ct);
        if (profile is null)
            throw new InvalidOperationException("Complete your diet profile before evaluation.");

        var blacklistIds = await db.ProfileBlacklistItems.AsNoTracking()
            .Where(b => b.UserId == userId).Select(b => b.IngredientId).ToListAsync(ct);

        if (profile.CustomModeId is { } customId)
        {
            var custom = await db.CustomDietModes.AsNoTracking()
                .FirstOrDefaultAsync(m => m.Id == customId && m.UserId == userId, ct)
                ?? throw new InvalidOperationException("Custom diet mode no longer exists.");
            return new UserDietContext(userId, null, custom.Id, custom.Name,
                $"{CompositeRuleSetProvider.CustomPrefix}{custom.Id}:v{custom.Version}", blacklistIds);
        }

        return new UserDietContext(userId, profile.Mode, null, null, "", blacklistIds);
    }

    public async Task<ComplianceVerdict> EvaluateAsync(
        UserDietContext ctx, IReadOnlyList<ParsedIngredient> ingredients, CancellationToken ct = default)
    {
        if (ctx.CustomModeId is { } id)
        {
            var ruleSet = await ruleSets.GetUserRuleSetAsync(id, ct)
                          ?? throw new InvalidOperationException("Custom diet mode no longer exists.");
            return await engine.EvaluateRuleSetAsync(ruleSet, ingredients, ctx.BlacklistIds, ct);
        }
        return await engine.EvaluateAsync(ctx.BuiltInMode!.Value, ingredients, ctx.BlacklistIds, ct);
    }

    public async Task<ComplianceVerdict> EvaluateOneAsync(string userId, ParsedIngredient ingredient, CancellationToken ct = default)
    {
        var ctx = await GetContextAsync(userId, ct);
        return await EvaluateAsync(ctx, [ingredient], ct);
    }
}