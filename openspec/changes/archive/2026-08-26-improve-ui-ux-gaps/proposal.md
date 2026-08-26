## Why

SoloEats has working features but the UI/UX is bare: no responsive layout, no loading states, no form validation, no dark mode, emoji代替 icons, no accessibility, no consistent component system. These gaps hurt conversion (home page → signup), retention (fridge/planner daily use), and exclude keyboard/screen-reader users.

## What Changes

A UI/UX polish pass across all surfaces (home, import, fridge, planner, settings, dashboard) addressing:

1. **Design token system** — CSS custom properties for colors, spacing, radius, shadows; single source of truth
2. **Responsive mobile-first layout** — breakpoints at 375/768/1024/1440px; mobile nav (bottom bar or hamburger); planner table card view on mobile
3. **Loading states** — skeleton screens for async data; spinner for actions; aria-busy
4. **Form validation UX** — inline blur validation, error messages below fields with aria-describedby, error summary at top
5. **Toast notification system** — transient success/error/info toasts with auto-dismiss
6. **Focus management & accessibility** — visible focus rings, skip-to-content link, ARIA labels on interactive elements, keyboard navigation for all actions
7. **SVG icons** — replace emoji (🥘🧂🛒📷) with Lucide/Heroicons SVG inline
8. **Dark mode** — system preference detection + manual toggle; CSS variable swap
9. **Consistent component styles** — shared button/input/card/badge/alert styles in shell.css instead of per-page duplication
10. **Empty states** — helpful messages with CTAs when fridge is empty, no recipes, no plan
11. **Micro-interactions** — hover/active states on buttons, smooth transitions (150-250ms), reduced-motion respect

## Capabilities

### New Capabilities
- `ui-ux-polish`: design tokens, responsive layout, loading skeletons, form validation, toasts, dark mode, SVG icons, accessibility, empty states, micro-interactions

### Modified Capabilities

## Impact

- All SPA pages (import, fridge, planner, settings, dashboard) + Razor home/legal
- shell.css refactored into design token system
- layout.js updated for mobile nav and dark mode toggle
- New: toast.js, skeleton components, SVG icon sprites
- No API changes. No schema changes.

## Non-goals

- Full redesign / rebrand (keep the green accent, minimal aesthetic)
- New pages or features
- i18n integration in SPA pages (already have the framework, defer to separate change)
- Chart/data visualization improvements
