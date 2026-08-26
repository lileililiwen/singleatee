## Why

The cold-start strategy: capture free organic Google traffic via diet-specific landing/search pages ("mediterranean single dinner", "keto easy one-person meal"). Public, crawlable pages that show only recipes validated against the matching diet mode.

## What Changes

- Add public (no-auth) SEO search pages per dietary mode with crawlable URLs (`/recipes/keto/`, `/recipes/keto?q=...`).
- Discovery pipeline: search-engine-style discovery of public recipes → fetch & parse via the import pipeline → validate against the page's diet mode → index only compliant results.
- Results show single-serving-scaled summaries; clicking through requires signup to view full recipe/import it.
- Server-side rendering with static meta tags, JSON-LD, and sitemap generation.

## Capabilities

### New Capabilities
- `seo-recipe-search`: Per-diet-mode public landing/search pages, compliance-filtered recipe index, discovery/crawl pipeline, SSR + sitemap/JSON-LD SEO mechanics, and signup conversion gates.

### Modified Capabilities

## Impact

- New Hangfire discovery jobs + `PublicRecipeIndex` entity/table.
- Reuses `recipe-import` parsing and `dietary-rule-engine` validation.
- Frontend must support SSR/prerender for these routes.
