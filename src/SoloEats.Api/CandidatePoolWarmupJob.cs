using Microsoft.EntityFrameworkCore;
using SoloEats.Domain;
using SoloEats.Infrastructure;
using SoloEats.Planner;

namespace SoloEats.Api;

/// <summary>
/// Nightly warm-up: pre-builds candidate pools for users with an active diet profile so
/// plan generation starts from a hot cache. No-op without Hangfire (pools build lazily).
/// </summary>
public class CandidatePoolWarmupJob(
    IDbContextFactory<SoloEatsDbContext> factory,
    ICandidatePoolProvider candidates,
    ILogger<CandidatePoolWarmupJob>? logger = null)
{
    public async Task RunAsync(CancellationToken? ct = null)
    {
        var token = ct ?? CancellationToken.None;
        await using var db = await factory.CreateDbContextAsync(token);
        var userIds = await db.DietProfiles.AsNoTracking()
            .Select(p => p.UserId)
            .ToListAsync(token);

        foreach (var userId in userIds)
        {
            try
            {
                await candidates.GetCandidatesAsync(userId, token);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                logger?.LogWarning(e, "Candidate warm-up failed for {UserId}", userId);
            }
        }
        logger?.LogInformation("Warmed candidate pools for {Count} users", userIds.Count);
    }
}
