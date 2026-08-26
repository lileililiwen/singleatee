## 1. Scaling Engine

- [x] 1.1 Add `scalingClass` to ingredient taxonomy seed (linear vs non-linear, floors, display units)
- [x] 1.2 Implement power-curve scaling service with per-class k values and override table
- [x] 1.3 Implement quantity floors + "to taste" flags
- [x] 1.4 Implement countable rounding with leftover guidance strings

## 2. Persistence & API

- [x] 2.1 Add `RecipeServingSnapshot` entity; persist 1-serving snapshot on import completion
- [x] 2.2 Add `GET /api/recipes/{id}/servings?n=1|2|3|4` returning scaled quantities
- [x] 2.3 Backfill job for existing recipes

## 3. UI

- [x] 3.1 Serving selector on recipe detail view re-rendering quantities live
- [x] 3.2 Tooltip explaining non-linear seasoning scaling

## 4. Tests

- [x] 4.1 Property tests: linear classes scale exactly proportionally
- [x] 4.2 Curve tests: seasoning outputs between pure-division and original values for downscale
- [x] 4.3 Floor/rounding edge cases (tiny quantities, half eggs/onions)
