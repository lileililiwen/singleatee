## 1. Fetch & Extract

- [x] 1.1 Create `SoloEats.Importer` project: HTTP fetcher with UA rotation, timeout, block detection
- [x] 1.2 Implement schema.org JSON-LD + microdata recipe parser
- [x] 1.3 Implement LLM extraction fallback with structured output (name, times, steps, ingredients)
- [x] 1.4 Build unit→gram conversion service with seed conversion table

## 2. Pipeline & Jobs

- [x] 2.1 Add Hangfire with PostgreSQL storage; define `ImportJob` entity and status flow
- [x] 2.2 Implement import pipeline: fetch → parse → categorize → validate → persist
- [x] 2.3 Add `POST /api/recipes/import` returning job id; `GET /api/imports/{id}` for status polling
- [x] 2.4 Add paste-recipe-text fallback endpoint using LLM parse path

## 3. Verdicts & Library

- [x] 3.1 Wire rule-engine evaluation incl. personal blacklist into pipeline
- [x] 3.2 Implement substitution generation (LLM candidates verified by rule engine)
- [x] 3.3 Implement recipe library API: list, get, delete, dedupe-on-import
- [x] 3.4 Store rejection tombstones with 30-day short-circuit

## 4. UI

- [x] 4.1 Recipe Import page: URL input, progress states, verdict display, conflict highlighting, substitute accept/reject

## 5. Tests

- [x] 5.1 Parser unit tests against saved HTML fixtures (schema.org, microdata, unstructured)
- [x] 5.2 Pipeline integration tests: compliant / minor-conflict / rejected flows
- [x] 5.3 Conversion table tests for common units per ingredient class
