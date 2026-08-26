using System.Threading.Channels;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SoloEats.Domain;
using SoloEats.DietEngine;
using SoloEats.Infrastructure;

namespace SoloEats.Infrastructure;

public interface IUnresolvedNameCapture
{
    /// <summary>Best-effort capture; never throws, never blocks the caller.</summary>
    void Capture(string rawName);
}

/// <summary>
/// Background service batching unresolved-name captures into
/// UnresolvedIngredientName rows (dedupe by normalized name, increment on repeats).
/// Failures are swallowed — capture must never break the originating request.
/// </summary>
public sealed class UnresolvedNameCaptureQueue(
    IDbContextFactory<SoloEatsDbContext> factory,
    ILogger<UnresolvedNameCaptureQueue>? logger = null)
    : BackgroundService, IUnresolvedNameCapture
{
    private readonly Channel<(string Normalized, string Raw)> _channel =
        Channel.CreateBounded<(string, string)>(new BoundedChannelOptions(1_000) { SingleReader = true });

    public void Capture(string rawName)
    {
        if (string.IsNullOrWhiteSpace(rawName)) return;
        var normalized = AliasResolver.Normalize(rawName);
        if (normalized.Length < 2 || normalized.Length > 160) return;
        _channel.Writer.TryWrite((normalized, rawName.Trim()));
    }

    /// <summary>Drains everything currently queued synchronously (tests/admin tooling).</summary>
    public async Task<int> FlushPendingAsync(CancellationToken ct = default)
    {
        var flushed = 0;
        while (_channel.Reader.TryRead(out var item))
        {
            try
            {
                await UpsertAsync([item], ct);
                flushed++;
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                logger?.LogWarning(e, "Flush failed for {Name}", item.Normalized);
            }
        }
        return flushed;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var batch in ReadBatchesAsync(stoppingToken))
        {
            try
            {
                await UpsertAsync(batch, stoppingToken);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                logger?.LogWarning(e, "Unresolved-name capture batch failed ({Count} items)", batch.Count);
            }
        }
    }

    private async IAsyncEnumerable<List<(string Normalized, string Raw)>> ReadBatchesAsync(
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct)
    {
        while (await _channel.Reader.WaitToReadAsync(ct))
        {
            var batch = new List<(string, string)>();
            while (batch.Count < 50 && _channel.Reader.TryRead(out var item))
                batch.Add(item);
            yield return batch;
        }
    }

    private async Task UpsertAsync(List<(string Normalized, string Raw)> batch, CancellationToken ct)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        var names = batch.Select(b => b.Normalized).Distinct().ToList();
        var existing = await db.UnresolvedIngredientNames
            .Where(u => !u.Dismissed && names.Contains(u.NormalizedName))
            .ToDictionaryAsync(u => u.NormalizedName, ct);

        foreach (var group in batch.GroupBy(b => b.Normalized))
        {
            if (existing.TryGetValue(group.Key, out var row))
            {
                row.HitCount += group.Count();
                row.LastSeenUtc = DateTimeOffset.UtcNow;
                row.ExampleRaw = group.Last().Raw[..Math.Min(group.Last().Raw.Length, 256)];
            }
            else
            {
                db.UnresolvedIngredientNames.Add(new UnresolvedIngredientName
                {
                    NormalizedName = group.Key,
                    ExampleRaw = group.First().Raw[..Math.Min(group.First().Raw.Length, 256)],
                    HitCount = group.Count(),
                });
            }
        }
        await db.SaveChangesAsync(ct);
    }
}
