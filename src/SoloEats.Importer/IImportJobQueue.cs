using SoloEats.Domain;

namespace SoloEats.Importer;

/// <summary>Queues an import job for background processing.</summary>
public interface IImportJobQueue
{
    Task EnqueueAsync(Guid jobId, CancellationToken ct = default);
}

/// <summary>
/// Executes jobs inline (same request). Used in tests and as the fallback when no
/// Hangfire server is configured; keeps POST /import deterministic.
/// </summary>
public sealed class InlineImportJobQueue(RecipeImportPipeline pipeline) : IImportJobQueue
{
    public Task EnqueueAsync(Guid jobId, CancellationToken ct = default) =>
        pipeline.RunAsync(jobId, ct);
}
