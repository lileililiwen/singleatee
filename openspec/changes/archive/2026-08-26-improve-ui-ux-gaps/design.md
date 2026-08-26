## Context

Current UI is 6 SPA HTML pages + 2 Razor pages with per-page inline CSS, no shared component system, no mobile layout, no accessibility, and raw emoji for icons. The UX skill audit identified 15 gaps across 10 categories. This change addresses all of them in a single coordinated pass.

## Goals / Non-Goals

**Goals:**
- All pages pass WCAG 2.1 AA (contrast, focus, keyboard nav, ARIA)
- Responsive from 375px to 1440px with no horizontal scroll
- Consistent visual language via design tokens
- Dark mode with system preference + manual toggle
- Loading feedback for every async operation
- Inline form validation with accessible error messages

**Non-Goals:**
- Full rebrand or new pages
- RTL support
- i18n in SPA pages (separate change)
- Native mobile app feel (bottom nav)

## Decisions

### 1. Design Token Architecture

Refactor `shell.css` into a 3-layer CSS variable system:

```
Primitive:  --green-500: #2f7d5c; --gray-100: #f5f5f4; ...
Semantic:   --color-primary: var(--green-500); --color-bg: var(--gray-100); ...
Component:  --btn-bg: var(--color-primary); --card-border: var(--color-border); ...
```

Dark mode via `prefers-color-scheme` media query + `[data-theme="dark"]` class override on `<html>`. Toggle persisted to localStorage.

### 2. Responsive Strategy

Mobile-first CSS with breakpoints:
- `< 768px`: single column, stacked nav, card view for planner table
- `768px–1024px`: 2-column grids, side nav possible
- `> 1024px`: current desktop layout (max-width 880px main)

Planner table → card stack on mobile (each day as a card with meal rows).
Fridge form → stacked inputs on mobile.
Settings fieldsets → full-width on mobile.

### 3. Component Style Consolidation

Move all duplicated styles from individual pages into `shell.css`:
- `.btn`, `.btn-secondary`, `.btn-ghost` (replacing inline `button { background:... }`)
- `.input`, `.select` (replacing per-page input styles)
- `.card`, `.badge`, `.alert` (already partially shared)
- `.skeleton` (new: pulsing placeholder)
- `.toast` (new: fixed-position notification)

Each page's `<style>` block is reduced to page-specific layout only.

### 4. Toast System

Lightweight `toast.js` module:
- `toast.show(message, type)` where type = success | error | info
- Fixed bottom-right position, auto-dismiss after 4s
- `role="status"` + `aria-live="polite"` for screen readers
- Stack multiple toasts

### 5. Form Validation

Each `<input>` gets:
- `onblur` validation calling a per-field validator
- Error message in `<p id="...-error" role="alert">` below the field
- `aria-describedby` linking input to error
- `aria-invalid="true"` on invalid fields
- Error summary at form top (if multiple errors) with focus management

### 6. Loading Skeletons

CSS-only skeleton component:
```html
<div class="skeleton" style="width:60%;height:1.2rem" aria-busy="true"></div>
```
Pulse animation via `@keyframes`. Used in:
- Dashboard: skeleton cards while loading
- Planner: skeleton table while generating
- Fridge: skeleton list while loading
- Import: skeleton recipe card while parsing

### 7. SVG Icons

Replace all emoji with inline SVG from Lucide icon set (MIT license, 1400+ icons):
- 🧂 → `<svg>` salt/pepper icon
- 🛒 → `<svg>` shopping-cart
- 📷 → `<svg>` camera
- 🥘 → `<svg>` utensils
- ✕ → `<svg>` x (for close buttons)
- ✓ → `<svg>` check

Icons stored as inline SVG in `icons.js` helper or `<symbol>` sprite in `_Layout.cshtml`.

### 8. Accessibility

- **Skip link**: `<a href="#main" class="sr-only focus:visible">Skip to content</a>` in both layouts
- **Focus rings**: `outline: 2px solid var(--color-ring); outline-offset: 2px` on `:focus-visible`
- **ARIA**: `aria-label` on icon-only buttons, `aria-busy` on loading states, `role="alert"` on errors
- **Keyboard**: all actions reachable via Tab/Enter/Escape; no keyboard traps
- **Contrast**: all text ≥ 4.5:1; large text ≥ 3:1

### 9. Dark Mode

CSS variables swap via:
```css
@media (prefers-color-scheme: dark) { :root { --color-bg: #1a1a2e; ... } }
[data-theme="dark"] { --color-bg: #1a1a2e; ... }
```

Toggle button in nav (sun/moon icon). Persisted to localStorage. Respects `prefers-color-scheme` on first visit.

### 10. Micro-interactions

- Buttons: `transition: background 150ms, transform 100ms;` + `:active { transform: scale(0.98); }`
- Cards: `transition: box-shadow 200ms;` on hover
- Page transitions: `transition: opacity 200ms;` on content swap
- `@media (prefers-reduced-motion: reduce)` disables all transitions

## Risks / Trade-offs

- [CSS variable overhead in older browsers] → acceptable; all target browsers support CSS custom properties
- [SVG sprite adds ~5KB] → negligible; cached after first load
- [Dark mode increases CSS surface] → kept minimal via variable swap, no new component styles

## Migration Plan

1. Refactor shell.css into token system (backward compatible — old class names still work)
2. Add responsive breakpoints incrementally per page
3. Add toast.js, skeleton.css, validation.js as new modules
4. Update each page to use shared components (remove inline styles)
5. Add skip links, focus rings, ARIA attributes
6. Add dark mode toggle
7. Replace emoji with SVG icons
