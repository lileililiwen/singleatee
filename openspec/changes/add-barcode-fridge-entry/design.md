## Context

OFF API is free, no key required, CC-BY-SA attribution required for displayed data. Rate limit guidance: ≤100 req/min — trivially satisfied by per-user manual scanning + 30-day cache.

## Goals / Non-Goals

**Goals:**
- Scan-to-stock under 5 seconds on modern phones.
- Zero cost, zero vendor lock.

**Non-Goals:**
- Writing products back to OFF.
- Price/retailer data.

## Decisions

1. **OFF v2 JSON endpoint, no SDK.** Fields: `product.product_name`, `brands`, `quantity`, `categories_tags`. Quantity parser reuses the existing unit-conversion regexes.
2. **`ProductLookupCache` table keyed by barcode** (30-day TTL) so repeated scans and offline re-adds are instant.
3. **BarcodeDetector feature-detect** (`'BarcodeDetector' in window`); camera stream via `getUserMedia` in a modal; EAN_13/EAN_8/UPC_A formats only.
4. **Unresolved-name routing depends on the review queue change**; until that lands, items carry an `IsUnresolvedName` flag surfaced in the fridge UI.

## Risks / Trade-offs

- [OFF coverage gaps for niche regional products] → manual fallback always available; queue feeds taxonomy growth.
- [Camera permissions friction] → manual barcode field is the documented primary path; scanning is progressive enhancement.

## Migration Plan

Additive schema (`ProductLookupCache`, optional `StockItem.Barcode` column).

## Open Questions

- Attribution display: small "Product data © Open Food Facts contributors" line on scan results — legal review confirm.
