namespace SoloEats.Domain;

/// <summary>
/// Subscription limit contract consumed by gated features.
/// Stubbed in this change (free-tier behavior for all users); the billing change replaces the implementation.
/// </summary>
public interface ISubscriptionLimits
{
    /// <summary>Whether the user may switch their dietary pattern now.</summary>
    ValueTask<LimitDecision> CheckPatternSwitchAsync(string userId, CancellationToken ct = default);

    /// <summary>Records that a pattern switch happened (advances usage counters).</summary>
    Task RecordPatternSwitchAsync(string userId, CancellationToken ct = default);

    /// <summary>Maximum meal-plan horizon in days (3 for Free, 7 for Pro).</summary>
    ValueTask<int> GetMaxPlanDaysAsync(string userId, CancellationToken ct = default);

    /// <summary>Remaining URL imports in the rolling 24-hour window (int.MaxValue for Pro).</summary>
    ValueTask<int> RemainingImportsAsync(string userId, CancellationToken ct = default);

    /// <summary>Records one URL import against the rolling window.</summary>
    ValueTask RecordImportAsync(string userId, CancellationToken ct = default);
}

public sealed record LimitDecision(bool Allowed, string Reason, int SwitchesRemainingInWindow);
