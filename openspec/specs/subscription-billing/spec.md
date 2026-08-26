# subscription-billing Specification

## Purpose
TBD - created by archiving change add-subscription-billing. Update Purpose after archive.
## Requirements
### Requirement: Plan definitions and checkout
The system SHALL offer exactly two self-serve plans: Free ($0) and Pro at $5.99/month or $49.99/year, purchasable via Stripe Checkout. Pro subscribers MAY switch between monthly and yearly terms; cancellation takes effect at period end.

#### Scenario: Upgrade to Pro yearly
- **WHEN** a free user completes Stripe Checkout for the $49.99/year plan
- **THEN** their entitlement becomes Pro within one webhook round-trip

#### Scenario: Cancellation at period end
- **WHEN** a Pro user cancels via the customer portal
- **THEN** Pro entitlements remain active until period end, then revert to Free

### Requirement: Free tier limits
Free accounts SHALL be limited to: 3 recipe URL imports per rolling day, one dietary pattern with a capped number of switches per billing month, 3-day meal plans, and basic (non-PDF) shopping lists.

#### Scenario: Daily import cap
- **WHEN** a free user attempts a 4th URL import within 24 hours
- **THEN** the import is rejected with an upgrade prompt and no job is queued

#### Scenario: Free plan length
- **WHEN** a free user generates a meal plan
- **THEN** generation is capped at 3 days

### Requirement: Pro entitlements
Pro accounts SHALL receive: unlimited imports, unrestricted pattern switching, 7-day plans, AI-powered substitution suggestions, PDF shopping-list export, multiple archived plans, and advanced nutritional analysis.

#### Scenario: Pro unlimited imports
- **WHEN** a Pro user performs 20 imports in a day
- **THEN** all are accepted

### Requirement: Server-side enforcement
All limits MUST be enforced server-side at the API layer before expensive work (job queueing, LLM calls); client-side gating alone is prohibited.

#### Scenario: Direct API abuse blocked
- **WHEN** a free user calls the plan-generation API directly with a 7-day payload
- **THEN** the API clamps to 3 days regardless of client input

### Requirement: Usage tracking and display
The system SHALL persist usage counters (imports/day, pattern switches/month) and expose remaining quota to the authenticated client for UI display.

#### Scenario: Quota display
- **WHEN** a free user has used 2 of 3 daily imports
- **THEN** the UI shows "1 import left today"

### Requirement: Webhook-driven state sync
Subscription state SHALL be derived from Stripe events (checkout.session.completed, customer.subscription.updated/deleted, invoice.payment_failed) idempotently; payment failure SHALL downgrade after Stripe's retry cycle concludes.

#### Scenario: Duplicate webhook ignored
- **WHEN** the same webhook event is delivered twice
- **THEN** processing is idempotent and subscription state does not double-apply

