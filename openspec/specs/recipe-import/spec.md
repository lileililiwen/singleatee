# recipe-import Specification

## Purpose
TBD - created by archiving change add-recipe-import. Update Purpose after archive.
## Requirements
### Requirement: Import from any web recipe URL
The system SHALL accept a public English recipe URL, fetch the page, and extract a structured recipe containing: dish name, prep/cook time, step instructions, and ingredients with quantities normalized to grams (or unit conversions to grams where the source uses cups/oz/etc.).

#### Scenario: schema.org source
- **WHEN** a URL with valid `schema.org/Recipe` structured data is imported
- **THEN** extraction uses the structured data without an LLM call

#### Scenario: Unstructured source
- **WHEN** a recipe page has no structured data
- **THEN** an LLM extraction pass produces the same structured output shape

#### Scenario: Non-recipe URL rejected
- **WHEN** the fetched page cannot be identified as a recipe
- **THEN** the import fails with a clear "not a recipe" error and no partial record is saved

### Requirement: Ingredient categorization
Every extracted ingredient SHALL be tagged with exactly one category from the taxonomy: meat, staple, vegetable, fruit, dairy, fat, spice, seasoning, sweetener, additive.

#### Scenario: Category assignment
- **WHEN** an import extracts "olive oil, 30 ml"
- **THEN** it is stored as category `fat` with gram weight resolved via density conversion

### Requirement: Three-tier compliance verdict on import
On import, the system SHALL evaluate the parsed recipe against the user's active dietary pattern and personal blacklist, producing one of three results: (1) Fully compliant — saved to library; (2) Minor conflict — saved with conflicting ingredients highlighted and AI-suggested equivalent substitutes; (3) Major non-compliance — rejected and not saved, with reasons shown.

#### Scenario: Compliant import
- **WHEN** a Mediterranean user imports a compliant fish recipe
- **THEN** the recipe is added to their library marked fully compliant

#### Scenario: Minor conflict with substitution
- **WHEN** a Vegetarian user imports a recipe containing 5g fish sauce
- **THEN** the result is minor-conflict, fish sauce is highlighted, and at least one substitute (e.g., soy sauce) is suggested with equivalent quantity

#### Scenario: Rejected import
- **WHEN** a Keto user imports a pasta-heavy recipe where grains dominate by weight
- **THEN** the import is rejected with rule references and no library entry is created

### Requirement: Personal recipe library
Imported recipes SHALL be stored in the user's library with source URL, original servings, parsed content, verdict, and rule-set version. Library recipes MUST be retrievable, deletable, and referenceable by meal planning.

#### Scenario: Duplicate import deduplicated
- **WHEN** the same URL is imported twice by the same user
- **THEN** the existing library entry is updated rather than duplicated

### Requirement: Import failure handling
Fetch or parse failures (timeouts, paywalls, bot-blocking) SHALL surface actionable errors to the user and MAY offer a manual paste fallback of the recipe text for LLM parsing.

#### Scenario: Paywalled page
- **WHEN** fetching returns a paywall/blocked response
- **THEN** the user is told the site blocked access and offered the paste-recipe-text fallback

