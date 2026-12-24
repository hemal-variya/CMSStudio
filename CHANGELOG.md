# Changelog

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
