## Why

Monetization: Free tier drives acquisition with hard limits; Pro ($5.99/mo, $49.99/yr) unlocks the full tool. Limits must be enforced server-side at every gated capability.

## What Changes

- Add Stripe-based subscription billing: checkout, customer portal, webhook-driven entitlement sync.
- Define `ISubscriptionLimits` consumed by all gated features:
  - Free: 3 URL imports/day, 1 dietary pattern (monthly switch cap), 3-day plans, basic shopping list.
  - Pro: unlimited imports, free pattern switching, 7-day plans, AI substitution suggestions, PDF shopping-list export, plan archiving, advanced nutrition analysis.
- Entitlement claims cached per request; usage counters persisted daily.

## Capabilities

### New Capabilities
- `subscription-billing`: Stripe integration, plan definitions and pricing, server-side limit enforcement API, usage tracking, webhook entitlement sync, and per-feature gating contracts.

### Modified Capabilities

## Impact

- New `SoloEats.Billing` project; entities `Subscription`, `UsageCounter`.
- Gating hooks in recipe-import, user-diet-profile, weekly-meal-planning.
- Requires Stripe account + webhook secret configuration.
