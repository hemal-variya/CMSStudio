# CMS Studio Design System

CMS Studio uses a unified, token-driven **Indigo + Neutral Slate** enterprise SaaS design system inspired by the usability principles of Linear, Notion, HubSpot, and Directus.

## Token Files
- [design-tokens.css](file:///d:/GitHub/CMSStudio/src/CMSStudio.Web/wwwroot/css/design-tokens.css): Light & Dark theme CSS custom properties (`--ds-*`) and Bootstrap 5 variable overrides.
- [studio.css](file:///d:/GitHub/CMSStudio/src/CMSStudio.Web/wwwroot/css/studio.css): Application shell, collapsible sidebar, sticky-header tables, density modes, underline tabs, 3-panel builder, soft badges, empty states, and responsive breakpoints.

## Core Tokens

| Token | Light | Dark | Purpose |
|---|---|---|---|
| `--ds-primary` | `#4F46E5` (Indigo 600) | `#6366F1` (Indigo 500) | Primary actions, active indicators, links |
| `--ds-bg` | `#F8FAFC` | `#090D16` | Page background canvas |
| `--ds-surface` | `#FFFFFF` | `#0F172A` | Cards, topbar, modals, dropdowns |
| `--ds-border` | `#E2E8F0` | `#1E293B` | Hairline structural borders |
| `--ds-text` | `#0F172A` | `#F1F5F9` | Primary readable text |
| `--ds-muted` | `#64748B` | `#94A3B8` | Labels, metadata, timestamps |

## Accessibility & Responsive Standards
- **WCAG 2.2 AA:** Skip-to-content link, visible Indigo focus rings (`:focus-visible`), semantic HTML, `aria-label` on icon-only controls, and `prefers-reduced-motion` support.
- **Viewports verified:** `1440px` desktop, `1280px` laptop, `768px` tablet, and `390px` mobile drawer.
- **Table Density:** Persistent `Comfortable` / `Compact` toggle via `body.density-compact` stored in `localStorage`.
