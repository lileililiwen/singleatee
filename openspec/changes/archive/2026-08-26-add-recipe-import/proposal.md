## Why

Recipe import from any web URL is the product's core USP: it leverages the entire public recipe web instead of a proprietary database, and feeds every downstream feature (single-serving conversion, planning).

## What Changes

- Add a URL import pipeline: fetch page → extract structured recipe (schema.org Recipe first, LLM fallback) → normalize to internal model with gram weights and category tags.
- Run dietary-rule-engine validation on every import; produce 3-tier verdicts (Compliant / MinorConflict+substitutions / NonCompliant-rejected).
- Store imported recipes in a per-user library; compliant and corrected recipes support scaling and plan inclusion.
- Background processing via Hangfire for fetch/parse jobs.

## Capabilities

### New Capabilities
- `recipe-import`: URL fetching, structured extraction (name, time, steps, ingredient grams, categories), compliance verdicts with AI substitution suggestions, and the personal recipe library.

### Modified Capabilities

## Impact

- New `SoloEats.Importer` project (HTML fetch + schema.org parser), LLM client service.
- New entities: `Recipe`, `RecipeIngredient`, `ImportJob`.
- Depends on: `dietary-rule-engine`, `user-diet-profile`; gated by `subscription-billing` daily import limits.
