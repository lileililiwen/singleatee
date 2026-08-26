## Context

Cold-start growth channel. Public pages must be fast and cacheable; the compliance index is shared with the import pipeline but rendered anonymously.

## Goals / Non-Goals

**Goals:**
- Core Web Vitals in green on landing pages.
- Zero chance of showing diet-violating recipes publicly (brand trust).

**Non-Goals:**
- User-generated content or comments (excluded by product positioning).
- Real-time web search at request time (index is pre-built).

## Decisions

1. **Pre-built index + output caching (60 min) over live crawling.** Live LLM validation per request would be slow/expensive and a bot-trap risk. Discovery runs as scheduled Hangfire batches.
2. **SSR via prerendered static pages for landings + server-rendered dynamic routes for queries** — pragmatic mix; full Blazor SSR mode or Next.js-style prerender depending on final frontend choice, decided at implementation of `web-app-shell`.
3. **robots/sitemap auto-generation** from the index table; canonical tags point at the diet-mode landing to consolidate link equity.
4. **Discovery sources:** Bing/Google Custom Search JSON APIs + seed list of ~50 recipe sites; respect robots.txt, rate-limit politely.
5. **Teaser gating server-side** (never ship full content to the client for anonymous users) so gating cannot be bypassed via devtools.

## Risks / Trade-offs

- [Search API costs at scale] → cap daily discovery budget; expand only with traffic evidence.
- [Thin-content SEO penalty] → each page adds unique value: single-serving scaling, waste notes, diet-fit explanation blocks.
- [Copyright on indexed summaries] → store only short summaries + link-out attribution; full content shown only after user imports it themselves.

## Migration Plan

New tables and routes; no migration concerns.

## Open Questions

- Which jurisdictions require explicit recipe-aggregator disclaimers — legal review before launch.
