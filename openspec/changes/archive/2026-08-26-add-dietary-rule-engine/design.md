## Context

Greenfield .NET 8 solution. The rule engine is the first capability built; recipe import, planning, and fridge features all consume it. Rules must be data, not code, so they can be tuned without redeployment.

## Goals / Non-Goals

**Goals:**
- Deterministic, testable compliance evaluation (no LLM in the hot path).
- Ingredient matching robust to regional English variants (US/UK naming).
- Rule data editable via seed files and later via admin tooling.

**Non-Goals:**
- User-defined custom diet modes (future).
- Full nutrition database integration (only macro split estimation).
- Multilingual ingredient matching beyond English.

## Decisions

1. **Rules as versioned seed data (JSON → EF Core tables), not hardcoded enums.**
   - Alternative: C# strategy classes per diet. Rejected because tuning blacklists would require redeploys and verdict provenance would be weaker.
2. **Deterministic matcher + optional LLM fallback for unresolved ingredients.**
   - Core matching is exact/normalized alias lookup (fast, free, testable). Unresolved names MAY be classified by an LLM call and cached back into the taxonomy.
3. **Verdict severity model:** `NonCompliant` when a blacklisted primary ingredient (>10% of weight or top-3 by weight) matches; `MinorConflict` for trace/garnish-level matches or borderline items (e.g., honey for vegans); `Compliant` otherwise.
   - Rationale: PRD requires 3 result tiers; weight-based thresholds avoid rejecting a dish for a pinch of parsley.
4. **Macro estimation from per-100g nutrition approximations stored on canonical ingredients**, not a full USDA import in v1.
5. **Project layout:** `SoloEats.Domain` (entities), `SoloEats.DietEngine` (evaluation service), consumed via DI interface `IDietaryRuleEngine`.

## Risks / Trade-offs

- [Taxonomy gaps cause false `Unresolved`] → cache LLM resolutions, weekly review job to promote frequent unresolved names into the taxonomy.
- [Low-FODMAP serving-size dependence] → FODMAP rules encode per-serving gram thresholds; conversion feature runs before evaluation where possible.

## Migration Plan

Seed on startup (`DotNetMigrations`/EF migrations with idempotent seeding). Rollback = revert migration; no user data depends on rule versions yet.

## Open Questions

- Exact Low-FODMAP threshold table source (Monash approximations) — confirm licensing-safe approximation before launch.
