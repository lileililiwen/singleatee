## Context

Small CRUD feature whose value comes entirely from planner integration. Keep the model minimal and map everything to canonical taxonomy ingredients so matching against recipes is exact, not fuzzy.

## Goals / Non-Goals

**Goals:**
- Fast manual entry (<10s per item); barcode/OCR scanning deferred.
- Deterministic stock→recipe matching via canonical IDs.

**Non-Goals:**
- Receipt scanning / supermarket API integrations (future).
- Automatic quantity tracking from cooking history beyond explicit "cooked" actions.

## Decisions

1. **Quantities stored in base SI units (g/ml) with display-unit conversion**, reusing the conversion service from recipe import.
2. **Expiry buckets computed server-side** (`Expired`, `Critical ≤2d`, `Soon ≤7d`, `Ok`) so planner and UI share one definition.
3. **Conflict alerts reuse `IDietaryRuleEngine`** on single-item lists — no separate rule path.
4. **"Mark cooked" decrement endpoint** is the only write path from planning back to inventory, keeping coupling one-directional.

## Risks / Trade-offs

- [Manual entry friction reduces adoption] → quick-add from recent/frequent items list; search-as-you-type over taxonomy.
- [Stale inventory data degrades plan quality] → nudge banner when items expire unmarked; plans show "assumes you still have X".

## Migration Plan

Additive schema.

## Open Questions

- Pantry vs fridge/freezer location tagging — defer unless planner needs thaw-time awareness.
