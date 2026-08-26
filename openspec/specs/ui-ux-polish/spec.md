# ui-ux-polish Specification

## Purpose
TBD - created by archiving change improve-ui-ux-gaps. Update Purpose after archive.
## Requirements
### Requirement: Design Token System

The application SHALL use a 3-layer CSS custom property architecture.

#### Scenario: Primitive tokens define raw values
- Colors: `--green-50` through `--green-900`, `--gray-50` through `--gray-900`, `--red-500`, `--amber-500`
- Spacing: `--space-1` (0.25rem) through `--space-12` (3rem)
- Radius: `--radius-sm` (4px), `--radius-md` (6px), `--radius-lg` (8px), `--radius-full` (9999px)
- Shadows: `--shadow-sm`, `--shadow-md`, `--shadow-lg`

#### Scenario: Semantic tokens map to purpose
- `--color-primary`, `--color-primary-hover`, `--color-on-primary`
- `--color-bg`, `--color-surface`, `--color-border`
- `--color-text`, `--color-text-muted`
- `--color-success`, `--color-warning`, `--color-error`
- `--color-ring` (focus indicator)

#### Scenario: Component tokens reference semantic tokens
- `--btn-bg`, `--btn-radius`, `--btn-padding`
- `--card-bg`, `--card-border`, `--card-radius`
- `--input-border`, `--input-radius`, `--input-padding`

All existing raw hex values in `shell.css` and per-page `<style>` blocks SHALL be replaced with token references.

### Requirement: Responsive Layout

The application SHALL be usable from 375px to 1440px viewport width with no horizontal scrollbar.

#### Scenario: Mobile breakpoint below 768px
- Single column layout, stacked elements, full-width inputs
- Nav: horizontal scroll or wrapped links
- Planner table: card layout (each day as a card with meal rows)
- Fridge form: inputs stacked vertically
- Settings fieldsets: full-width

#### Scenario: Tablet breakpoint 768px to 1024px
- 2-column grids where appropriate

#### Scenario: Desktop breakpoint above 1024px
- Current max-width 880px centered layout

### Requirement: Loading States

Every asynchronous operation SHALL display a loading indicator.

#### Scenario: Skeleton screens for content loading
- Dashboard: 3 skeleton rectangles while loading
- Planner: skeleton table while generating
- Fridge: skeleton list items while loading
- Import: skeleton recipe card while parsing

#### Scenario: Action spinners for button actions
- Import button: spinner and "Importing..." text while processing
- Generate button: spinner and "Generating..." text
- Save button: spinner while saving

#### Scenario: aria-busy on loading containers
- Container SHALL have `aria-busy="true"` during loading

### Requirement: Form Validation

All forms SHALL provide inline validation with accessible error messages.

#### Scenario: Validate on blur
- Each field validates when the user tabs away
- Error message appears below the input

#### Scenario: Validate on submit
- All fields validate when form is submitted
- If multiple errors: show error summary at top of form
- Focus moves to error summary after failed submit

#### Scenario: Error display is accessible
- Error element has `role="alert"` or `aria-live="polite"`
- Input has `aria-describedby` pointing to error element
- Input has `aria-invalid="true"` when invalid

#### Scenario: Clear error on re-input
- Error clears when user starts typing in the field

### Requirement: Toast Notification System

A toast notification system SHALL provide transient feedback for user actions.

#### Scenario: Toast types and timing
- `success`: green accent, auto-dismiss after 4 seconds
- `error`: red, auto-dismiss after 6 seconds
- `info`: muted, auto-dismiss after 4 seconds

#### Scenario: Toast positioning and stacking
- Position: fixed bottom-right (mobile: bottom-center)
- Stack: newest on top, max 3 visible
- Dismiss: auto-dismiss or click/tap to dismiss

#### Scenario: Toast accessibility
- `role="status"`, `aria-live="polite"`

#### Scenario: Trigger points
- Profile saved triggers success toast
- Blacklist item added or removed triggers success toast
- Import completed triggers success toast
- Barcode found triggers info toast
- Any API error triggers error toast
- Plan generated triggers success toast

