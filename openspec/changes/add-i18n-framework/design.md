## Context

Three rendering surfaces (Razor SSR, static SPA pages, email templates) plus API messages. One JSON dictionary source compiled to: resx-equivalent server lookup + a served `/api/i18n/{locale}` bundle for SPAs. Keep tooling minimal for a solo operator.

## Goals / Non-Goals

**Goals:**
- Add-a-locale = add one JSON file.
- No route/URL changes; no per-locale SEO pages yet.

**Non-Goals:**
- RTL, plural-form completeness beyond ICU-lite `{n}` interpolation, translation management UI.

## Decisions

1. **JSON dictionaries in `Localization/{locale}.json` as embedded resources**, loaded into an `IStringLocalizer`-style keyed service with en-US fallback chain (`de-DE` → `en-US`). Avoids resx tooling friction; diffs review cleanly.
2. **Negotiation middleware** setting `HttpContext.Items["locale"]`; Razor and API services read from there. `?lang=` handled by a tiny client script persisting to localStorage and reloading.
3. **API responses:** existing error records gain optional `messageKey`; adding it is additive and non-breaking for current SPA pages.
4. **Email templates:** locale-suffixed files (`expiry_digest.de.html`) resolved before base template — same substitution engine as notifications change.
5. **de-DE scope:** UI chrome + home page + diet labels only; legal body stays English with a German disclaimer block noting which version governs.

## Risks / Trade-offs

- [Dictionary drift as English copy evolves] → CI check comparing key sets across locales (test task).
- [hreflang absence limits German SEO] → accepted; localized landing pages are a deliberate follow-up once DE traffic exists.

## Migration Plan

No schema/route changes. Dictionary keys introduced alongside current hardcoded strings; English keys replace literals incrementally within this change.

## Open Questions

- Currency display for pricing ($5.99 shown as-is in de?) — show EUR via Stripe's localized checkout display later; v1 keeps USD strings untranslated on home.
