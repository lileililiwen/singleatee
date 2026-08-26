## ADDED Requirements

### Requirement: Slot model extension
The plan slot model SHALL support variable meal-type rows per day (breakfast, lunch, dinner, optional morning/afternoon snacks, optional dinner side) while preserving unique (plan, day, type) constraints and existing hard filters for all slots.

#### Scenario: Unique constraint holds for new types
- **WHEN** two snack rows target the same day and slot kind
- **THEN** persistence rejects the duplicate
