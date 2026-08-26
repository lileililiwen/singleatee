using Microsoft.EntityFrameworkCore;
using SoloEats.Importer.Extraction;
using SoloEats.Domain;
using SoloEats.DietEngine;
using SoloEats.Infrastructure;

namespace SoloEats.Importer;

public sealed record SubstitutionSuggestion(
    string Name,
    int IngredientId,
    double? EquivalentGrams);

/// <summary>
/// Generates substitute candidates for a conflicting ingredient, then verifies every
/// candidate deterministically against the rule engine before it is shown to the user.
/// Candidates come from the diet mode's whitelist/same-category taxonomy and (when configured) the LLM.
/// </summary>
public class SubstitutionService(
    IDbContextFactory<SoloEatsDbContext> factory,
    IIngredientResolver resolver,
    IDietaryRuleEngine engine,
    ILlmClient? llm = null)
{
    public async Task<IReadOnlyList<SubstitutionSuggestion>> SuggestAsync(
        string userId,
        DietMode mode,
        string offendingIngredientName,
        double? targetGrams,
        CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);

        var blacklistIds = await db.ProfileBlacklistItems
            .Where(i => i.UserId == userId)
            .Select(i => i.IngredientId)
            .ToListAsync(ct);

        var resolution = resolver.Resolve(offendingIngredientName);
        var category = resolution.Category;

        var candidates = new List<string>();

        // 1. LLM candidates first (most context-aware), when configured.
        if (llm is { IsConfigured: true })
            candidates.AddRange(await LlmCandidates(offendingIngredientName, mode, ct));

        // 2. Deterministic fallback: same-category canonical ingredients.
        if (category is { } cat)
        {
            var sameCategory = await db.Ingredients
                .AsNoTracking()
                .Where(i => i.Category == cat && i.Id != resolution.IngredientId)
                .OrderBy(i => i.CanonicalName)
                .Take(20)
                .Select(i => i.CanonicalName)
                .ToListAsync(ct);
            candidates.AddRange(sameCategory);
        }

        // Verify each candidate through the rule engine; never show an unverified suggestion.
        var verified = new List<SubstitutionSuggestion>();
        foreach (var name in candidates.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var candidateResolution = resolver.Resolve(name);
            if (!candidateResolution.Resolved || candidateResolution.IngredientId is not { } cid) continue;
            if (cid == resolution.IngredientId) continue;
            if (blacklistIds.Contains(cid)) continue;
            if (verified.Any(v => v.IngredientId == cid)) continue;

            var probe = await engine.EvaluateAsync(
                mode,
                [new ParsedIngredient(candidateResolution.CanonicalName!, targetGrams ?? 100)],
                blacklistIds,
                ct);

            if (probe.Type != VerdictType.NonCompliant)
                verified.Add(new SubstitutionSuggestion(candidateResolution.CanonicalName!, cid, targetGrams));

            if (verified.Count >= 3) break;
        }
        return verified;
    }

    private async Task<IEnumerable<string>> LlmCandidates(string offending, DietMode mode, CancellationToken ct)
    {
        try
        {
            var content = await llm!.CompleteJsonAsync(
                "You suggest cooking substitutes. Respond with JSON only: {\"substitutes\": [\"name\", ...]}. Max 3 names.",
                $"Suggest up to 3 substitutes for '{offending}' that are suitable for a {mode} diet.",
                ct);
            if (content is null) return [];

            using var doc = System.Text.Json.JsonDocument.Parse(content);
            if (!doc.RootElement.TryGetProperty("substitutes", out var arr) || arr.ValueKind != System.Text.Json.JsonValueKind.Array)
                return [];
            return arr.EnumerateArray()
                .Where(i => i.ValueKind == System.Text.Json.JsonValueKind.String)
                .Select(i => i.GetString()!)
                .ToList();
        }
        catch
        {
            return []; // LLM issues must never block the deterministic path.
        }
    }
}
