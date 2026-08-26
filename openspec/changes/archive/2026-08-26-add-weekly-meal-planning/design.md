## Context

The hardest feature: a constrained combinatorial optimization over the user's (small) recipe library. Library size at cold start may be <20 recipes, so candidate generation must synthesize suggestions too.

## Goals / Non-Goals

**Goals:**
- Deterministic constraint verification; LLM only for candidate generation/ranking.
- Sub-30s plan generation for typical libraries.

**Non-Goals:**
- Optimal-solution guarantees (heuristic quality bar).
- Snacks in v1; breakfast/lunch/dinner only per PRD.
- Family/multi-person portions.

## Decisions

1. **Two-phase generation:** (a) candidate meal pool = library recipes + LLM-suggested single-serving recipes validated by rule engine and auto-imported as candidates; (b) greedy + local-search assembly scoring `waste-reuse × diet-fit × macro-fit × diversity`, with hard constraints (diet compliance, blacklist) as filters, soft constraints in the score.
2. **Reuse modeled via "purchase units":** ingredients map to typical supermarket pack sizes (seed data); waste cost = leftover fraction of opened packs across the week. This makes "reuse" computable rather than vibes.
3. **Shopping list netting** is deterministic set arithmetic over canonical ingredient IDs — no LLM.
4. **Plan versioning:** each regeneration creates a new `MealPlan` revision; old ones retained (Pro can archive multiple plans).
5. **Free-tier 3-day length** enforced by truncating the horizon before generation (cheaper compute) not by post-hoc trimming.

## Risks / Trade-offs

- [Tiny recipe library yields repetitive plans] → LLM candidate synthesis with strict validation; encourage imports in empty-state UI.
- [Pack-size assumptions wrong per region] → seed US/UK/EU pack variants; editable later.
- [LLM candidates slow] → pre-generate candidate pools nightly via Hangfire for active users' diet modes.

## Migration Plan

Additive schema.

## Open Questions

- Should swaps preserve the rest of the week's shopping list stability? Default yes (minimal-delta swap).
