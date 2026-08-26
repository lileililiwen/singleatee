## 1. Domain & Schema

- [x] 1.1 `CustomDietMode` (UserId, Name≤40, Version, IsActive) + `CustomDietRule` (Kind, IngredientId/Category, ThresholdGrams, Reason) + EF config + migration
- [x] 1.2 `DietProfile.CustomModeId` nullable FK; effective-mode resolver on `IUserContext`

## 2. Provider & Engine Integration

- [x] 2.1 Composite `IRuleSetProvider`: built-in → user-scoped custom projection, cached per version
- [x] 2.2 Pass userId through evaluation call sites (import pipeline, substitutions, planner pool, fridge alerts)
- [x] 2.3 Cache-key updates for candidate pools (`custom:{id}:v{version}`)

## 3. API

- [x] 3.1 CRUD `/api/diets/custom` with Pro gate (402), 5-mode quota, whitelist∩blacklist validation
- [x] 3.2 Profile PUT accepts `customModeId`; switch-limit checks apply
- [x] 3.3 Settings UI: custom mode editor (rule builder) + selector integration

## 4. Tests

- [x] 4.1 Unit tests: projection to DietRuleSet, versioning-on-edit, quota, contradiction validation
- [x] 4.2 Integration: import + plan + fridge alerts all honor an active custom mode
- [x] 4.3 Ownership tests: foreign mode id → 404; free create → 402
