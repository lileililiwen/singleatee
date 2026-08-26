# custom-diet-modes Specification

## Purpose
TBD - created by archiving change add-custom-diet-modes. Update Purpose after archive.
## Requirements
### Requirement: Custom mode creation (Pro)
Pro users SHALL be able to create custom diet modes consisting of a unique name (per user, ≤40 chars) and rules of the same kinds as built-ins: blacklist (ingredient or category), whitelist, and limit with gram threshold. A custom mode MUST contain at least one rule to be activatable. Free accounts SHALL receive 402 upgrade metadata on create.

#### Scenario: Pro creates a pescatarian mode
- **WHEN** a Pro user blacklists category Meat except fish ingredients and whitelists salmon
- **THEN** the mode is saved, versioned 1.0.0, and selectable as their active pattern

#### Scenario: Free user blocked
- **WHEN** a free account POSTs a custom mode
- **THEN** the API returns 402 with `upgrade_required` metadata

### Requirement: Evaluation parity
Custom modes SHALL be evaluated by the same rule engine with identical verdict semantics (Compliant / MinorConflict / NonCompliant, severity thresholds) as built-in modes across import validation, substitutions, planning, and fridge alerts.

#### Scenario: Import validated against custom mode
- **WHEN** a recipe containing chicken is imported by a user whose active pattern is their pescatarian custom mode
- **THEN** the verdict flags chicken exactly as the built-in Vegetarian mode would

### Requirement: Versioning on edit
Editing a custom mode's rules SHALL create a new immutable version; previously stored verdicts retain their original rule-set version reference. The profile always points at the active version.

#### Scenario: Edit preserves provenance
- **WHEN** a user adds a new blacklist item to an existing custom mode
- **THEN** a new version row is created and old verdicts still cite the prior version

### Requirement: Limits and ownership
Custom modes are private to their owner. Each Pro account MAY hold at most 5 custom modes. Users cannot select another user's custom mode; evaluation requests scoped to a foreign custom mode SHALL return not-found.

#### Scenario: Ownership enforced
- **WHEN** a request references another user's custom mode id
- **THEN** the API responds 404 regardless of authentication state

### Requirement: Profile integration
The diet profile SHALL accept either a built-in mode or one of the user's custom modes as its active pattern; all downstream features resolve the effective rule set transparently.

#### Scenario: Planner uses custom mode
- **WHEN** a weekly plan is generated for a custom-mode profile
- **THEN** every planned meal passes the custom mode's rules

