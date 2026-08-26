using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SoloEats.Domain;
using SoloEats.DietEngine;
using SoloEats.Importer.Conversions;
using SoloEats.Importer.Extraction;
using SoloEats.Importer.Fetching;
using SoloEats.Infrastructure;

namespace SoloEats.Importer;

/// <summary>
/// Import pipeline: fetch → parse → categorize → validate → persist.
/// Produces a library entry (compliant / minor-conflict) or a rejection tombstone (non-compliant).
/// </summary>
public class RecipeImportPipeline(
    IDbContextFactory<SoloEatsDbContext> factory,
    IRecipePageFetcher fetcher,
    IRecipeExtractor extractor,
    IRecipeTextExtractor textExtractor,
    UnitConversionService conversions,
    IIngredientResolver resolver,
    IDietaryRuleEngine engine,
    Scaling.ServingSnapshotService snapshots,
    Infrastructure.UserComplianceEvaluator evaluator,
    ILogger<RecipeImportPipeline>? logger = null)
{
    public async Task RunAsync(Guid jobId, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var job = await db.ImportJobs.FirstOrDefaultAsync(j => j.Id == jobId, ct);
        if (job is null) return;

        try
        {
            // Tombstone short-circuit: same URL rejected <30 days ago → same verdict, no fetch.
            var cutoff = DateTimeOffset.UtcNow - TimeSpan.FromDays(30);
            var tombstone = await db.ImportRejections
                .Where(r => r.UserId == job.UserId && r.SourceUrl == job.SourceUrl && r.CreatedAtUtc >= cutoff)
                .OrderByDescending(r => r.CreatedAtUtc)
                .FirstOrDefaultAsync(ct);
            if (tombstone is not null)
            {
                job.Status = ImportStatus.Rejected;
                job.Error = tombstone.Reason;
                job.CompletedAtUtc = DateTimeOffset.UtcNow;
                await db.SaveChangesAsync(ct);
                return;
            }

            SetStatus(job, ImportStatus.Fetching);

            RecipePage page;
            try
            {
                page = await fetcher.FetchAsync(job.SourceUrl, ct);
            }
            catch (PageFetchException e)
            {
                throw new ImportFailureException(e.Message, retryWithPaste: true);
            }

            SetStatus(job, ImportStatus.Parsing);

            var extracted = await extractor.ExtractAsync(page, ct)
                            ?? throw new ImportFailureException(
                                "This page does not look like a recipe. Try the paste-recipe-text option instead.",
                                retryWithPaste: true);

            await PersistRecipeAsync(db, job, extracted, ct);
        }
        catch (ImportFailureException e)
        {
            job.Status = ImportStatus.Failed;
            job.Error = e.Message;
            job.CompletedAtUtc = DateTimeOffset.UtcNow;
            await db.SaveChangesAsync(ct);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            logger?.LogError(e, "Import job {JobId} failed unexpectedly", jobId);
            job.Status = ImportStatus.Failed;
            job.Error = "Something went wrong while importing this recipe.";
            job.CompletedAtUtc = DateTimeOffset.UtcNow;
            await db.SaveChangesAsync(ct);
        }
    }

    /// <summary>Paste-recipe-text path: skips fetching and markup parsing.</summary>
    public async Task RunTextImportAsync(Guid jobId, string recipeText, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var job = await db.ImportJobs.FirstOrDefaultAsync(j => j.Id == jobId, ct);
        if (job is null) return;

        try
        {
            SetStatus(job, ImportStatus.Parsing);
            var extracted = await textExtractor.ExtractFromTextAsync(recipeText, ct);
            await PersistRecipeAsync(db, job, extracted, ct);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            logger?.LogWarning(e, "Text import job {JobId} failed", jobId);
            job.Status = ImportStatus.Failed;
            job.Error = e.Message;
            job.CompletedAtUtc = DateTimeOffset.UtcNow;
            await db.SaveChangesAsync(ct);
        }
    }

    private async Task PersistRecipeAsync(
        SoloEatsDbContext db, ImportJob job, ExtractedRecipe extracted, CancellationToken ct)
    {
        SetStatus(job, ImportStatus.Validating);

        var profile = await db.DietProfiles.AsNoTracking()
            .FirstOrDefaultAsync(p => p.UserId == job.UserId, ct)
            ?? throw new ImportFailureException("Complete your diet profile before importing recipes.");

        var blacklistIds = await db.ProfileBlacklistItems
            .Where(i => i.UserId == job.UserId)
            .Select(i => i.IngredientId)
            .ToListAsync(ct);

        // Categorize + convert.
        var recipeIngredients = new List<RecipeIngredient>();
        var parsedForEngine = new List<ParsedIngredient>();

        foreach (var ingredient in extracted.Ingredients)
        {
            var resolution = resolver.Resolve(ingredient.Name);
            var canonicalName = resolution.CanonicalName ?? ingredient.Name;
            var grams = conversions.ToGrams(ingredient.Amount, ingredient.Unit, canonicalName, resolution.Category);

            var ri = new RecipeIngredient
            {
                Name = ingredient.Name.Trim(),
                RawQuantity = string.IsNullOrWhiteSpace(ingredient.RawLine) ? null : ingredient.RawLine.Trim(),
                Grams = grams,
                IngredientId = resolution.IngredientId,
                Category = resolution.Category,
            };
            recipeIngredients.Add(ri);
            parsedForEngine.Add(new ParsedIngredient(canonicalName, grams ?? 0));
        }

        // Validate against diet mode + personal blacklist.
        var evalContext = await evaluator.GetContextAsync(profile.UserId, ct);
        var verdict = await evaluator.EvaluateAsync(evalContext, parsedForEngine, ct);

        if (verdict.Type == VerdictType.NonCompliant)
        {
            var reason = string.Join("; ", verdict.OffendingIngredients.Select(o => $"{o.Name}: {o.Reason}"));
            db.ImportRejections.Add(new ImportRejection
            {
                UserId = job.UserId,
                SourceUrl = job.SourceUrl,
                Reason = reason,
            });
            job.Status = ImportStatus.Rejected;
            job.Error = reason;
            job.CompletedAtUtc = DateTimeOffset.UtcNow;
            await db.SaveChangesAsync(ct);
            return;
        }

        // Upsert (dedupe on import).
        var existing = await db.Recipes
            .Include(r => r.Ingredients)
            .FirstOrDefaultAsync(r => r.UserId == job.UserId && r.SourceUrl == job.SourceUrl, ct);

        if (existing is not null)
            db.RecipeIngredients.RemoveRange(existing.Ingredients);

        var recipe = existing ?? new Recipe { UserId = job.UserId, SourceUrl = job.SourceUrl };
        recipe.Title = extracted.Title;
        recipe.PrepMinutes = extracted.PrepMinutes;
        recipe.CookMinutes = extracted.CookMinutes;
        recipe.OriginalServings = Math.Max(1, extracted.Servings);
        recipe.Steps = [.. extracted.Steps];
        recipe.Verdict = verdict.Type;
        recipe.RuleSetVersion = verdict.RuleSetVersion;
        recipe.ConflictSummary = verdict.OffendingIngredients
            .Select(o => $"{o.Name} ({o.Grams:0.#} g): {o.Reason}")
            .ToList();
        recipe.CreatedAtUtc = existing?.CreatedAtUtc ?? DateTimeOffset.UtcNow;

        foreach (var ri in recipeIngredients)
            recipe.Ingredients.Add(ri);

        if (existing is null)
            db.Recipes.Add(recipe);

        await db.SaveChangesAsync(ct); // assign recipe.Id

        // Permanent single-serving snapshot (core differentiator).
        await snapshots.CreateOrUpdateSnapshotAsync(recipe.Id, ct);

        job.Status = ImportStatus.Done;
        job.RecipeId = recipe.Id;
        job.CompletedAtUtc = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(ct);
    }

    private static void SetStatus(ImportJob job, ImportStatus status)
    {
        job.Status = status;
    }
}

/// <summary>Expected failure surfaced to the user with actionable guidance.</summary>
public sealed class ImportFailureException(string message, bool retryWithPaste = false) : Exception(message)
{
    public bool RetryWithPaste { get; } = retryWithPaste;
}
