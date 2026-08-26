## Context

Deliberately minimal: one table, three actions, one page. The alias resolver failure path is the only producer; admins are the only consumers.

## Goals / Non-Goals

**Goals:**
- <5 minutes/week of admin maintenance for a healthy taxonomy.
- Mapping takes effect without restarts.

**Non-Goals:**
- Suggesting mappings automatically (LLM suggestion column is a cheap v2 add).
- Audit trail beyond EmailLog-style timestamps.

## Decisions

1. **Capture in resolver failure path via fire-and-forget task queue** (Channel-based background service writing batches) so request latency and failures are isolated.
2. **Admin gate as endpoint filter reading `Admin:UserIds` config**, mirroring RequirePro pattern. First-user bootstrap documented: set your own id after registering.
3. **Mapping action = insert IngredientAlias + invalidate `IAliasIndex` singleton cache** (index gains an `Invalidate()` method reloading lazily).
4. **Rejection grouping by first 60 chars of reason** — crude but effective for the dominant "not a recipe"/"blocked" patterns.

## Risks / Trade-offs

- [Junk names flood the queue] → count-sorted default view + dismiss; volume expected low (single-user product).
- [Cache invalidation race during active requests] → lazy reload on next access; worst case one stale resolution per instance.

## Migration Plan

Additive table; resolver change is behavior-neutral when the queue write fails.

## Open Questions

- Should mapped aliases be attributed (admin vs user-originated) for future taxonomy quality scoring? Defer.
