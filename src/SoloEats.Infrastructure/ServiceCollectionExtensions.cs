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

        services.AddSingleton<EfAliasIndex>();
        services.AddSingleton<IAliasIndex, EfAliasIndex>(sp => sp.GetRequiredService<EfAliasIndex>());
        services.AddSingleton<DietEngine.IAliasIndexInvalidator, EfAliasIndex>(sp => sp.GetRequiredService<EfAliasIndex>());
        services.AddSingleton<CompositeRuleSetProvider>();
        services.AddSingleton<IRuleSetProvider>(sp => sp.GetRequiredService<CompositeRuleSetProvider>());

        // Resolver decorator capturing unresolved names for the review queue.
        services.AddSingleton<UnresolvedNameCaptureQueue>();
        services.AddSingleton<IUnresolvedNameCapture>(sp => sp.GetRequiredService<UnresolvedNameCaptureQueue>());
        // BISECT-DISABLED services.AddHostedService(sp => sp.GetRequiredService<UnresolvedNameCaptureQueue>());
        // Decorator: resolve the INNER resolver by concrete type so the
        // IIngredientResolver -> CapturingAliasResolver -> IIngredientResolver cycle is broken.
        services.AddSingleton<SoloEats.DietEngine.AliasResolver>();
        services.AddSingleton<CapturingAliasResolver>(sp => new CapturingAliasResolver(
            sp.GetRequiredService<SoloEats.DietEngine.AliasResolver>(),
            sp.GetRequiredService<IUnresolvedNameCapture>()));
        services.AddSingleton<SoloEats.DietEngine.IIngredientResolver>(sp => sp.GetRequiredService<CapturingAliasResolver>());

        services.AddScoped<SoloEats.Domain.IInventoryProvider, EfInventoryProvider>();

        // User compliance facade so all features honor custom diet modes uniformly.
        services.AddScoped<UserComplianceEvaluator>();

        // Billing-backed limits (replaces the free-tier stub).
        services.AddScoped<SoloEats.Domain.IEntitlementService, EntitlementService>();
        services.AddScoped<SoloEats.Domain.IUsageTracker, UsageTracker>();
        services.AddScoped<SoloEats.Domain.ISubscriptionLimits, SubscriptionLimits>();
        return services;
    }
}
