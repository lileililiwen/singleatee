## Why

The product is operated by one person. Two operational debt sinks already exist — unresolved ingredient names (blacklist entries, barcode lookups, LLM drafts) and discovery rejections — but nothing surfaces them for action. A minimal admin queue turns silent data decay into taxonomy growth and crawler tuning, without support tooling sprawl.

## What Changes

- Add an admin-role gate (first user flagged via config; no full RBAC).
- Admin-only endpoints + single page listing:
  - **Unresolved ingredients:** free-text names that failed alias resolution, with frequency counts and one-click actions (map to existing canonical / create new canonical with category / dismiss).
  - **Discovery rejections:** recent crawl failures grouped by reason pattern with URL lists.
- Mapping an unresolved name to a canonical ingredient adds it as an alias immediately (cache-aware).

## Capabilities

### New Capabilities
- `taxonomy-review-queue`: unresolved-name capture with counts, admin review endpoints/page, alias-mapping action with cache invalidation, and rejection-log browsing.

### Modified Capabilities

## Impact

- New `UnresolvedIngredientName` table (name unique, count, first/last seen) written by the alias resolver's failure path (fire-and-forget, best-effort).
- `IAliasIndex` invalidation hook after mapping.
- Admin gate: config key `Admin:UserIds` (comma-separated); 403 otherwise.

## Non-goals

- Full CRUD admin for all tables; role management UI; multi-admin workflows.
