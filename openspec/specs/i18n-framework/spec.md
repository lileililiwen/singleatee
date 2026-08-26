# i18n-framework Specification

## Purpose
TBD - created by archiving change add-i18n-framework. Update Purpose after archive.
## Requirements
### Requirement: Locale negotiation and persistence
The effective locale SHALL be resolved in order: explicit `?lang=` parameter (persisted to localStorage by the client), `Accept-Language` header, then en-US fallback. Only configured locales are honored; unknown values fall back silently.

#### Scenario: Query override wins
- **WHEN** a request carries `Accept-Language: de-DE` and `?lang=en`
- **THEN** content renders in English and the client persists the choice

### Requirement: Server-rendered string coverage
Razor content pages (home, legal chrome) SHALL render UI strings through the localization service for the negotiated locale; missing keys SHALL fall back to en-US text and log at debug level.

#### Scenario: German home page
- **WHEN** the home page is requested with de-DE negotiated
- **THEN** hero heading, feature titles, and pricing labels render from the de-DE dictionary

### Requirement: API message-key contract
Every user-facing API error/validation response SHALL include a stable `messageKey` field (e.g., `errors.import_limit_reached`) alongside human-readable text; SPA pages MAY substitute localized strings from `/api/i18n/{locale}` dictionaries fetched once per session.

#### Scenario: Localizable limit error
- **WHEN** the import limit is hit with de-DE negotiated
- **THEN** the 402 body contains both German display text and `messageKey: "errors.import_limit_reached"`

### Requirement: Diet-mode display names
Diet mode labels across UI surfaces SHALL come from localized resources rather than raw enum names; enum identifiers remain stable API values.

#### Scenario: Localized mode label
- **WHEN** de-DE is active
- **THEN** Keto renders as its German label while API payloads still carry `"Keto"`

### Requirement: Email template locales
Email templates SHALL resolve per recipient locale when a translation exists, falling back to en-US; dunning emails MUST always send in en-US until professionally reviewed translations exist.

#### Scenario: Template fallback
- **WHEN** a de-DE expiry nudge template is absent
- **THEN** the English template sends without error

