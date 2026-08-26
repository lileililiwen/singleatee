## Context

Depends on `dietary-rule-engine` (verdicts) and `user-diet-profile` (context). Imports are latency-tolerant (seconds), so background jobs keep the UI responsive and make LLM retries cheap.

## Goals / Non-Goals

**Goals:**
- >90% successful parse rate on top-100 English recipe sites.
- Deterministic parsing path preferred over LLM to control cost.

**Non-Goals:**
- Full-site crawling or search-index scraping of recipe sites (that is the separate SEO search capability).
- Non-English recipe support in v1.

## Decisions

1. **Extraction strategy: schema.org JSON-LD → microdata → LLM fallback.** Structured data covers most major sites (Allrecipes, BBC Good Food, Serious Eats); LLM only pays when markup is absent, cutting cost and hallucination risk.
2. **Hangfire + PostgreSQL persistence for import jobs**, status polled by UI (`queued → fetching → parsing → validating → done/failed`). Alternative: in-process async; rejected because long LLM calls would tie up request threads and lose retry semantics.
3. **Unit→gram conversion table** stored as seed data (cup/fluid-oz/tsp/tbsp per ingredient-class density). Approximation acceptable for cooking purposes.
4. **Substitution suggestions**: LLM generates candidates constrained to the diet mode's whitelist + user's fridge stock (when present), then each candidate is verified deterministically against the rule engine before display — never show an AI suggestion that fails validation.
5. **Rejection stores a tombstone** (URL + reasons) for 30 days so re-imports short-circuit with the same verdict instead of re-paying LLM cost.

## Risks / Trade-offs

- [Sites block server-side fetches] → rotating UA + optional paste-text fallback; do not build a proxy farm in v1.
- [LLM extraction errors on exotic recipes] → confidence score on parse; below threshold asks user to confirm key fields.
- [Density conversions approximate] → acceptable error <10% for seasonings handled later by non-linear scaling rules anyway.

## Migration Plan

Additive schema; no data migration needed.

## Open Questions

- Whether to cache fetched pages (legal/ToS review) or re-fetch each import.
