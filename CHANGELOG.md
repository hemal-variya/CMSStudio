# Changelog

## [1.2.1] — 2026-12-25 (Enterprise UI/UX Transformation)
### Changed
- **Unified Indigo + Neutral Slate Design System** (`wwwroot/css/design-tokens.css`, `wwwroot/css/studio.css`, `docs/design-system.md`)
  - Indigo primary accent (`#4F46E5`), neutral `#F8FAFC` / `#FFFFFF` surfaces, refined dark slate theme, WCAG 2.2 AA skip link & visible focus rings, `prefers-reduced-motion`, and sticky-header tables
- **Upgraded Application Shell** (`_AdminLayout.cshtml`, `SidebarModules/Default.cshtml`, `studio.js`)
  - Searchable, collapsible sidebar with persisted expandable navigation groups, Indigo active bar, and mobile drawer with backdrop blur
  - Elevated topbar with Breadcrumbs, `Ctrl+K` Command Palette (quick actions + live search), `+ Create` dropdown, **Comfortable / Compact table density toggle**, Theme switcher, Notification Center bell, and Profile menu
- **3-Panel Dynamic Module Builder** (`Modules/Edit.cshtml`): Quick-add Field Library palette | Drag-and-drop Schema Canvas & Live Form Preview | Module Properties & Relationships
- **Universal Tabbed Record Details** (`Data/Details.cshtml`): Profile summary card + clean tabs (`Overview`, `Related`, `Comments`, `Attachments`, `Activity`)
- **README & Visual Showcase:** Reorganized `README.md` into product-showcase order with 11 canonical Retina screenshots (including `390×844` mobile dashboard & drawer); verified zero JS console errors and zero horizontal overflow across `1440px`, `1280px`, `768px`, and `390px`

## [1.2.0] — 2026-12-25
### Added
- **Global Search** (`/Admin/Search`, topbar `Ctrl+K` quick palette, `/api/v1/search`)
  - Searches authorized Dynamic CRM records, CMS Pages, Blog Posts & Media Library
  - XSS-safe `<mark>` match highlighting, category count filters, persisted search history, and instant autocomplete suggestions
- **Advanced Saved Views** (`SavedModuleView`, `/Admin/Data/{slug}?viewId=...`)
  - Personal & role-shared views with `AND` / `OR` filter logic (`Equals`, `NotEquals`, `Contains`, `StartsWith`, `GreaterThan`, `LessThan`, `IsEmpty`, `IsNotEmpty`)
- **Kanban View** (`/Admin/Data/{slug}/Kanban` + CSRF-protected `/MoveKanban`)
  - Group by any Dropdown/Status field with drag-and-drop lane transitions persisting live via `IDynamicRecordService`
- **Calendar View** (`/Admin/Data/{slug}/Calendar`)
  - Responsive month view over configurable `Date`/`DateTime` fields with direct record links
- **Notification Center** (`/Admin/Notifications`)
  - Centralized All/Unread/Read view, mark read/delete, and per-user `NotificationPreferences`
- **Comments & `@Mentions`** (on every CRM Record Details page + `/api/v1/records/{slug}/{recordId}/comments`)
  - Owner/Admin edit & delete enforcement, automatic `@mention` notifications respecting user preferences, and audit logging

## [1.1.0] — 2026-12-25
### Added
- **Application Template Gallery** (`/Admin/Templates`, `/api/v1/templates`)
  - Versioned JSON manifest schema (`1.0`) with strict validation (`TemplateManifestValidator`)
  - 5 built-in installable templates in `templates/`: HR Management Suite, Inventory & Procurement, Real Estate CRM, Helpdesk & SLA Pack, and Project Operations Pack
  - Transactional install with automatic rollback on failure, duplicate prevention, safe record-aware uninstall, duplicate template, import JSON, and export JSON
  - Authoring documentation in `docs/templates/authoring-guide.md`
- **Custom Dashboard Builder** (`/Admin/Dashboards`, `/api/v1/dashboards`)
  - Drag-and-drop configurable widget grid (KPI cards, Bar, Line, Pie, Doughnut charts, Recent Records, Activity Stream)
  - Dynamic Module data sources with live aggregations (`Count`, `Sum`, `Average`, `Min`, `Max`) and date-range filters
  - Personal & role-shared dashboards, duplicate/delete, and strict per-widget module authorization + tenant isolation
- **Open-Source Community Pack:** Issue templates, PR template, `CONTRIBUTING.md`, `CODE_OF_CONDUCT.md`, `SECURITY.md`, `ROADMAP.md`, and `GOOD_FIRST_ISSUES.md`

## [1.0.0] — 2026-12-25
### Added
- Clean Architecture .NET 10 LTS solution (`Domain`, `Application`, `Infrastructure`, `Web`, `API`, `UnitTests`, `IntegrationTests`, `ArchitectureTests`)
- Enterprise CMS + Public Website + Built-in zero-dependency WYSIWYG rich-text editor
- Dynamic CRM Module Builder (22 field types, safe Formula evaluator, Lookup/Relation links, Conditional Visibility rule builder)
- Dynamic CRUD Engine (search, filter, sort, paging, bulk delete, CSV & native `.xlsx` Excel export, validated CSV import, attachments, record history)
- 8 seeded Dynamic Modules (`Employees`, `Customers`, `Projects`, `Leads`, `Invoices`, `Properties`, `Inventory`, `Support Tickets`) with 73 sample records
- Pluggable storage providers (`Local`, `AzureBlob`, `S3`) and background job runners (`BuiltIn`, `Hangfire`)
- Full SMTP-backed Forgot / Reset Password flow, RBAC + module/record-level permissions, built-in full-access role UI indicator, Forms, Workflows, Reports, and Audit Log
