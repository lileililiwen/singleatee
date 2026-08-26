## Context

The generator's fixed `day*3+type` slot arithmetic is the main coupling to unwind. Making slots a per-plan list unblocks snacks/sides and any future meal-type additions.

## Goals / Non-Goals

**Goals:**
- Slot layout driven by data (plan toggles), not arithmetic.
- Snack candidates require no new recipe-authoring burden.

**Non-Goals:**
- Calorie-splitting science for snack sizing — fixed sensible ranges (100–250 kcal) filtered by remaining daily budget.

## Decisions

1. **`PlannedMeal.Type` extended enum + `MealPlan.IncludeSnacks`; slot list built from toggles.** Local-search indexes become slot-list positions; adjacency rule generalizes to "same type, adjacent day".
2. **Snack combos as virtual recipes:** synthesized in-memory candidates (taxonomy items with gram amounts from pack-size catalog fractions), validated by the engine like everything else; persisted as real recipes only when added to a plan (auto-import path already exists).
3. **Side suggestions are read-time recommendations**, not generated slots: rank same-week ingredients by open-pack overlap, propose 1-serving pairings; adding creates a real planned meal of type Side.
4. **Scoring unchanged** except snack slots use a lighter macro weight (they're filler, not anchors).

## Risks / Trade-offs

- [Virtual recipes clutter the library] → only plan-added combos persist, titled "Snack: …", deletable like any recipe.
- [Side suggestions push over calorie targets] → suggestions filtered out when projected day total exceeds target +15%.

## Migration Plan

New enum values + nullable flag; existing plans default to legacy shape. No data migration beyond column adds.

## Open Questions

- Should sides count toward the repeat cap? Default yes with cap 3 for sides specifically.
