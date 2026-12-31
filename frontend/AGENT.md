# SmartSchool Frontend — Design System & Engineering Guidelines

This document defines the design system rules, Figma integration workflow, and frontend engineering conventions for the React web application under `frontend/web/`. See also the root [AGENT.md](../AGENT.md) for repository-wide Git and code quality rules, and [backend/AGENT.md](../backend/AGENT.md) for API contract conventions.

> **Figma Source of Truth:** `Smartschool — App Flows` (`fileKey: vIzhGvYrRQSRZIMYii8x8a`). Always inspect the target Figma frame (`get_design_context` / `get_screenshot`) before implementing any screen.

---

## 1. Token Definitions

Design tokens are defined once as CSS custom properties in `frontend/web/src/styles/tokens.css` and mapped into Tailwind CSS v4 `@theme` tokens so utility classes and custom CSS share a single source of truth. Never hardcode hex colors, ad-hoc spacing, or arbitrary border radii in feature components.

### Format & Structure (`frontend/web/src/styles/tokens.css`)
- **Surfaces:** `--bg-canvas` (`#ffffff`), `--bg-sidebar` (`#f9f8f7`), `--bg-topbar` (`#f8f8f7`), `--bg-nav-active` (`#f1f0ef`), `--bg-row-hover` (`#f8f7f5`), `--bg-avatar` (`#ebebeb`).
- **Borders & Dividers:** `--border-shell` (`#ebebe9`), `--border-divider` (`#f0efed`), `--border-input` (`#e7e7e7`), `--border-card` (`#e4e3df`), `--border-card-hover` (`#cccac4`).
- **Typography:** `--text-primary` (`#2c2c2b`), `--text-muted` (`#7d7a75`), `--text-placeholder` (`#a8a5a0`).
- **Brand & Actions:** `--color-primary` (`#4083da`), `--color-primary-hover` (`#3572c4`), `--color-danger-text` (`#991b1b`), `--color-danger-border` (`#fca5a5`), `--color-danger-bg` (`#fee2e2`).
- **Semantic Status Tokens:**
  - Active / Approved: dot `#22c55e`, bg `#e6f6ec`, text `#166534`
  - Pending / Suspended: dot `#f59e0b`, bg `#fef3c7`, text `#92400e`
  - Rejected / Danger: dot `#ef4444`, bg `#fee2e2`, text `#991b1b`
  - Admin / Info: bg `#e8f1fc`, text `#1d4ed8`
  - Archived / Ended: dot `#9ca3af`, bg `#f1f0ef`, text `#7d7a75`
- **Typography & Radii:** `Heebo` (`400`, `500`, `600`, `700`) with fallback `"Heebo", "Segoe UI", system-ui, sans-serif`; radii for nav pills (`5px`), card-rows (`8px`), and floating menus (`10px`).
- **Transformation System:** None (no Style Dictionary). CSS variables are consumed directly and exposed via Tailwind v4 `@theme inline`.

```css
/* frontend/web/src/styles/tokens.css */
:root {
  --bg-canvas: #ffffff;
  --bg-sidebar: #f9f8f7;
  --bg-topbar: #f8f8f7;
  --bg-nav-active: #f1f0ef;
  --bg-row-hover: #f8f7f5;
  --bg-avatar: #ebebeb;

  --border-shell: #ebebe9;
  --border-divider: #f0efed;
  --border-input: #e7e7e7;
  --border-card: #e4e3df;
  --border-card-hover: #cccac4;

  --text-primary: #2c2c2b;
  --text-muted: #7d7a75;
  --text-placeholder: #a8a5a0;

  --color-primary: #4083da;
  --color-primary-hover: #3572c4;
}
```

---

## 2. Component Library

