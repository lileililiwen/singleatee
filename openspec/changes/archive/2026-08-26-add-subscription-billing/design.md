## Context

All other changes stub `ISubscriptionLimits`; this change implements it. Stripe is the only payment processor (overseas market standard).

## Goals / Non-Goals

**Goals:**
- Entitlement checks with zero network calls on hot paths (cached claims).
- Correct limit behavior even under direct API abuse.

**Non-Goals:**
- Coupons, referrals, lifetime deals (future growth experiments).
- Multi-currency pricing in v1 (USD only; EUR/GBP later).

## Decisions

1. **Entitlements as claims in a cached `IEntitlementService`**, refreshed from DB on change and per-request cache hit — no Stripe API call per request.
2. **Usage tracking:** rolling-24h import windows use an append-only `UsageEvent` table with an indexed count query rather than counter upserts — a single counter row cannot express a rolling window, and free-tier volumes keep the query trivial. Pattern switches keep the profile-embedded 30-day counter. *Implementation note:* the Pro shopping-list "PDF" ships as a print-ready HTML view (browser Save-as-PDF) until a PDF library is justified.
3. **Webhooks are the source of truth**; checkout success page only optimistically flips UI. Idempotency via event-id table.
4. **Feature gating via policy layer**: each gated endpoint declares a required entitlement; ASP.NET authorization policies map entitlement → policy for uniform 402/403 semantics.
5. **Grace handling:** failed payment keeps Pro through Stripe's dunning; webhook `invoice.payment_failed` triggers email nudge, not instant downgrade.

## Risks / Trade-offs

- [Webhook outage delays upgrades] → reconciliation job polls Stripe hourly for drift.
- [Timezone gaming of daily limits] → rolling 24h window instead of calendar day.

## Migration Plan

Additive. Existing free users get Free entitlement by default row on first login post-deploy.

## Open Questions

- Tax compliance (VAT MOSS / US sales tax) via Stripe Tax — enable at launch or shortly after.
