## 1. Index & Discovery

- [x] 1.1 Add `PublicRecipeIndex` entity (source URL, summary, snapshot, verdict, diet modes, relevance fields)
- [x] 1.2 Implement discovery jobs: search API + seed-list crawler with robots.txt and rate limits
- [x] 1.3 Wire fetch/parse/validate pipeline into indexer with rejection log
- [x] 1.4 Daily discovery budget cap + cost monitoring

## 2. Public Pages

- [x] 2.1 Seven diet-mode landing pages with SSR, meta tags, JSON-LD
- [x] 2.2 Query search over index with relevance ordering
- [x] 2.3 Sitemap.xml + canonical tag generation
- [x] 2.4 Output caching (60 min) and cache invalidation on re-index

## 3. Conversion Gate

- [x] 3.1 Server-side teaser gating on recipe detail; signup prompt component
- [x] 3.2 Attribution links back to source recipes

## 4. Tests

- [x] 4.1 Integration tests: only compliant recipes render per mode
- [x] 4.2 SEO checks: SSR HTML contains meta/JSON-LD without JS
- [x] 4.3 Gating tests: anonymous responses never contain full recipe content
