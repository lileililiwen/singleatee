## 1. Billing Core

- [x] 1.1 Add Stripe.NET; configure products/prices ($5.99 mo, $49.99 yr) via provisioning script
- [x] 1.2 Add `Subscription`, `ProcessedWebhookEvent` entities + EF config
- [x] 1.3 Implement checkout session creation and customer portal endpoints
- [x] 1.4 Implement webhook receiver with idempotent event handling and entitlement sync

## 2. Limits & Enforcement

- [x] 2.1 Define `ISubscriptionLimits` + `IEntitlementService` with cached claims
- [x] 2.2 Implement usage counters (imports/day rolling, pattern switches/month) with atomic upserts
- [x] 2.3 Replace stubs in recipe-import, user-diet-profile, weekly-meal-planning
- [x] 2.4 Add authorization policies returning 402 + upgrade metadata on limit hits

## 3. Pro Feature Wiring

- [x] 3.1 Gate AI substitution suggestions, PDF export, plan archiving, advanced nutrition analysis to Pro
- [x] 3.2 Quota endpoint + UI badges ("1 import left today", upgrade prompts)

## 4. Tests

- [x] 4.1 Unit tests: limit math (rolling window, monthly caps, clamping)
- [x] 4.2 Webhook tests: idempotency, downgrade-after-dunning flow
- [x] 4.3 Integration tests: each gated endpoint enforces Free vs Pro correctly
