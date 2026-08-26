# web-app-shell Specification

## Purpose
TBD - created by archiving change add-web-app-shell. Update Purpose after archive.
## Requirements
### Requirement: Application shell and navigation
The system SHALL provide a responsive application shell with persistent navigation to: Home, Recipe Import, Search, Fridge, Weekly Plan, Dashboard, and Settings, adapting to authentication state (marketing nav vs app nav).

#### Scenario: Authenticated navigation
- **WHEN** a logged-in user loads any page
- **THEN** the app nav shows all feature entries with active-state highlighting

### Requirement: Home marketing page
The home page SHALL present the product positioning (solo dining, waste prevention, dietary patterns), feature showcase, pricing ($5.99/mo, $49.99/yr), and signup CTAs, rendered server-side with SEO meta tags.

#### Scenario: Visitor conversion path
- **WHEN** an anonymous visitor opens the home page
- **THEN** they see positioning, features, pricing, and a working signup CTA without login

### Requirement: User dashboard
The dashboard SHALL summarize: active dietary pattern, quota usage (imports left, plan length tier), current subscription state with manage/upgrade actions, and links to recent plans and recipes.

#### Scenario: Free user upgrade surface
- **WHEN** a free user opens the dashboard
- **THEN** current usage vs limits is visible with a Pro upgrade CTA

### Requirement: Legal pages
The system SHALL serve Privacy Policy, Terms of Service, and Refund Policy pages at stable URLs, linked from the footer and signup flow, covering GDPR/CCPA basics, Stripe payment terms, and refund conditions.

#### Scenario: Footer access
- **WHEN** any page is loaded
- **THEN** footer links to all three legal pages resolve successfully

### Requirement: PWA packaging
The web app SHALL ship a valid PWA manifest and service worker enabling installability; offline support is limited to the static shell (no offline data features in v1).

#### Scenario: Installable app
- **WHEN** a user opens the site in a supporting browser
- **THEN** install prompt criteria are met (manifest, service worker, icons)

