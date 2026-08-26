## 1. Capture

- [x] 1.1 `UnresolvedIngredientName` entity (unique normalized name, count, first/last seen) + EF config + migration
- [x] 1.2 Channel-based background capture service wired into alias-resolver failure path (best-effort)

## 2. Admin Gate & API

- [x] 2.1 `RequireAdmin` filter reading `Admin:UserIds` config; 403 otherwise
- [x] 2.2 `GET /api/admin/queue/unresolved` (paged, count-sorted)
- [x] 2.3 Actions: map-to-existing, create-canonical(+alias), dismiss — each invalidating alias cache
- [x] 2.4 `GET /api/admin/queue/rejections` grouped by reason prefix with counts + sample URLs

## 3. UI

- [x] 3.1 Single admin page: two tabs (unresolved names / rejection groups) with inline action buttons

## 4. Tests

- [x] 4.1 Unit tests: capture dedupe/increment, mapping creates alias + invalidates cache, gate 403
- [x] 4.2 Integration: mapped name resolves successfully on next evaluation without restart
