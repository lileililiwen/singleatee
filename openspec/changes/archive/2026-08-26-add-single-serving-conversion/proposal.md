## Why

Recipes default to 2–4 servings; simple division ruins seasoning balance. Precise single-serving conversion — with non-linear scaling for salt, sugar, spices, and seasonings — is a key differentiator and must be applied to every imported recipe.

## What Changes

- Add a serving-scaling engine that converts any recipe to 1/2/3/4 servings.
- Ingredient classes scale differently: staples/vegetables/meat/fats linearly; salt, sugar, soy sauce, spices, and seasonings non-linearly (square-root-style curve) to preserve flavor at low quantities.
- Every imported recipe permanently stores a computed single-serving version alongside the original.
- Minimum-quantity floors (e.g., not less than ⅛ tsp / 1 g) with "use one whole item" guidance for countable items (1 egg, ½ onion).

## Capabilities

### New Capabilities
- `serving-conversion`: Scaling engine with per-class linear/non-linear rules, quantity floors, whole-item rounding for countables, persistent single-serving snapshots, and interactive re-scaling.

### Modified Capabilities

## Impact

- New `ScalingService` in `SoloEats.DietEngine` or sibling project.
- Extends `RecipeIngredient` model with `scalingClass` and stored 1-serving snapshot entity.
- Consumed by recipe library UI and weekly meal planning.
