## Why

The PRD enumerates required pages (home, dashboard, legal) and PWA optionality; these are the shell all feature pages live in, plus the legal compliance baseline for overseas markets.

## What Changes

- Add web app shell: responsive layout, navigation, auth states.
- Home page: product intro, feature showcase, pricing/subscription CTA — SEO-optimized for brand terms.
- User Dashboard: profile summary, quota usage, active plan, subscription management entry.
- Legal pages: Privacy Policy, Terms of Service, Refund Policy (required for overseas SaaS, Stripe, and ad/SEO trust).
- PWA manifest + service worker (installability, offline shell only).

## Capabilities

### New Capabilities
- `web-app-shell`: Layout/navigation, home marketing page, user dashboard, legal pages, and PWA packaging.

### Modified Capabilities

## Impact

- Frontend project scaffolding decision point (Blazor SSR vs React+ASP.NET API).
- No new backend domain logic besides dashboard aggregation endpoints.