- **Location:** All reusable UI primitives live in `frontend/web/src/shared/ui/` and layout shells in `frontend/web/src/shared/layout/`.
- **Dependency Boundary:** `src/shared/ui/` must have **zero imports** from `src/features/` or API hooks. Features compose `shared/ui` primitives so visual consistency is enforced automatically.
- **Architecture:** Unstyled accessible behavior from **Radix UI** (`Dialog`, `DropdownMenu`, `Popover`, `Select`) wrapped in SmartSchool-styled primitives using `clsx` / `tailwind-merge` (and `cva` for variant matrices).
- **Core Primitives:** `Button`, `Input`, `Textarea`, `Select`, `FormField`, `Modal`, `PopoverMenu`, `StatusBadge`, `StatusMenu`, `FilterPills`, `ClickableCardList`, `ClickableCardRow`, `PaginationBar`, `SearchInput`, `EmptyState`, `Skeleton`.
- **Tactile Card-Row Pattern:** List screens avoid cluttered `פעולות` columns with repeated per-row buttons. Instead, `ClickableCardRow` renders spaced rounded cards (`radius: 8px`, `1px` `#e4e3df` border, `10px` vertical gap) with hover/focus-visible elevation, a `4px` `#4083da` accent bar on the start (right) edge, and an end (left) `‹` chevron or `⋯` menu trigger. Both mouse click and keyboard (`Enter`/`Space`) are supported.
- **Documentation / Storybook:** No Storybook is used; components are documented via typed props, JSDoc where non-obvious, and verified visually in-browser against Figma frames (`1440×1024`).

```tsx
// Pattern: shared/ui primitive wrapping Radix + tokens
import { cn } from '@/shared/utils/cn'

export interface StatusBadgeProps {
  tone: 'active' | 'pending' | 'rejected' | 'info' | 'archived'
  label: string
  withDot?: boolean
}
```

---

## 3. Frameworks & Libraries

- **UI Framework:** React 19 (`react`, `react-dom` `^19.3.1`) with TypeScript (`strict: true`, no `any`, `verbatimModuleSyntax: true`) — configured in `frontend/web/package.json` and `frontend/web/tsconfig.app.json`.
- **Build System & Bundler:** Vite 8 (`vite.config.ts`) with `@vitejs/plugin-react` and React Compiler (`babel-plugin-react-compiler`).
- **Styling:** Tailwind CSS v4 bound to `src/styles/tokens.css`.
- **Accessibility Primitives:** Radix UI (`Dialog`, `DropdownMenu`, `Popover`, `Select`).
- **Routing & Server State:** React Router + TanStack Query.
- **Forms & Validation:** React Hook Form + Zod (matching backend DTO constraints: required fields, max lengths, 12-char password minimum, required `rejectionReason` on rejections).
- **Testing:** Vitest + React Testing Library for business rules, single-flight token refresh behavior, and form validation.

---

## 4. Asset Management

- **Location:** Static public assets (favicons, manifest, static fonts if self-hosted) live in `frontend/web/public/`; bundled component assets live in `frontend/web/src/assets/`.
- **Referencing:** Import bundled assets via ES imports (`import logoUrl from '@/assets/logo.svg'`) so Vite hashes and bundles them cleanly; reference `public/` files by root-relative path.
- **Optimization & CDN:** Vite handles content-hashing, asset inlining under threshold, and chunk splitting during `npm run build` (`frontend/web/dist/`). No separate CDN configuration is currently in place.

---

## 5. Icon System

- **Library:** `lucide-react` with a uniform `1.75px` stroke width matching the Figma vector icon style.
- **Usage:** Import icons directly by PascalCase component name from `lucide-react` inside `src/shared/ui/` and `src/shared/layout/` navigation configs. Never hand-code duplicate inline `<svg>` paths for standard UI icons.
- **RTL Directional Icons:** Icons with directional meaning (chevrons, arrows) must match RTL reading flow (e.g., `ChevronLeft` for forward navigation in RTL lists).

```tsx
import { ChevronLeft, MoreHorizontal } from 'lucide-react'

<ChevronLeft size={18} strokeWidth={1.75} aria-hidden="true" />
```

---

## 6. Styling Approach

