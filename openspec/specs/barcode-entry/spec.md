# barcode-entry Specification

## Purpose
TBD - created by archiving change add-barcode-fridge-entry. Update Purpose after archive.
## Requirements
### Requirement: Barcode lookup via Open Food Facts
Given an EAN/UPC barcode, the system SHALL query the Open Food Facts v2 product endpoint and map a found product to: product name, brand, declared quantity (grams/ml when parseable), and OFF category tags. Results SHALL be cached in `ProductLookupCache` (barcode → payload) for 30 days.

#### Scenario: Known barcode resolves
- **WHEN** a scanned barcode exists in OFF with name "Müller Joghurt Erdbeere 150g"
- **THEN** the lookup returns the parsed name and 150 g default quantity

#### Scenario: Unknown barcode
- **WHEN** OFF returns status 0 (product not found)
- **THEN** the UI offers manual entry pre-filled with the barcode stored on the stock item note

### Requirement: Product-to-taxonomy mapping
The resolved product name SHALL pass through the alias resolver; on success the stock item links to the canonical ingredient. Unresolved names SHALL be recorded to the taxonomy review queue (or, absent that capability, flagged as unresolved on the item) while still allowing the stock entry.

#### Scenario: Name matches taxonomy
- **WHEN** an OFF product named "Greek yogurt 450 g" is added
- **THEN** the stock item links to canonical `greek yogurt`

#### Scenario: Unresolved name still stocks
- **WHEN** an OFF product name matches no canonical ingredient
- **THEN** the stock item is created with the raw name, marked unresolved, and queued for review

### Requirement: Camera scanning with fallback
The fridge page SHALL offer camera-based scanning using the BarcodeDetector API where supported, degrading to a manual barcode input field otherwise. Scanned or entered barcodes trigger the same lookup flow.

#### Scenario: Unsupported browser falls back
- **WHEN** BarcodeDetector is unavailable
- **THEN** the scan button is hidden and the manual field remains functional

### Requirement: Lookup resilience
OFF outages SHALL not block fridge usage: lookups time out after 5 seconds and fall back to manual entry; cached barcodes resolve offline from `ProductLookupCache`.

#### Scenario: OFF timeout falls back
- **WHEN** the OFF request exceeds 5 seconds
- **THEN** the user sees manual-entry mode with no error toast beyond an informational note

