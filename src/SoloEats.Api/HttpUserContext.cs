using Microsoft.EntityFrameworkCore;
using SoloEats.Domain;
using SoloEats.Infrastructure;

namespace SoloEats.Api;

public class HttpUserContext(IHttpContextAccessor accessor, IDbContextFactory<SoloEatsDbContext> factory)
    : IUserContext
{
    public string? UserId =>
        accessor.HttpContext?.User.FindFirst("sub")?.Value
        ?? accessor.HttpContext?.User.Identity?.Name;

    public async Task<DietProfile?> GetProfileAsync(CancellationToken ct = default)
    {
        if (UserId is null) return null;
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.DietProfiles.FirstOrDefaultAsync(p => p.UserId == UserId, ct);
    }

    public async Task<IReadOnlyCollection<int>> GetBlacklistIngredientIdsAsync(CancellationToken ct = default)
    {
        if (UserId is null) return Array.Empty<int>();
        await using var db = await factory.CreateDbContextAsync(ct);
        return await db.ProfileBlacklistItems
            .Where(i => i.UserId == UserId)
            .Select(i => i.IngredientId)
            .ToListAsync(ct);
    }
}
