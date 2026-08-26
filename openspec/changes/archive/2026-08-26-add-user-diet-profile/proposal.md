## Why

The PRD makes the diet profile a one-time global setup: every feature (import validation, planning, fridge alerts) must automatically adapt to it. This is the user-facing layer on top of the dietary rule engine.

## What Changes

- Add authenticated user accounts and a `DietProfile` aggregate.
- Profile fields: single-choice dietary pattern, ingredient blacklist (allergies/avoid list), daily calorie target, preference tag (High-protein / Fat loss / Maintenance).
- First-run onboarding flow that gates all other features until a profile exists.
- All feature queries resolve the active profile server-side; no per-request diet selection in v1.

## Capabilities

### New Capabilities
- `user-diet-profile`: Account-scoped dietary profile storage, onboarding gate, blacklist management, calorie/preference settings, and profile-driven adaptation contract for other features.

### Modified Capabilities

## Impact

- New `SoloEats.Api` endpoints (`/api/me/profile`), auth (ASP.NET Identity + JWT).
- New EF entities: `User`, `DietProfile`, `ProfileBlacklistItem`.
- Free tier limits users to one dietary pattern (enforced here; see subscription change).
