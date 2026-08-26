# dietary-rule-engine Specification

## Purpose
TBD - created by archiving change add-dietary-rule-engine. Update Purpose after archive.
## Requirements
### Requirement: Built-in rule sets for seven dietary modes
The system SHALL provide built-in, versioned rule sets for exactly seven dietary modes: Standard, Mediterranean, Keto, Vegetarian, Vegan, Gluten-free, and Low-FODMAP. Each rule set MUST define a forbidden-ingredient blacklist, a priority-ingredient whitelist, and macronutrient preferences (target ranges for carbohydrate/fat/protein share of daily energy).

#### Scenario: Keto rule set content
- **WHEN** the Keto rule set is loaded
- **THEN** it blacklists grains, potatoes, sugar, and legumes, and specifies low-carb / high-fat / moderate-protein macro preferences

#### Scenario: Mediterranean rule set content
- **WHEN** the Mediterranean rule set is loaded
- **THEN** it whitelists fish, olive oil, legumes, fruits and vegetables, and limits red meat and processed foods

#### Scenario: Vegan excludes all animal derivatives
- **WHEN** an ingredient list containing honey is evaluated against the Vegan rule set
- **THEN** the verdict is `MinorConflict` or `NonCompliant` identifying honey as an animal-derived ingredient

### Requirement: Ingredient taxonomy with alias resolution
The system SHALL maintain an ingredient taxonomy where each canonical ingredient has a category (meat, staple, vegetable, fruit, dairy, fat, spice, seasoning, sweetener, additive) and one or more aliases, so that regional naming variants resolve to the same canonical ingredient before evaluation.

#### Scenario: Alias normalization
- **WHEN** "green onion" is resolved
- **THEN** it maps to the same canonical ingredient as "scallion"

#### Scenario: Unknown ingredient
- **WHEN** an ingredient name cannot be resolved to any canonical ingredient
- **THEN** the engine returns an `Unresolved` flag for that ingredient instead of silently passing

### Requirement: Compliance verdict evaluation
Given a diet mode and a list of parsed ingredients (name, quantity in grams, optional category), the engine SHALL return a verdict of `Compliant`, `MinorConflict`, or `NonCompliant`, together with the specific offending ingredients, matched rule references, and human-readable reasons.

#### Scenario: Fully compliant recipe
- **WHEN** a grilled-salmon-and-greens ingredient list is evaluated against Mediterranean rules
- **THEN** the verdict is `Compliant` with no offending ingredients

#### Scenario: Minor conflict
- **WHEN** a Vegetarian recipe contains 5g of fish sauce
- **THEN** the verdict is `MinorConflict` listing fish sauce with its quantity

#### Scenario: Major non-compliance
- **WHEN** a Keto evaluation finds wheat flour as a primary ingredient by weight
- **THEN** the verdict is `NonCompliant` citing the grain blacklist rule

### Requirement: Macronutrient preference check
The engine SHALL evaluate a recipe's computed macronutrient split against the diet mode's macro preferences and report whether it falls inside, near (within tolerance), or outside the target range.

#### Scenario: Keto macro check
- **WHEN** a recipe derives 15% of energy from carbohydrates against a Keto target of <10% ±5%
- **THEN** the macro result is reported as `Near` rather than `Outside`

### Requirement: Rule set versioning
Rule sets SHALL be versioned so that stored verdicts record which rule-set version produced them, and re-evaluation can be triggered when a rule set is updated.

#### Scenario: Verdict records rule version
- **WHEN** any compliance verdict is persisted
- **THEN** it stores the rule-set version identifier used at evaluation time

