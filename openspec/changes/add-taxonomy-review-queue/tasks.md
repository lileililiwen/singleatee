## 1. Capture

- [ ] 1.1 `UnresolvedIngredientName` entity (unique normalized name, count, first/last seen) + EF config + migration
- [ ] 1.2 Channel-based background capture service wired into alias-resolver failure path (best-effort)

## 2. Admin Gate & API

- [ ] 2.1 `RequireAdmin` filter reading `Admin:UserIds` config; 403 otherwise
- [ ] 2.2 `GET /api/admin/queue/unresolved` (paged, count-sorted)
- [ ] 2.3 Actions: map-to-existing, create-canonical(+alias), dismiss — each invalidating alias cache
- [ ] 2.4 `GET /api/admin/queue/rejections` grouped by reason prefix with counts + sample URLs

## 3. UI

- [ ] 3.1 Single admin page: two tabs (unresolved names / rejection groups) with inline action buttons

## 4. Tests

- [ ] 4.1 Unit tests: capture dedupe/increment, mapping creates alias + invalidates cache, gate 403
- [ ] 4.2 Integration: mapped name resolves successfully on next evaluation without restart
