## Why

Bulk supermarket packaging causes waste and lost money for solo cooks. Tracking what the user already owns lets planning prioritize existing stock — the "waste prevention" core of the product.

## What Changes

- Add fridge inventory: manual entry of household ingredients with quantity, unit, and expiration date.
- Expiry awareness: soon-to-expire items are surfaced and prioritized by the planner.
- Diet-conflict alerts: items in stock that conflict with the user's dietary pattern trigger guidance (use up / avoid / substitute).
- Inventory is a first-class input to weekly meal planning.

## Capabilities

### New Capabilities
- `fridge-inventory`: Stock item CRUD with quantities/expiry, expiry surfacing, diet-conflict detection on stock, and planner integration contract.

### Modified Capabilities

## Impact

- New entities `StockItem`, `StockItemCategory` mapping to taxonomy.
- New API `/api/fridge/*`; UI page for management.
- Consumed by `weekly-meal-planning` (stock-first constraint).
