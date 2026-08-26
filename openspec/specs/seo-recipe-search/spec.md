# seo-recipe-search Specification

## Purpose
TBD - created by archiving change add-seo-recipe-search. Update Purpose after archive.
## Requirements
### Requirement: Public per-diet search pages
The system SHALL expose public, crawlable search pages per dietary mode at stable URLs (e.g., `/recipes/keto/`, `/recipes/mediterranean/?q=single+dinner`) that render server-side with descriptive titles, meta descriptions, and Recipe JSON-LD for indexed results.

#### Scenario: Crawler receives SSR content
- **WHEN** a search engine requests `/recipes/keto/easy-one-person-meal`
- **THEN** it receives fully rendered HTML including meta tags and JSON-LD without executing client JavaScript

#### Scenario: Sitemap coverage
- **WHEN** the sitemap is generated
- **THEN** all seven diet-mode landing pages and top indexed recipe pages are listed

### Requirement: Compliance-filtered index
Only recipes whose stored validation verdict is `Compliant` for the page's diet mode SHALL appear on that page; verdicts MUST be computed by the same rule engine used for user imports.

#### Scenario: Non-compliant excluded
- **WHEN** the Keto index contains a candidate recipe containing rice
- **THEN** it is not rendered on any Keto page

### Requirement: Discovery pipeline
The system SHALL discover public recipes via search-engine APIs and curated site seed lists, then run them through fetch → parse → validate → index as background jobs, storing source URL, parsed summary, single-serving snapshot, and verdict.

#### Scenario: New recipe indexed
- **WHEN** a discovered recipe passes Keto validation
- **THEN** it becomes queryable on Keto pages within 24 hours of discovery

#### Scenario: Invalid discovery discarded
- **WHEN** a discovered page fails parsing or validation
- **THEN** it is recorded in a rejection log and never rendered

### Requirement: Search relevance
On-page search SHALL filter the diet-mode index by query terms matched against dish name, ingredients, and tags, ordered by relevance score.

#### Scenario: Query filtering
- **WHEN** a user searches "vegan no-waste" on the Vegan page
- **THEN** results match vegan-compliant recipes ranked by term relevance

### Requirement: Signup conversion gate
Full recipe details, import-to-library, and planning actions from public pages SHALL require account creation; anonymous visitors see title, photo, one-line summary, and single-serving ingredient count teaser.

#### Scenario: Anonymous click-through
- **WHEN** an anonymous visitor opens an indexed recipe
- **THEN** full steps/quantities are withheld and a signup prompt is shown

