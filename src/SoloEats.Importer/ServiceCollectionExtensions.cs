using Microsoft.Extensions.DependencyInjection;
using SoloEats.Importer.Conversions;
using SoloEats.Importer.Extraction;
using SoloEats.Importer.Fetching;

namespace SoloEats.Importer;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddSoloEatsImporter(this IServiceCollection services, Action<LlmOptions>? configureLlm = null)
    {
        if (configureLlm is not null)
            services.Configure(configureLlm);
        // OpenAiCompatibleLlmClient consumes the raw options object.
        services.AddSingleton(sp => sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<LlmOptions>>().Value);

        services.AddHttpClient<IRecipePageFetcher, HttpRecipePageFetcher>();
        services.AddHttpClient<OpenAiCompatibleLlmClient>();

        services.AddSingleton<IRecipeExtractor, SchemaOrgExtractor>();
        services.AddSingleton<ILlmClient>(sp => sp.GetRequiredService<OpenAiCompatibleLlmClient>());
        services.AddSingleton<IRecipeTextExtractor, LlmRecipeExtractor>();
        // Explicit factory: DI's optional-parameter handling must not bypass the default seed tables.
        services.AddSingleton(_ => new UnitConversionService());
        services.AddSingleton<SoloEats.DietEngine.ServingScaler>();
        services.AddScoped<Scaling.ServingSnapshotService>();
        services.AddScoped<SubstitutionService>();
        services.AddScoped<RecipeImportPipeline>();

        // Default queue: inline execution. Override with HangfireImportJobQueue when a
        // Hangfire server is configured (see Api registration).
        services.AddScoped<IImportJobQueue, InlineImportJobQueue>();
        return services;
    }
}
