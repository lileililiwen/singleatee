## 1. Design Tokens & Component Consolidation

- [ ] 1.1 Refactor `shell.css`: add CSS variable token layer (primitives → semantics → components)
- [ ] 1.2 Define shared component classes: `.btn`, `.input`, `.select`, `.card`, `.badge`, `.alert` in `shell.css`
- [ ] 1.3 Add responsive breakpoints: `@media (max-width: 768px)` and `@media (max-width: 1024px)` base rules
- [ ] 1.4 Add `.skeleton` pulsing animation class and `.sr-only` utility class
- [ ] 1.5 Add `:focus-visible` ring style and `prefers-reduced-motion` override to `shell.css`

## 2. Toast & Validation JS Modules

- [ ] 2.1 Create `wwwroot/toast.js`: `toast.show(message, type)` with auto-dismiss, stacking, role=status
- [ ] 2.2 Create `wwwroot/validate.js`: per-field blur validators, error message injection, aria-describedby wiring, error summary with focus management
- [ ] 2.3 Add `wwwroot/toast.css`: fixed bottom-right positioning, slide-in animation, dark mode colors

## 3. Dark Mode

- [ ] 3.1 Add dark mode CSS variables in `shell.css`: `@media (prefers-color-scheme: dark)` + `[data-theme="dark"]` override
- [ ] 3.2 Add dark mode toggle button (sun/moon SVG) to `layout.js` nav bar
- [ ] 3.3 Persist toggle to `localStorage.theme`; apply on page load before paint (inline script in `<head>`)
- [ ] 3.4 Add dark mode overrides for per-page styles (import conflict colors, fridge badge colors, planner macro bar)

## 4. SVG Icons

- [ ] 4.1 Create `wwwroot/icons.js` or inline `<symbol>` sprite with Lucide SVGs: utensils, wheat, shopping-cart, camera, x, check, sun, moon, alert-triangle
- [ ] 4.2 Replace emoji in `Home.cshtml` feature cards (🥘🧂🛒) with SVG `<use>` references
- [ ] 4.3 Replace emoji in `fridge.html` scan button (📷) with SVG camera icon
- [ ] 4.4 Replace text-based close/confirm indicators with SVG icons where applicable

## 5. Responsive Layout

- [ ] 5.1 Refactor `planner.html`: card-per-day layout for `< 768px` (CSS only, hide table / show cards)
- [ ] 5.2 Refactor `fridge.html`: stack form inputs vertically on mobile
- [ ] 5.3 Refactor `settings.html`: full-width fieldsets and inputs on mobile
- [ ] 5.4 Refactor `import.html`: full-width input and stacked layout on mobile
- [ ] 5.5 Verify all pages at 375px, 768px, 1024px, 1440px — no horizontal scroll

## 6. Loading Skeletons

- [ ] 6.1 Add skeleton placeholders to `dashboard.html`: 3 skeleton cards while loading summary
- [ ] 6.2 Add skeleton placeholders to `planner.html`: skeleton table/cards while generating plan
- [ ] 6.3 Add skeleton placeholders to `fridge.html`: skeleton list items while loading fridge
- [ ] 6.4 Add `aria-busy="true"` to all skeleton containers

## 7. Form Validation

- [ ] 7.1 Add validation to `settings.html` auth form: email format, password min 8 chars
- [ ] 7.2 Add validation to `settings.html` profile form: mode required, calories 800–6000 if provided
- [ ] 7.3 Add validation to `fridge.html` add form: ingredient name or barcode required, quantity positive
- [ ] 7.4 Add validation to `import.html` URL field: valid URL format
- [ ] 7.5 Wire error summary with focus management on failed submit

## 8. Toast Integration

- [ ] 8.1 Wire toast.js into `settings.html`: profile saved, blacklist added/removed, auth errors
- [ ] 8.2 Wire toast.js into `fridge.html`: item added, consumed, removed, barcode lookup
- [ ] 8.3 Wire toast.js into `import.html`: import completed, import failed
- [ ] 8.4 Wire toast.js into `planner.html`: plan generated, meal swapped, meal cooked
- [ ] 8.5 Wire toast.js into `dashboard.html`: checkout redirect, portal redirect

## 9. Accessibility

- [ ] 9.1 Add skip-to-content link in `_Layout.cshtml` and `layout.js`
- [ ] 9.2 Add `aria-label` to all icon-only buttons (scan, close, remove)
- [ ] 9.3 Add `aria-current="page"` to active nav links (already in Razor; add to layout.js)
- [ ] 9.4 Audit and fix color contrast: ensure all text meets 4.5:1 (especially muted text #666)
- [ ] 9.5 Test full keyboard navigation across all pages — no traps, logical tab order

## 10. Empty States

- [ ] 10.1 Add empty state to `fridge.html` when fridge is empty
- [ ] 10.2 Add empty state to `planner.html` when no plan exists
- [ ] 10.3 Add empty state to `dashboard.html` when no active plan
- [ ] 10.4 Add empty state to `settings.html` blacklist section

## 11. Micro-interactions

- [ ] 11.1 Add hover/active transitions to all `.btn` variants in `shell.css`
- [ ] 11.2 Add hover elevation to `.card` elements
- [ ] 11.3 Add `prefers-reduced-motion: reduce` media query to disable transitions
- [ ] 11.4 Add `cursor: pointer` to all clickable elements

## 12. Tests

- [ ] 12.1 Add snapshot/visual tests: verify key pages render at 375px and 1440px (Playwright or manual)
- [ ] 12.2 Add a11y audit test: run axe-core on each page, assert 0 violations
- [ ] 12.3 Add dark mode test: verify toggle persists and colors swap
- [ ] 12.4 Add form validation test: submit empty forms, verify error messages appear
- [ ] 12.5 Run full existing test suite — 0 regressions
