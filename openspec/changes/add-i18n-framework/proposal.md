## Why

The target market is Europe + North America, but all UI copy, legal pages, and diet-mode labels are English-only. A localization framework plus one proof locale (German — largest EU market for the dietary segments targeted) validates the architecture and unlocks EU paid acquisition.

## What Changes

- Add a resource-based localization framework (resx or JSON dictionaries) covering: Razor content pages, SPA page strings, API error/validation messages, email templates, and diet-mode display names.
- Locale negotiation: `Accept-Language` header with `?lang=` override persisted to localStorage; en-US is the fallback and source of truth.
- German (de-DE) as the first translated locale for home/legal summaries/UI chrome; legal documents remain English with a localized summary block until professional translation.
- All user-facing API error messages return a message key alongside the current text so clients can localize independently.

## Capabilities

### New Capabilities
- `i18n-framework`: locale negotiation/persistence, string-resource infrastructure across server-rendered and client surfaces, message-key contract for API responses, and de-DE pilot coverage.

### Modified Capabilities

## Impact

- Razor pages: `IViewLocalizer`; minimal APIs: keyed string service; SPA pages: JSON dictionary endpoint (`/api/i18n/{locale}`) fetched once and cached.
- Email templates gain per-locale variants (fallback en).
- No schema changes. No route changes (no /de/ URL prefix in v1 — query/header negotiation only; SEO hreflang deferred).

## Non-goals

- Localized SEO landing pages / hreflang (separate change once traffic data justifies).
- RTL languages; additional locales beyond de-DE.
- Machine-translating legal documents.
