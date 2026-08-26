using Microsoft.Extensions.DependencyInjection;
using SoloEats.Domain;

namespace SoloEats.DietEngine;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddDietEngine(this IServiceCollection services)
    {
        services.AddSingleton<IAliasIndex, EmptyAliasIndex>();
        services.AddSingleton<IIngredientResolver, AliasResolver>();
        services.AddScoped<IDietaryRuleEngine, DietaryRuleEngine>();
        return services;
    }
}

/// <summary>Fallback index used when no catalog has been registered; resolves nothing.</summary>
internal sealed class EmptyAliasIndex : IAliasIndex
{
    public Ingredient? Find(string normalized) => null;
}
