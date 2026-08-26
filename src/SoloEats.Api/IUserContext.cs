using SoloEats.Domain;

namespace SoloEats.Api;

/// <summary>Resolves the current request's user and diet profile once per request.</summary>
public interface IUserContext
{
    /// <summary>Authenticated user id; null for anonymous requests.</summary>
    string? UserId { get; }

    /// <summary>The user's diet profile, or null when onboarding is incomplete.</summary>
    Task<DietProfile?> GetProfileAsync(CancellationToken ct = default);

    /// <summary>Canonical ingredient ids on the user's personal blacklist (empty when no profile).</summary>
    Task<IReadOnlyCollection<int>> GetBlacklistIngredientIdsAsync(CancellationToken ct = default);
}
