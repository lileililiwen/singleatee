## Why

The seven built-in modes cover the mainstream; long-tail diets (pescatarian, low-histamine, dairy-free-with-eggs, halal/kosher-style) are a high-intent, underserved segment and a natural Pro differentiator. The rule engine already stores rules as data — user-defined modes are an authorization + UI layer on top.

## What Changes

- Pro users MAY create custom diet modes: a name plus blacklist/whitelist/limit rules selected from the ingredient taxonomy (same rule kinds as built-ins).
- Custom modes participate everywhere built-in modes do: import validation, substitution verification, plan generation, fridge alerts.
- Custom modes are versioned like built-ins; editing creates a new active version so stored verdicts keep provenance.
- Free users see the feature with an upgrade prompt; existing subscriptions unchanged.

## Capabilities

### New Capabilities
- `custom-diet-modes`: CRUD for user-defined rule sets, validation limits, versioning, integration into all evaluation paths, and Pro gating.

### Modified Capabilities
- `user-diet-profile`: profile's `Mode` currently references only built-in DietMode enum values; MUST widen to reference either a built-in mode or a custom mode owned by the user.

## Impact

- Schema: `CustomDietMode` + `CustomDietRule` tables; `DietProfile.CustomModeId` nullable FK.
- Engine: `IRuleSetProvider` gains user-scope resolution (`GetActiveRuleSetAsync(mode, userId)` overload or composite provider).
- All evaluation call sites pass userId context (they already resolve profiles).
- Plan generator candidate pool keys include custom-mode identity in cache keys.

## Non-goals

- Sharing/publishing custom modes between users (future marketplace idea).
- Macro preference editing in v1 (built-in macro defaults apply; editable in v2).