- **RTL First:** `frontend/web/index.html` sets `<html lang="he" dir="rtl">`. All spacing, borders, and positioning must use **CSS logical properties** (`ms-*`, `me-*`, `ps-*`, `pe-*`, `start-*`, `end-*`, `border-s-*`, `text-start`) — never `ml-*`/`mr-*` or `left`/`right` for layout flow.
- **Global Styles:** `frontend/web/src/styles/global.css` imports `tokens.css`, sets `Heebo` as the base font, defines base RTL typography defaults, and establishes accessible `:focus-visible` outlines.
- **Methodology:** Tailwind CSS v4 utility classes backed by CSS custom properties (`tokens.css`), composed with `cn()` (`clsx` + `tailwind-merge`). No CSS Modules or CSS-in-JS.
- **Tailwind v4 Class Conventions:**
  - Always use `@theme` utilities directly instead of arbitrary `[var(--...)]` wrappers (e.g., `rounded-control`, `rounded-card`, `rounded-menu`, `rounded-menu-item`, `rounded-modal`, `shadow-card`, `shadow-menu`, `shadow-modal`).
  - For non-theme CSS variables (such as shell dimensions or Radix variables), use Tailwind v4's `(--var-name)` shorthand instead of `[var(--var-name)]` (e.g., `w-(--shell-sidebar-width)`, `h-(--shell-topbar-height)`, `min-w-(--radix-select-trigger-width)`).
  - Prefer Tailwind's numeric spacing scale (including `.5` steps for `2px`, e.g., `h-8.5` for `34px`, `h-9.5` for `38px`, `size-15` for `60px`, `h-6.5` for `26px`) over arbitrary pixel brackets like `h-[34px]`. Reserve arbitrary `text-[...px]` for exact Figma font sizes where needed.
- **Responsive Design:** Desktop reference layout is `1440px` (`80px` topbar, `340px` primary start-side sidebar, optional `314px` secondary sidebar, `60px` horizontal content padding), scaling cleanly down to smaller viewports without horizontal overflow.

---

## 7. Project Structure

Feature-first architecture inside `frontend/web/src/`:

```text
frontend/web/
├── index.html                   # <html lang="he" dir="rtl">, Heebo font, title
├── package.json                 # Scripts: dev, build, typecheck, lint, test
├── tsconfig.app.json            # Strict TypeScript config
├── vite.config.ts               # Vite + React Compiler config
└── src/
    ├── app/                     # App root, Router, QueryClientProvider, AuthProvider, RoleGuards
    ├── styles/
    │   ├── tokens.css           # Central SmartSchool CSS variables & Tailwind @theme bindings
    │   └── global.css           # Base RTL rules, Heebo font setup, focus-visible styles
    ├── shared/
    │   ├── api/                 # HTTP client, JWT bearer header, single-flight /api/auth/refresh,
    │   │                        # ProblemDetails parser, PagedResponse<T>
    │   ├── layout/              # AppShell (config-driven primary + optional secondary sidebar), PageHeader
    │   ├── ui/                  # Reusable design-system primitives (zero feature/API imports)
    │   └── utils/               # cn(), Hebrew/date formatters, SCREAMING_SNAKE_CASE enum label maps
    └── features/
        ├── auth/                # Login, Add Institution Request + Confirmation, Settings/Change Password
        ├── admin/               # Platform Admin portal (Institutions, Registration Requests, Global Users)
        ├── student/             # Weekly Schedule, Grades, Lesson Events
        └── teacher/             # Classes List, Attendance, Assessments, Justification Requests
```

### API & State Patterns
- **Enums:** Use `SCREAMING_SNAKE_CASE` (`ACTIVE`, `SUSPENDED`, `ARCHIVED`, `PENDING`, `APPROVED`, `REJECTED`, `PLATFORM_ADMIN`, `INSTITUTION_ADMIN`) mapped to Hebrew UI labels in one central dictionary.
- **Errors:** Parse RFC 7807 `ProblemDetails` to map validation errors onto form fields and surface clean Hebrew banners for `401`/`403`/`409`/`422`.
- **Auth Refresh:** Implement single-flight `/api/auth/refresh` on `401` so concurrent requests never race refresh-token rotation; redirect to `/login` if refresh fails.
- **Verification:** Run `npm run typecheck`, `npm run lint`, `npm run build`, and `npm test` with zero errors/warnings before finishing any task.
