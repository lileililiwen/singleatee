using SoloEats.Domain;
using SoloEats.DietEngine;

namespace SoloEats.Infrastructure;

/// <summary>
/// Resolver decorator capturing unresolved names into the review queue (best-effort).
/// Evaluation semantics are unchanged — capture failures never affect callers.
/// </summary>
public sealed class CapturingAliasResolver(IIngredientResolver inner, IUnresolvedNameCapture capture)
    : IIngredientResolver
{
    public IngredientResolution Resolve(string name)
    {
        var result = inner.Resolve(name);
        if (result.Unresolved && !string.IsNullOrWhiteSpace(name))
            capture.Capture(name);
        return result;
    }
}
