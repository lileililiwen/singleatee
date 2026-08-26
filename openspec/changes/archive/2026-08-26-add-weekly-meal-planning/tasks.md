## 1. Candidate Pool

- [x] 1.1 Define plan domain model: `MealPlan`, `PlannedMeal`, `PlanSlot` (day/meal-type)
- [x] 1.2 Build candidate pool from library filtered by rule engine + blacklist
- [x] 1.3 Implement LLM candidate synthesis with deterministic validation and auto-import
- [x] 1.4 Nightly Hangfire job pre-building candidate pools per active user diet mode

## 2. Generator

- [x] 2.1 Implement purchase-unit/pack-size seed data (US/UK/EU variants)
- [x] 2.2 Implement waste/reuse scoring from pack leftovers across the week
- [x] 2.3 Implement greedy + local-search assembly with hard filters and soft score (macro fit, diversity bounds)
- [x] 2.4 Enforce horizon length by tier (3 vs 7 days) via `ISubscriptionLimits`

## 3. Shopping List

- [x] 3.1 Implement netting against inventory via `IInventoryProvider`
- [x] 3.2 Implement aggregation + aisle grouping with aisle seed taxonomy
- [x] 3.3 Incremental list update on meal swap; PDF export hook for Pro (wired in billing change)

## 4. Plan API & UI

- [x] 4.1 Endpoints: generate, get, regenerate, swap-meal, mark-cooked
- [x] 4.2 Weekly Planner page: calendar grid, per-meal diet-fit badges, daily macro bars, shopping list tab
- [x] 4.3 Mark-cooked flow decrementing fridge stock

## 5. Tests

- [x] 5.1 Unit tests: scoring function, netting arithmetic, diversity bounds
- [x] 5.2 Integration test: full generation on seeded profile+library+fridge fixture
- [x] 5.3 Property test: no generated plan violates hard constraints
