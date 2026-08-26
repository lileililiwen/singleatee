using Microsoft.EntityFrameworkCore;
using SoloEats.Domain;
using SoloEats.DietEngine;

namespace SoloEats.Infrastructure;

/// <summary>
/// Resolves the effective rule set for a user: built-in seeded modes first,
/// then user-owned custom modes projected into the same DietRuleSet shape.
/// </summary>
public class CompositeRuleSetProvider(IDbContextFactory<SoloEatsDbContext> factory) : IRuleSetProvider
{
    public const string CustomPrefix = "custom:";

    public async Task<DietRuleSet?> GetActiveRuleSetAsync(DietMode mode, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.DietRuleSets
            .Include(r => r.Rules)
            .Include(r => r.Macro)
            .FirstOrDefaultAsync(r => r.Mode == mode && r.IsActive, ct);
    }

    /// <summary>Projects a user-owned custom mode (by id) into a DietRuleSet with neutral macros.</summary>
    public async Task<DietRuleSet?> GetUserRuleSetAsync(int customModeId, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var mode = await db.CustomDietModes
            .Include(m => m.Rules)
            .FirstOrDefaultAsync(m => m.Id == customModeId && m.IsActive, ct);
        return mode is null ? null : Project(mode);
    }

    public static DietRuleSet Project(CustomDietMode mode)
    {
        var ruleSet = new DietRuleSet
        {
            Mode = DietMode.Standard, // placeholder; custom modes are keyed by id, not enum
            Version = $"{CustomPrefix}{mode.Id}:v{mode.Version}",
            IsActive = true,
            Rules = mode.Rules.Select(r => new DietRule
            {
                Kind = r.Kind,
                IngredientId = r.IngredientId,
                Category = r.Category,
                ThresholdGrams = r.ThresholdGrams,
                Reason = r.Reason,
            }).ToList(),
            // Neutral macro window: custom modes v1 do not define macro preferences.
            Macro = new MacroPreference
            {
                CarbsMinPct = 0, CarbsMaxPct = 100,
                FatMinPct = 0, FatMaxPct = 100,
                ProteinMinPct = 0, ProteinMaxPct = 100,
                TolerancePct = 0,
            },
        };
        foreach (var rule in ruleSet.Rules) rule.RuleSet = ruleSet;
        ruleSet.Macro.RuleSet = ruleSet;
        return ruleSet;
    }
}
