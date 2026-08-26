## 1. Framework

- [ ] 1.1 `Localization/{en-US,de-DE}.json` embedded dictionaries + keyed `IAppStrings` service with fallback chain
- [ ] 1.2 Locale negotiation middleware (`?lang=` > Accept-Language > en-US) + client persistence script
- [ ] 1.3 `/api/i18n/{locale}` dictionary endpoint (client bundle, cacheable)

## 2. Server Surfaces

- [ ] 2.1 Razor pages (home/legal chrome) render via `IAppStrings`; diet-mode label resources
- [ ] 2.2 API error records gain optional `messageKey` on user-facing responses

## 3. Client & Email

- [ ] 3.1 SPA pages fetch dictionary once/session and substitute strings for chrome + error toasts
- [ ] 3.2 Email template locale resolution (`{template}.{locale}.html` → base fallback); dunning locked to en-US

## 4. Tests

- [ ] 4.1 Unit tests: fallback chain, unknown-locale fallback, key-missing debug behavior
- [ ] 4.2 CI parity test: de-DE key set ⊆ en-US key set
- [ ] 4.3 Integration: de-DE home renders German hero; API 402 carries messageKey; email falls back to en template
