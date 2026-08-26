## Why

Every feature in SoloEats (recipe import validation, menu planning, fridge alerts) depends on machine-readable rules for the 7 supported dietary patterns. Without a single rule engine, compliance logic would be duplicated and inconsistent across features.

## What Changes

- Introduce a `DietaryRuleEngine` domain service in C# that evaluates ingredient lists against a diet mode's rules.
- Encode built-in rule sets for 7 modes: Standard, Mediterranean, Keto, Vegetarian, Vegan, Gluten-free, Low-FODMAP.
- Each rule set defines: forbidden-ingredient blacklist, priority-ingredient whitelist, macronutrient preferences (carb/fat/protein ranges).
- Support ingredient matching via canonical ingredient taxonomy (aliases, categories) so "scallion" / "green onion" resolve identically.
- Return structured verdicts: `Compliant`, `MinorConflict(list of offending ingredients + severity)`, `NonCompliant(reasons)`.

## Capabilities

### New Capabilities
- `dietary-rule-engine`: Rule data model, 7 built-in diet rule sets, ingredient taxonomy/alias resolution, and verdict evaluation API used by all other features.

### Modified Capabilities

## Impact

- New C# class library project `SoloEats.Domain` / `SoloEats.DietEngine`.
- New EF Core entities: `DietMode`, `DietRule`, `Ingredient`, `IngredientAlias`.
- Seed data for ~300 common ingredients with aliases and category tags.
- No user-facing UI; consumed by recipe-import, meal-planning, and fridge features.
