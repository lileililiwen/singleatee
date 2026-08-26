# planner-snacks-sides Specification

## Purpose
TBD - created by archiving change add-planner-snacks-sides. Update Purpose after archive.
## Requirements
### Requirement: Optional snack slots
When the plan-level snack toggle is enabled, the generator SHALL fill morning and afternoon snack slots per day with compliant single-serving options drawn from tagged library recipes and taxonomy-derived simple combos. Snack energy SHALL count toward daily macro totals.

#### Scenario: Snacks fill and count
- **WHEN** a 3-day plan is generated with snacks enabled
- **THEN** each day carries up to two compliant snack slots and daily kcal include them

#### Scenario: Toggle off preserves legacy shape
- **WHEN** snacks are disabled (default)
- **THEN** plans contain exactly breakfast/lunch/dinner as before

### Requirement: Taxonomy-derived snack combos
The system SHALL derive simple snack combos from the ingredient taxonomy (e.g., fruit + nuts, yogurt + honey-free variants per diet) filtered by the active diet mode and personal blacklist, requiring no separate recipe records.

#### Scenario: Combo respects diet
- **WHEN** a Keto user's snacks are generated
- **THEN** high-carb combos (fruit-heavy) are excluded and nut/cheese-based ones appear

### Requirement: Dinner side-dish suggestions
For each planned dinner, the system SHALL suggest up to three side options whose ingredients maximize overlap with other meals in the same week (reuse-first ranking), all passing diet compliance; adding a side updates macros and the shopping list.

#### Scenario: Side reuses open pack
- **WHEN** Monday's dinner plan opens a broccoli pack used again Thursday
- **THEN** Thursday-side suggestions rank broccoli-containing options first

### Requirement: Diversity caps extend to new slots
Repeat caps and adjacent-day diversity rules SHALL apply across all slot kinds, with snack-specific bounds (no snack combo more than once per day).

#### Scenario: No snack monotony
- **WHEN** snacks are enabled for a 7-day plan
- **THEN** no identical snack combo appears twice within a single day

