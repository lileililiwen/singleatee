# user-diet-profile Specification

## Purpose
TBD - created by archiving change add-user-diet-profile. Update Purpose after archive.
## Requirements
### Requirement: Dietary pattern selection
Each user account SHALL have exactly one active dietary pattern selected from the seven supported modes (Standard, Mediterranean, Keto, Vegetarian, Vegan, Gluten-free, Low-FODMAP). The pattern SHALL be changeable at any time.

#### Scenario: Set pattern during onboarding
- **WHEN** a new user completes onboarding selecting "Keto"
- **THEN** the profile is stored with `dietMode = Keto` and becomes the default context for all features

#### Scenario: Switch pattern
- **WHEN** the user changes their pattern from Keto to Mediterranean
- **THEN** subsequent import validations and plan generations use Mediterranean rules

### Requirement: Ingredient blacklist
The user SHALL be able to maintain a personal blacklist of ingredients to avoid (allergies, dislikes). Blacklisted items MUST be treated as conflicts by all compliance evaluations and excluded from generated meal plans.

#### Scenario: Allergy overrides compliant recipe
- **WHEN** a recipe is peanut-free under the active diet mode but "peanuts" is on the user's blacklist
- **THEN** evaluation returns a conflict identifying peanuts as a personal-blacklist violation

#### Scenario: Blacklist respected in planning
- **WHEN** a weekly plan is generated for a user whose blacklist contains "mushrooms"
- **THEN** no planned meal contains mushrooms

### Requirement: Calorie target and preference tag
The profile SHALL store an optional daily calorie target (kcal/day) and one preference tag: High-protein, Fat loss, or Maintenance. Meal planning SHALL use these to bound daily energy totals and bias recipe selection.

#### Scenario: Fat-loss target bounds daily calories
- **WHEN** a plan is generated for a 1,800 kcal fat-loss profile
- **THEN** each planned day's total energy is within ±10% of 1,800 kcal

### Requirement: Onboarding gate
Features that depend on dietary context (recipe import validation, meal planning, fridge diet alerts) SHALL be unavailable until the user has completed profile setup; the UI SHALL route incomplete users to onboarding.

#### Scenario: Incomplete profile blocked from planner
- **WHEN** a user without a saved profile requests a meal plan
- **THEN** the API returns a setup-required error and the UI shows the onboarding flow

### Requirement: Single pattern enforcement per tier
Free-tier accounts SHALL be limited to one dietary pattern lifetime-choice per switch cycle as defined by subscription limits; Pro accounts MAY switch patterns freely. (Limit mechanics defined in the subscription capability.)

#### Scenario: Free user hits pattern-switch limit
- **WHEN** a free user exceeds their allowed pattern switches in a billing period
- **THEN** further switches are rejected with an upgrade prompt

### Requirement: Profile references custom modes
The diet profile's active pattern SHALL support referencing a user-owned custom mode in addition to the seven built-in modes; switching to/from custom modes follows the same subscription switch limits as built-in patterns.

#### Scenario: Switch to custom mode counts
- **WHEN** a free-tier user switches from Keto to their custom mode within the same 30-day window after a prior switch
- **THEN** the switch is rejected with upgrade metadata exactly as for built-in switches

