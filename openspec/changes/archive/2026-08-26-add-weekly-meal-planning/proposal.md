## Why

The monetization core: generating a sustainable 7-day menu for one that simultaneously satisfies diet compliance, single-serving practicality, ingredient reuse, and nutritional balance — then consolidating the shopping list by supermarket aisle.

## What Changes

- Add a plan generator producing a 7-day menu (breakfast/lunch/dinner) from: user profile, recipe library, fridge inventory, and rule engine.
- Four simultaneous constraints enforced: (1) 100% diet-pattern match, (2) single-serving quick recipes, (3) cross-day ingredient reuse to minimize waste, (4) nutritional balance without monotony.
- Output: per-meal diet-fit indicators, basic macro stats (protein/carbs/fat), and a consolidated shopping list grouped by supermarket aisle/category, netting out existing stock.
- Plan persistence with regenerate/swap-meal actions; "mark cooked" decrements inventory.
- Free tier limited to 3-day plans (enforced via subscription limits).

## Capabilities

### New Capabilities
- `weekly-meal-planning`: Plan generation with four-constraint satisfaction, macro statistics, aisle-grouped shopping list generation netting inventory, plan persistence and meal swapping.

### Modified Capabilities

## Impact

- New `SoloEats.Planner` project; entities `MealPlan`, `PlannedMeal`, `ShoppingListItem`.
- Heavy consumer of `dietary-rule-engine`, `serving-conversion`, `fridge-inventory`; gated by `subscription-billing`.
- LLM used for candidate ranking/diversity, deterministic engine for constraint verification.
