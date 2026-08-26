using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SoloEats.DietEngine;

namespace SoloEats.Infrastructure;

public static class ServiceCollectionExtensions
{
    /// <summary>Registers the DbContext factory, EF-backed providers, and overrides the engine's empty alias index.</summary>
    public static IServiceCollection AddSoloEatsData(this IServiceCollection services, string connectionString)
    {
        services.AddDbContextFactory<SoloEatsDbContext>(options =>
            options.UseNpgsql(connectionString));
        services.AddScoped<SoloEatsDbContext>(sp =>
            sp.GetRequiredService<IDbContextFactory<SoloEatsDbContext>>().CreateDbContext());

        services.AddSingleton<IAliasIndex, EfAliasIndex>();
        services.AddSingleton<IRuleSetProvider, EfRuleSetProvider>();
        services.AddScoped<SoloEats.Domain.IInventoryProvider, EfInventoryProvider>();

        // Billing-backed limits (replaces the free-tier stub).
        services.AddScoped<SoloEats.Domain.IEntitlementService, EntitlementService>();
        services.AddScoped<SoloEats.Domain.IUsageTracker, UsageTracker>();
        services.AddScoped<SoloEats.Domain.ISubscriptionLimits, SubscriptionLimits>();
        return services;
    }
}
