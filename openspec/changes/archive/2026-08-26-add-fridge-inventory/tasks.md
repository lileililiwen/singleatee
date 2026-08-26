## 1. Domain & API

- [x] 1.1 Add `StockItem` entity (canonical ingredient FK, quantity g/ml, expiry, location) + EF config
- [x] 1.2 Implement fridge CRUD API with taxonomy search-as-you-type
- [x] 1.3 Implement expiry bucket computation and conflict-alert endpoint reusing rule engine
- [x] 1.4 Implement "mark cooked" quantity decrement endpoint

## 2. UI

- [x] 2.1 Fridge page: item list grouped by expiry bucket, add/edit/delete flows, quick-add recents
- [x] 2.2 Conflict alert banners with use-up/avoid/substitute guidance

## 3. Planner Contract

- [x] 3.1 Expose `IInventoryProvider` interface returning stock items + priority flags for the planner
- [x] 3.2 Integration tests for provider output shape consumed by weekly-meal-planning

## 4. Tests

- [x] 4.1 Unit tests: expiry buckets, decrement edge cases (partial, zero, multiple matches)
- [x] 4.2 Integration tests: conflict alerts for diet-mode and blacklist hits
