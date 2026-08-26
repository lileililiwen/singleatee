# serving-conversion Specification

## Purpose
TBD - created by archiving change add-single-serving-conversion. Update Purpose after archive.
## Requirements
### Requirement: Class-based scaling rules
The system SHALL scale ingredient quantities by class: staples, vegetables, meat, dairy, and fats scale linearly with serving count; salt, sugar, soy sauce, spices, herbs, and seasonings SHALL scale non-linearly (sub-linear curve) so flavor intensity is preserved at reduced servings.

#### Scenario: Linear staple scaling
- **WHEN** a 4-serving recipe with 320g rice is scaled to 1 serving
- **THEN** rice becomes 80g

#### Scenario: Non-linear seasoning scaling
- **WHEN** a 4-serving recipe with 2 tsp salt is scaled to 1 serving
- **THEN** the result is more than 0.5 tsp (per pure division) per the sub-linear curve

#### Scenario: Scaling up works too
- **WHEN** a 1-serving recipe with 1 tsp paprika is scaled to 3 servings
- **THEN** paprika increases sub-linearly to less than 3 tsp

### Requirement: Quantity floors and display units
Scaled quantities SHALL respect minimum practical floors (e.g., ⅛ tsp / 1 g for seasonings) and be displayed in kitchen-practical units (tsp/tbsp/g) chosen per ingredient class.

#### Scenario: Floor applied
- **WHEN** a computed seasoning quantity falls below 0.125 tsp
- **THEN** it is floored to ⅛ tsp and flagged as "to taste"

### Requirement: Whole-item rounding for countables
Countable ingredients (eggs, shallots, chicken breasts) SHALL scale with whole-or-simple-fraction rounding (½, 1, 1½…) plus leftover guidance where a fraction is impractical.

#### Scenario: Half onion guidance
- **WHEN** scaling produces 0.5 onion
- **THEN** the display shows "½ onion (use half; store remainder)" or rounds per user preference

### Requirement: Persistent single-serving version
Every recipe in the library SHALL permanently store a computed single-serving version at import time; users MAY additionally re-scale interactively to 1/2/3/4 servings without altering the stored original.

#### Scenario: Auto snapshot on import
- **WHEN** an import completes successfully
- **THEN** a 1-serving scaled snapshot is persisted alongside the original serving data

#### Scenario: Interactive re-scale
- **WHEN** the user views a recipe and selects "3 servings"
- **THEN** all quantities re-render per class rules while the stored original remains unchanged

### Requirement: Scaling preserves compliance
Scaling MUST NOT alter ingredient identity, so a recipe's dietary verdict is invariant under any supported scaling.

#### Scenario: Verdict invariant under scaling
- **WHEN** a compliant recipe is scaled from 4 to 1 servings
- **THEN** its stored verdict remains unchanged

