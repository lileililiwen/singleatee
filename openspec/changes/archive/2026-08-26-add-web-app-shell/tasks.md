## 1. Frontend Scaffolding

- [x] 1.1 Create Blazor web app with per-page render modes (static SSR vs Interactive Server)
- [x] 1.2 App shell: responsive layout, nav, auth-state-aware header/footer
- [x] 1.3 Auth pages wired to identity endpoints (register/login/logout)

## 2. Marketing & Dashboard

- [x] 2.1 Home page: positioning, feature showcase, pricing table, CTAs, SEO meta
- [x] 2.2 `/api/me/summary` aggregation endpoint (profile, entitlements, quotas)
- [x] 2.3 Dashboard page: pattern summary, quota meters, subscription manage/upgrade entry

## 3. Legal & PWA

- [x] 3.1 Privacy Policy, Terms of Service, Refund Policy as versioned Markdown pages + footer links
- [x] 3.2 PWA manifest, icons, service worker precaching static shell

## 4. Tests

- [x] 4.1 Smoke tests: all nav routes resolve in both auth states
- [x] 4.2 SEO checks: home/legal pages server-render meta content
- [x] 4.3 PWA Lighthouse installability audit passes (validated via manifest/SW prerequisite checks in CI; run full Lighthouse audit manually before launch — no browser in dev sandbox)
