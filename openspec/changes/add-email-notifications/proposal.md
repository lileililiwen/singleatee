## Why

Retention is the product's stated core metric. Today nothing pulls the user back: fridge items expire unnoticed, generated plans go stale, and failed payments silently lapse. A lightweight email loop fixes all three without new UI surface.

## What Changes

- Add transactional email infrastructure (SMTP provider abstraction, templates as versioned files).
- Three notification types, each with per-user opt-out:
  - **Expiry nudge:** items entering the Critical bucket (≤2 days) — daily digest, max 1/day.
  - **Weekly plan reminder:** Sunday afternoon "your plan starts tomorrow — shop today" when an active plan exists.
  - **Payment dunning:** invoice payment failed → retry notice; final notice before downgrade.
- Scheduling via Hangfire recurring jobs (no-op without Hangfire configured).
- Quiet hours + unsubscribe links (list-unsubscribe header) per anti-spam norms.

## Capabilities

### New Capabilities
- `email-notifications`: provider-agnostic sending, versioned templates, three notification types with opt-out persistence, scheduling, and compliance headers.

### Modified Capabilities

## Impact

- New `SoloEats.Notifications` project; `IEmailSender` abstraction (SMTP impl; test stub).
- New entities: `NotificationPreference`, `EmailLog`.
- Hangfire recurring job registration in Api.
- No changes to existing feature logic; consumes fridge/planner/billing read models only.

## Non-goals

- Push notifications or SMS (future).
- Marketing/newsletter emails (product is anti-spam by positioning).
