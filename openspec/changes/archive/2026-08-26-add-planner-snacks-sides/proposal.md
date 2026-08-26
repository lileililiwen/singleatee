## Why

Breakfast/lunch/dinner-only plans leave real hunger uncovered, pushing users back to takeout — the exact behavior the product replaces. Snack slots and side-dish suggestions raise daily-plan completeness and increase ingredient-reuse surface (sides consume leftover pack fractions).

## What Changes

- Plans gain optional snack slots (morning/afternoon) and side-dish attachments to dinner meals.
- Snacks draw from a lightweight snack candidate set (compliant library recipes tagged `snack` + taxonomy-derived simple combos: fruit + nuts, yogurt + berries).
- Sides are suggested per dinner from shared-ingredient candidates already in that week's plan (waste-first), each with a one-click add.
- Both features are plan-level toggles persisted on the MealPlan; default off for existing users, opt-in during generation.
- Macro totals include snacks/sides; shopping list netting unchanged (same arithmetic over more meals).

## Capabilities

### New Capabilities
- `planner-snacks-sides`: snack slot generation, snack candidate sourcing, dinner side-dish suggestions driven by reuse scoring, plan toggles, and macro/list integration.

### Modified Capabilities
- `weekly-meal-planning`: slot model extends beyond 3 fixed meal types; diversity/repeat caps and scoring must account for the new slot kinds.

## Impact

- `MealPlan` gains `IncludeSnacks` flag; `PlannedMeal.Type` gains SnackMorning/SnackAfternoon/Side values.
- Generator: slot layout becomes dynamic; scoring weights unchanged.
- Shopping list: no algorithm change (already aggregates by recipe ids).
- UI: planner grid renders variable rows.

## Non-goals

- Full recipe creation for snacks (taxonomy-derived combos are sufficient v1).
- Beverage tracking.
