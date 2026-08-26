using Microsoft.Extensions.DependencyInjection;
using SoloEats.Importer.Discovery;

namespace SoloEats.Importer;

public static class DiscoveryServiceCollectionExtensions
{
    /// <summary>Registers SEO discovery services (search client, crawl guard, indexer).</summary>
    public static IServiceCollection AddSoloEatsDiscovery(this IServiceCollection services, Action<DiscoveryOptions>? configure = null, Action<WebSearchOptions>? configureSearch = null)
    {
        if (configure is not null) services.Configure(configure);
        if (configureSearch is not null) services.Configure(configureSearch);

        services.AddHttpClient("crawl");
        services.AddHttpClient<GoogleCustomSearchClient>();
        services.AddHttpClient<OffClient>();
        services.AddSingleton<IProductLookup>(sp => sp.GetRequiredService<OffClient>());
        services.AddSingleton<WebSearchOptions>(sp =>
            Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions
                .GetRequiredService<Microsoft.Extensions.Options.IOptions<WebSearchOptions>>(sp).Value);
        services.AddSingleton<IWebSearchClient>(sp => sp.GetRequiredService<GoogleCustomSearchClient>());
        services.AddSingleton<CrawlGuard>();
        services.AddSingleton<DiscoveryOptions>(sp =>
            Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions
                .GetRequiredService<Microsoft.Extensions.Options.IOptions<DiscoveryOptions>>(sp).Value);
        services.AddScoped<RecipeDiscoveryService>();
        services.AddScoped<BarcodeLookupService>();
        return services;
    }
}
