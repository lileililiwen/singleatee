## Context

Frontend stack decision lands here and constrains SEO pages (`seo-recipe-search`). Marketing/legal/dashboard pages are low-complexity but set conventions (routing, auth state, styling).

## Goals / Non-Goals

**Goals:**
- One frontend codebase serving marketing, SEO, and app surfaces.
- Legal text reviewed for EN markets (US/UK/EU) at launch.

**Non-Goals:**
- Native apps, community features, UGC (excluded by positioning).
- Full offline functionality.

## Decisions

1. **Blazor with SSR (render mode per page): static SSR for home/legal/SEO landings, Interactive Server for app pages.** Alternative: React + separate API — viable but two deployables; Blazor keeps a single C# codebase matching the team's stack constraint.
2. **Legal pages as versioned Markdown compiled into the app**, dated and change-logged, so updates are auditable.
3. **Dashboard aggregation endpoint** (`/api/me/summary`) returns profile, entitlements, quotas in one call.
4. **PWA via service worker precaching static assets only**; API calls always require network in v1.

## Risks / Trade-offs

- [Blazor Interactive Server latency for overseas users] → enable WebSocket compression + region-appropriate hosting; static parts unaffected.
- [Legal templates insufficient] → budget for one-time lawyer review before charging customers.

## Migration Plan

New scaffolding; no migration.

## Open Questions

- Hosting region(s) and CDN choice (EU + US edge) — decide before launch performance testing.
