using Microsoft.EntityFrameworkCore;
using SoloEats.Infrastructure;

namespace SoloEats.Tests;

/// <summary>Shared in-memory DbContext factory for pipeline/scaling tests.</summary>
public sealed class SingleDbContextFactory(DbContextOptions<SoloEatsDbContext> options)
    : IDbContextFactory<SoloEatsDbContext>
{
    public SoloEatsDbContext CreateDbContext() => new(options);
    public Task<SoloEatsDbContext> CreateDbContextAsync(CancellationToken ct = default) =>
        Task.FromResult(CreateDbContext());
}
