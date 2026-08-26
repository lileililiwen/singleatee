# taxonomy-review-queue Specification

## Purpose
TBD - created by archiving change add-taxonomy-review-queue. Update Purpose after archive.
## Requirements
### Requirement: Unresolved-name capture
When alias resolution fails for a user-supplied ingredient name (blacklist entry, barcode product, LLM draft), the system SHALL record the normalized name in `UnresolvedIngredientName` with a hit count and timestamps, incrementing on repeats. Capture SHALL be best-effort: recording failures MUST NOT fail the originating request.

#### Scenario: Repeat failures increment count
- **WHEN** "dragon fruit powder" fails resolution three times across any users
- **THEN** one row exists with count 3 and updated last-seen timestamp

### Requirement: Admin review actions
For each queued name, an admin MAY: (a) map it to an existing canonical ingredient (creates an alias, invalidates the alias cache), (b) create a new canonical ingredient with a chosen category (also aliased), or (c) dismiss it. Mapped or dismissed names SHALL leave the queue.

#### Scenario: Mapping takes effect immediately
- **WHEN** an admin maps "green onionz" to canonical scallion
- **THEN** subsequent resolutions of that name succeed without redeployment

### Requirement: Admin gate
All queue endpoints and the review page SHALL require the authenticated user's id to appear in the configured admin list; otherwise 403. The list is configuration-driven (`Admin:UserIds`).

#### Scenario: Non-admin blocked
- **WHEN** a regular user calls `/api/admin/queue`
- **THEN** the response is 403 regardless of subscription tier

### Requirement: Rejection log browsing
Admins SHALL be able to page through recent discovery rejections grouped by normalized reason pattern (first 60 chars) with counts and example URLs, to tune crawler seeds and budgets.

#### Scenario: Grouped view
- **WHEN** 40 rejections share the reason "not a recipe"
- **THEN** the grouped view shows one bucket with count 40 and up to 5 example URLs

