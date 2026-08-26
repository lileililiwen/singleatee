## 1. Solution & Domain Setup

- [x] 1.1 Create .NET 8 solution with projects `SoloEats.Domain`, `SoloEats.DietEngine`, `SoloEats.Infrastructure`, `SoloEats.Tests`
- [x] 1.2 Define entities: `DietMode`, `DietRuleSet` (versioned), `Ingredient`, `IngredientAlias`, `MacroPreference`
- [x] 1.3 Add EF Core configuration + PostgreSQL provider and initial migration

## 2. Rule Seed Data

- [x] 2.1 Author JSON seed files for 7 diet modes (blacklist, whitelist, macro ranges)
- [x] 2.2 Seed ~300 canonical ingredients with categories and aliases (US/UK variants)
- [x] 2.3 Implement idempotent seeding on startup with rule-set version stamping

## 3. Evaluation Engine

- [x] 3.1 Implement alias resolver (normalized lookup, `Unresolved` fallback)
- [x] 3.2 Implement verdict evaluation (`Compliant` / `MinorConflict` / `NonCompliant`) with weight-based severity thresholds
- [x] 3.3 Implement macro preference check with `Inside`/`Near`/`Outside` result
- [x] 3.4 Expose `IDietaryRuleEngine.EvaluateAsync(dietMode, ingredients)` via DI

## 4. Tests

- [x] 4.1 Unit tests: alias resolution, each diet mode blacklist hit/miss, severity thresholds
- [x] 4.2 Unit tests: macro range boundaries (inside/near/outside)
- [x] 4.3 Golden tests: one compliant + one violating recipe per diet mode
