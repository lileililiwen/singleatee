## ADDED Requirements

### Requirement: Profile references custom modes
The diet profile's active pattern SHALL support referencing a user-owned custom mode in addition to the seven built-in modes; switching to/from custom modes follows the same subscription switch limits as built-in patterns.

#### Scenario: Switch to custom mode counts
- **WHEN** a free-tier user switches from Keto to their custom mode within the same 30-day window after a prior switch
- **THEN** the switch is rejected with upgrade metadata exactly as for built-in switches
