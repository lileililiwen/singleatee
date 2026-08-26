## Why

Manual fridge entry is the biggest adoption friction flagged in design review. Supermarket packaged goods carry EAN/UPC barcodes; scanning one should stock the item in seconds. Open Food Facts (OFF) provides a free, open-licensed product database — no vendor cost.

## What Changes

- Add barcode lookup via Open Food Facts API v2 (`/api/v2/product/{barcode}.json`).
- Fridge page gains a scan/camera input (BarcodeDetector API where available, manual entry fallback) and a barcode text field.
- OFF products map into the ingredient taxonomy: name matching through the existing alias resolver, with unresolved names routed to the taxonomy review queue.
- Quantity defaults to the product's declared pack size; user adjusts expiry/location as today.

## Capabilities

### New Capabilities
- `barcode-entry`: OFF lookup, product→taxonomy mapping, camera/manual input paths, cache of lookups, and graceful handling of unknown barcodes.

### Modified Capabilities

## Impact

- New `OffClient` in Importer project (HTTP, 5s timeout, response caching table `ProductLookupCache`).
- Fridge UI: scanner button + manual barcode field.
- Depends on `taxonomy-review-queue` for unresolved-name routing (soft dependency; falls back to free-text creation flow).

## Non-goals

- Native camera app integration (web BarcodeDetector + manual entry covers modern browsers).
- Nutrition-driven auto-categorization beyond OFF category tags (v1 uses name matching only).
