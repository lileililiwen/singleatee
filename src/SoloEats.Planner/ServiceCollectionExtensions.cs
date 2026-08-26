using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using SoloEats.Importer;
using SoloEats.Importer.Conversions;

namespace SoloEats.Planner;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddSoloEatsPlanner(this IServiceCollection services)
    {
        services.AddMemoryCache();
        services.AddSingleton<PackSizeCatalog>();
        services.AddSingleton<SoloEats.DietEngine.ServingScaler>();
        services.AddScoped<ICandidatePoolProvider, CandidatePoolProvider>();
        services.AddScoped<ShoppingListBuilder>();
        services.AddScoped<StockService>();
        services.AddScoped<PlanService>();
        services.AddScoped<SnackCandidateService>();
        services.AddScoped<SideRecommender>();

        // LLM synthesis is optional: only wired when the client reports IsConfigured.
        services.AddScoped<LlmRecipeSynthesizer>();
        services.AddScoped<PlanGenerator>(sp =>
            new PlanGenerator(
                sp.GetRequiredService<Microsoft.EntityFrameworkCore.IDbContextFactory<SoloEats.Infrastructure.SoloEatsDbContext>>(),
                sp.GetRequiredService<ICandidatePoolProvider>(),
                sp.GetRequiredService<SoloEats.Domain.ISubscriptionLimits>(),
                sp.GetRequiredService<PackSizeCatalog>(),
                sp.GetRequiredService<ShoppingListBuilder>(),
                sp.GetRequiredService<LlmRecipeSynthesizer>()));
        return services;
    }
}
