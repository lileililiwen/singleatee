## 1. Model & Slots

- [ ] 1.1 Extend `MealType` enum (SnackMorning, SnackAfternoon, Side); `MealPlan.IncludeSnacks` flag + migration
- [ ] 1.2 Refactor generator slot layout to per-plan slot list; generalize adjacency/repeat rules
- [ ] 1.3 Unique index update for new types

## 2. Snack Candidates

- [ ] 2.1 Taxonomy-derived combo builder (diet-filtered, pack-fraction grams) producing virtual candidates
- [ ] 2.2 Engine validation of combos; persistence on plan-add via existing auto-import path
- [ ] 2.3 Snack scoring weight + daily-energy budget filter vs calorie target

## 3. Sides

- [ ] 3.1 Read-time side recommender: open-pack overlap ranking, compliance filter, calorie headroom filter
- [ ] 3.2 Add-side endpoint creating a Side planned meal; shopping-list rebuild hook

## 4. UI & API

- [ ] 4.1 Generate request accepts `includeSnacks`; planner grid renders variable rows
- [ ] 4.2 Dinner side-suggestion UI with one-click add

## 5. Tests

- [ ] 5.1 Unit tests: combo derivation per diet mode, side ranking by overlap, snack energy budget
- [ ] 5.2 Property tests: hard constraints hold with snacks/sides enabled; legacy shape when disabled
- [ ] 5.3 Integration: add-side updates macros and netted shopping list
