using SoloEats.Domain;

namespace SoloEats.DietEngine;

/// <summary>Implemented by caches that can drop their lookup state (e.g., after taxonomy edits).</summary>
public interface IAliasIndexInvalidator
{
    /// <summary>Drops cached lookups; the next access reloads from the source of truth.</summary>
    void Invalidate();
}
