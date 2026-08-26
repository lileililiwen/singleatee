## Context

Builds on `dietary-rule-engine`. Auth is required before profiles; ASP.NET Identity with JWT keeps the API Blazor/React-agnostic. The profile is small but read on nearly every request, so it should be cheap to resolve.

## Goals / Non-Goals

**Goals:**
- One-time setup flow under 2 minutes.
- Server-side resolution of active profile for every feature request.

**Non-Goals:**
- Multiple named profiles per user (Pro "multi-pattern" means switching, not parallel profiles).
- Household/multi-person accounts (product is strictly single-person).

## Decisions

1. **ASP.NET Identity + JWT bearer auth.** Alternative: external-only OAuth. Rejected for v1; email/password ships first, Google/Apple OAuth added later behind the same identity layer.
2. **Profile as aggregate root `DietProfile` with value-object blacklist**, cached per-request via `IUserContext` scoped service that resolves user → profile once.
3. **Blacklist stored as canonical ingredient references** (FK into taxonomy) so rule-engine evaluation needs no string matching for personal items; free-text entry resolves through the same alias resolver. *Implementation note:* unresolved names are rejected with 422 plus taxonomy suggestions instead of auto-creating junk canonical ingredients — taxonomy hygiene beats write-through convenience until the admin review queue exists.
4. **Pattern-switch counting** delegated to subscription capability via `ISubscriptionLimits` interface stubbed in this change.

## Risks / Trade-offs

- [Free-text blacklist entries create junk ingredients] → alias resolver + admin review queue; low volume expected.
- [Calorie targets from onboarding may be unrealistic] → offer sensible defaults by sex/age/weight optional inputs; target is editable anytime.

## Migration Plan

Standard EF migration. No existing users.

## Open Questions

- Whether pattern switches for free users reset monthly or are one-time — default monthly, revisit at pricing review.
