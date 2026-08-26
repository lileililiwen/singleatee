using Hangfire;
using SoloEats.Importer;

namespace SoloEats.Api;

/// <summary>Queues import jobs via Hangfire when a background server is configured.</summary>
public sealed class HangfireImportJobQueue : IImportJobQueue
{
    public Task EnqueueAsync(Guid jobId, CancellationToken ct = default)
    {
        BackgroundJob.Enqueue<RecipeImportPipeline>(pipeline => pipeline.RunAsync(jobId, CancellationToken.None));
        return Task.CompletedTask;
    }
}
