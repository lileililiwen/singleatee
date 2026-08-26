## Context

The engine's `IRuleSetProvider` is the single seam: built-ins come from seeded `DietRuleSet` rows; custom modes get parallel tables projected into the same `DietRuleSet` shape at read time. No engine-internal changes required — the composite provider is the whole trick.

## Goals / Non-Goals

**Goals:**
- Zero changes to evaluation semantics; one new provider composition.
- Cache-friendly (custom modes cached per user+version).

**Non-Goals:**
- Macro preference editing; rule sharing; import/export of modes.

## Decisions

1. **Composite `IRuleSetProvider`:** built-in lookup first, then user-scoped custom lookup by mode id. Call sites already know userId via profile resolution.
2. **Custom rules stored in dedicated tables (`CustomDietMode`, `CustomDietRule`) projected to `DietRuleSet`** on read — keeps built-in seed pipeline untouched and versioning symmetric.
3. **Profile gains nullable `CustomModeId`; `Mode` stays as fallback/enum.** Effective-mode resolution helper on `IUserContext` returns a discriminated result so call sites don't branch.
4. **Cache keys:** candidate pool + entitlement caches append `custom:{modeId}:v{version}`.
5. **5-mode quota enforced server-side** at create; deletes free the slot.

## Risks / Trade-offs

- [Users build contradictory rules (whitelist ∩ blacklist)] → validation rejects ingredient present in both lists with a clear message.
- [Cache invalidation misses on edit] → edit path bumps version deterministically; cache key includes version so stale entries age out.

## Migration Plan

Additive columns/tables; existing profiles unaffected (null CustomModeId).

## Open Questions

- Should custom modes support FODMAP-style gram thresholds per serving? Limit rules already do — confirm UI exposes it clearly.