### Requirement: Focus Management and Accessibility

The application SHALL meet WCAG 2.1 Level AA.

#### Scenario: Skip link present
- Both Razor layout and SPA layout.js include a skip-to-content link
- Link text: "Skip to main content"
- Visually hidden until focused

#### Scenario: Focus rings visible
- All interactive elements have visible focus indicator on `:focus-visible`
- Style: `outline: 2px solid var(--color-ring); outline-offset: 2px`

#### Scenario: ARIA attributes on interactive elements
- Icon-only buttons have `aria-label` describing action
- Loading containers have `aria-busy="true"` and `aria-live="polite"`
- Error messages have `role="alert"` or `aria-live="assertive"`
- Active nav item has `aria-current="page"`

#### Scenario: Keyboard navigation
- All actions reachable via Tab, Enter, Escape, Space
- No keyboard traps
- Tab order matches visual order

#### Scenario: Color contrast
- Normal text has at least 4.5:1 contrast against background
- Large text (18px bold or 24px) has at least 3:1 contrast

### Requirement: SVG Icons

All emoji used as UI icons SHALL be replaced with inline SVG.

#### Scenario: Emoji replaced with SVG
- Feature card emoji (utensils, wheat, shopping-cart) replaced with SVG
- Fridge scan button camera emoji replaced with SVG camera icon

#### Scenario: SVG accessibility
- Decorative icons have `aria-hidden="true"`
- Meaningful icons have `role="img"` and `aria-label`

### Requirement: Dark Mode

The application SHALL support dark mode via system preference and manual toggle.

#### Scenario: System preference detection
- On first visit: respect `prefers-color-scheme: dark` media query
- Manual toggle overrides system preference
- Toggle state persisted to `localStorage.theme`

#### Scenario: Toggle button
- Sun/moon icon button in the nav bar
- Clicking toggles between light and dark
- Icon swaps to reflect current theme

#### Scenario: Dark mode colors
- Background: `#1a1a2e`
- Surface: `#16213e`
- Text: `#e2e8f0`
- Text muted: `#94a3b8`
- Border: `#334155`
- Primary: `#4ade80`
- Error: `#f87171`
- Warning: `#fbbf24`

### Requirement: Component Style Consolidation

All duplicated per-page CSS SHALL be consolidated into shared `shell.css` classes.

#### Scenario: Shared component classes exist
- Buttons: `.btn`, `.btn-primary`, `.btn-secondary`, `.btn-ghost`
- Inputs: `.input`, `.select`, `.textarea`
- Cards: `.card`, `.card-featured`
- Badges: `.badge`, `.badge-success`, `.badge-warning`, `.badge-error`
- Alerts: `.alert`, `.alert-info`, `.alert-error`
- Loading: `.skeleton`
- Toasts: `.toast`, `.toast-success`, `.toast-error`, `.toast-info`

#### Scenario: Per-page style reduction
- Each page `<style>` block contains only page-specific layout rules
- All visual styling comes from shared classes

### Requirement: Empty States

Every content list SHALL display a helpful empty state when no data exists.

#### Scenario: Empty state design
- Short heading describing the empty state
- One-sentence description of what goes here
- Primary CTA button linking to the relevant action

#### Scenario: Fridge empty state
- Heading: "Your fridge is empty"
- Description: "Add what you have so meal plans use it up first."
- CTA: "Add item" button

#### Scenario: Planner empty state
- Heading: "No meal plan yet"
- Description: "Generate a plan from your imported recipes."
- CTA: "Generate plan" button

### Requirement: Micro-interactions

All interactive elements SHALL have hover and active states.

#### Scenario: Button interactions
- `transition: background-color 150ms ease, transform 100ms ease`
- `:hover` darkens background by 10%
- `:active` applies `transform: scale(0.98)`

#### Scenario: Card interactions
- `transition: box-shadow 200ms ease`
- `:hover` adds subtle elevation

#### Scenario: Reduced motion
- `@media (prefers-reduced-motion: reduce)` disables all transitions

