## 1. Lookup

- [x] 1.1 `OffClient`: GET product endpoint, 5s timeout, JSON mapping (name/brand/quantity/categories)
- [x] 1.2 `ProductLookupCache` entity + EF config + migration; 30-day TTL read-through
- [x] 1.3 Quantity parser for OFF `quantity` strings reusing unit-conversion patterns
- [x] 1.4 API `GET /api/fridge/lookup?barcode=` returning mapped candidate (canonical link or unresolved flag)

## 2. Stock Integration

- [x] 2.1 Optional `StockItem.Barcode` column; add-flow accepts barcode + pre-filled name/quantity
- [x] 2.2 Unresolved-name flagging and review-queue routing (soft dependency)

## 3. UI

- [x] 3.1 Manual barcode field on fridge page wired to lookup
- [x] 3.2 Camera scan modal with BarcodeDetector feature detection + graceful fallback
- [x] 3.3 OFF attribution line on scan results

## 4. Tests

- [x] 4.1 Unit tests: OFF JSON parsing fixtures (found / not-found / no-quantity), quantity parser cases
- [x] 4.2 Cache tests: second lookup hits cache without HTTP call; TTL expiry refetches
- [x] 4.3 Integration test: known barcode → stocked item linked to canonical ingredient
