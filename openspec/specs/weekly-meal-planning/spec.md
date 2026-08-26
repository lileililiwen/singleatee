# weekly-meal-planning Specification

## Purpose
TBD - created by archiving change add-weekly-meal-planning. Update Purpose after archive.
## Requirements
### Requirement: Four-constraint plan generation
The planner SHALL generate a 7-day menu (breakfast, lunch, dinner per day) for one person satisfying all four constraints simultaneously: (1) every meal 100% compliant with the user's dietary pattern and blacklist; (2) single-serving portions using quick, solo-practical recipes; (3) ingredient reuse across days to minimize waste; (4) nutritional balance across days without excessive repetition.

#### Scenario: Fully constrained plan
- **WHEN** a Keto user with stocked eggs and spinach generates a plan
- **THEN** all 21 meals are Keto-compliant, single-serving, and stock items are consumed early

#### Scenario: No repetition monotony bound
- **WHEN** a plan is generated
- **THEN** no single recipe appears more than twice in the week when the compliant library offers enough variety (≥11 distinct recipes), and never more often than mathematically unavoidable; no two consecutive dinners repeat

### Requirement: Ingredient reuse scoring
Plan candidates SHALL be scored on cross-day ingredient overlap; the generator MUST prefer meal sets that share perishable ingredients (proteins, produce, dairy) to reduce unused leftovers.

#### Scenario: Shared package consumption
- **WHEN** a plan requires chicken breast on Monday
- **THEN** later days reuse the remaining portions of the same purchase rather than planning a different protein requiring a new package

### Requirement: Macro statistics
Each planned day SHALL report total energy (kcal) and macronutrient split (protein/carbs/fat), checked against the profile's calorie target and preference tag.

#### Scenario: Daily macro display
- **WHEN** a plan is viewed
- **THEN** each day shows kcal and P/C/F grams within ±10% of the calorie target when one is set

### Requirement: Aisle-grouped shopping list
The system SHALL generate a consolidated shopping list for the plan: quantities netted against current fridge inventory, aggregated across meals, and grouped by supermarket aisle/category (produce, meat, dairy, pantry, frozen, spices).

#### Scenario: Netting existing stock
- **WHEN** the plan needs 600g chicken breast and the fridge holds 400g
- **THEN** the shopping list shows 200g chicken breast under the meat aisle

#### Scenario: Aggregation across meals
- **WHEN** three meals each use 50g spinach
- **THEN** the list shows one 150g spinach line item

### Requirement: Plan persistence and adjustment
Generated plans SHALL be persistable; users MAY regenerate the whole plan or swap individual meals with constraint-preserving alternatives. Marking a meal cooked SHALL decrement matching inventory.

#### Scenario: Swap single meal
- **WHEN** the user swaps Tuesday's dinner
- **THEN** the replacement is diet-compliant and the shopping list updates incrementally

### Requirement: Tier-based plan length
Free-tier users SHALL receive 3-day plans; Pro users receive full 7-day plans. (Limits defined by subscription capability.)

#### Scenario: Free user plan length
- **WHEN** a free-tier user generates a plan
- **THEN** it covers 3 days and an upgrade prompt mentions 7-day planning

### Requirement: Slot model extension
The plan slot model SHALL support variable meal-type rows per day (breakfast, lunch, dinner, optional morning/afternoon snacks, optional dinner side) while preserving unique (plan, day, type) constraints and existing hard filters for all slots.

#### Scenario: Unique constraint holds for new types
- **WHEN** two snack rows target the same day and slot kind
- **THEN** persistence rejects the duplicate

