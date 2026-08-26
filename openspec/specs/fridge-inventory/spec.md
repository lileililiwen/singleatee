# fridge-inventory Specification

## Purpose
TBD - created by archiving change add-fridge-inventory. Update Purpose after archive.
## Requirements
### Requirement: Stock item management
The user SHALL be able to manually add, edit, and remove household ingredients, each with a canonical ingredient reference, remaining quantity with unit, and optional expiration date.

#### Scenario: Add stock item
- **WHEN** the user adds "chicken breast, 400 g, expires in 3 days"
- **THEN** the item appears in inventory resolvable to the canonical chicken-breast ingredient

#### Scenario: Quantity decrement on use
- **WHEN** a planned meal using 200g chicken breast is marked cooked
- **THEN** the matching stock item's quantity is reduced by 200g (or removed at zero)

### Requirement: Expiry surfacing
The system SHALL surface items by expiry urgency (expired / ≤2 days / this week) on the fridge page and expose soon-to-expire items as prioritized inputs to meal planning.

#### Scenario: Soon-to-expire priority
- **WHEN** spinach expires in 2 days and a plan is generated
- **THEN** the planner receives spinach flagged high-priority for early-week meals

### Requirement: Diet-conflict alerts on stock
When a stock item conflicts with the user's active dietary pattern or personal blacklist, the system SHALL alert the user with guidance: how to use it up safely (if borderline), avoid it, or substitute it.

#### Scenario: Non-keto item in fridge
- **WHEN** a Keto user has 1kg potatoes in stock
- **THEN** the fridge page shows a conflict alert suggesting avoidance or disposal/gift options

#### Scenario: Allergen in stock
- **WHEN** an item matches the personal blacklist
- **THEN** the alert severity is higher and the item is excluded from all planning

### Requirement: Planner integration contract
The weekly planner SHALL consume inventory as input: prioritize consuming existing stock, minimize newly required ingredients, and never plan blacklisted or hard-conflicting items.

#### Scenario: Stock-first menu
- **WHEN** the fridge holds eggs, tomatoes, and feta
- **THEN** generated plans include meals consuming these before requiring significant new purchases

