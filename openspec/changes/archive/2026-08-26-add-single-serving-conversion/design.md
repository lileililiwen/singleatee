## Context

Pure domain logic; no external services. The quality of this feature is a marketing claim ("not just divide by 2"), so the curve must be defensible and tunable.

## Goals / Non-Goals

**Goals:**
- Deterministic, unit-testable scaling with tunable curve parameters.
- Zero impact on dietary verdicts.

**Non-Goals:**
- Per-user taste calibration (future Pro idea).
- Baking-precision chemistry (yeast ratios etc.) beyond the same curves.

## Decisions

1. **Sub-linear scaling via power curve `q_scaled = q_orig × (target/orig)^k`**, k=0.5 for seasonings/salt/sugar, k=1.0 for everything else. Alternatives: step tables (harder to tune), pure linear (ruins flavor — the exact complaint in the PRD).
2. **Scaling class assigned from ingredient taxonomy category + explicit overrides seed** (e.g., sugar is `sweetener` but scales non-linearly like spices; water/broth stay linear even though "seasoning-adjacent" items like stock concentrate do not).
3. **Floors and practical units as seed config per class**, not magic numbers in code.
4. **Snapshot stored as serialized quantity list** (`RecipeServingSnapshot`) rather than duplicating rows — originals remain source of truth.

## Risks / Trade-offs

- [k=0.5 too aggressive for some spices (chili heat)] → per-subclass override table; start uniform, tune from feedback.
- [Users distrust non-obvious numbers] → UI shows "why": tooltip explaining seasoning scaling.

## Migration Plan

Backfill snapshots for existing recipes via one-off Hangfire job after deploy.

## Open Questions

- Whether stock/water should scale at k between 0.75–1.0 for braises — needs recipe testing.
