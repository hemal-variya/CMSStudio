# CMS Studio

> **One Platform. Unlimited Possibilities.**  
> An open-source, enterprise **ASP.NET Core 10 LTS** CMS and no-code CRM business application platform — build websites, design dynamic modules, automate workflows, install ready-made app templates, and customize dashboards without writing code.

![.NET 10 LTS](https://img.shields.io/badge/.NET-10.0%20LTS-4F46E5?logo=dotnet)
![EF Core 10](https://img.shields.io/badge/EF%20Core-10.0-4F46E5)
![SQL Server](https://img.shields.io/badge/SQL%20Server-Ready-CC2927?logo=microsoftsqlserver)
![Architecture](https://img.shields.io/badge/Architecture-Clean%20Architecture-0F172A)
![Tests](https://img.shields.io/badge/Tests-27%2F27%20Passing-16A34A)
![License](https://img.shields.io/badge/License-MIT-4F46E5)

---

![CMS Studio Enterprise Dashboard (Light Mode)](docs/screenshots/dashboard-light.png)

## Why CMS Studio?
Most open-source tools force you to choose between a **CMS** (websites/blogs/media) and a **CRM / internal app builder** (modules/records/workflows). **CMS Studio** unifies both inside a single Clean Architecture **.NET 10 LTS** solution with a Linear/Notion/Directus-inspired **Indigo + Slate** design system.

- **Enterprise CMS:** Pages with version history & built-in offline WYSIWYG editor, blog posts, categories/tags, dynamic menus, SEO/Open Graph, XML sitemap, scheduled publishing, and magic-byte validated Media Library (`Local`, `AzureBlob`, or `S3`).
- **3-Panel Dynamic Module Builder:** Create custom business modules with **22 field types** (including safe arithmetic Formulas, Lookups, Relations, Auto-Numbers & Conditional Visibility), drag-and-drop ordering, and live form preview.
- **Universal Record Experience:** Every published module auto-generates Grid, drag-and-drop **Kanban**, **Calendar**, **Saved Views (`AND`/`OR`)**, CSV & native **Excel (`.xlsx`)** export, validated CSV import, and tabbed **Record Details** (Overview, Related Records, Comments & `@mentions`, Attachments, Activity History).
- **Application Template Gallery:** Install complete multi-module business apps (HR, Inventory, Real Estate, Helpdesk, Project Ops) from versioned JSON manifests with transactional rollback and safe uninstall.
- **Custom Dashboard Builder:** Drag-and-drop personal & role-shared dashboards with KPI cards, charts, recent records, activity streams, date-range filters, and per-widget authorization.
- **Productivity & Automation:** Global Search (`Ctrl+K` Command Palette with quick actions & live suggestions), Notification Center & user preferences, public Form Builder (with honeypot spam protection), Workflows, Reports, and Immutable Audit Log.
- **Security & SaaS Readiness:** RBAC + module/record-level scopes (`All`/`Own`/`None`), JWT REST API (`/api/v1`), SMTP Forgot/Reset Password, CWE-1236 export protection, rate limiting, optional **Hangfire** distributed jobs, and global EF Core tenant isolation filters.

---

## Feature Screenshots

### Dark Mode & Mobile Responsive Shell
| Dark Mode Dashboard | Mobile Dashboard (`390px`) | Mobile Navigation Drawer |
|---|---|---|
| ![Dashboard Dark Mode](docs/screenshots/dashboard-dark.png) | ![Mobile Dashboard](docs/screenshots/mobile-dashboard.png) | ![Mobile Navigation](docs/screenshots/mobile-navigation.png) |

### 3-Panel Dynamic Module Builder & Universal Record Details
![3-Panel Dynamic Module Builder](docs/screenshots/module-builder.png)

![Universal Tabbed Record Details](docs/screenshots/record-details.png)

### Dynamic CRM Grid, Kanban, Calendar & Global Search
![Dynamic CRM Data Grid](docs/screenshots/crm-grid.png)

| Kanban Pipeline | Calendar View | Global Search (`Ctrl+K`) |
|---|---|---|
| ![Kanban Board](docs/screenshots/20-kanban-leads.png) | ![Calendar View](docs/screenshots/21-calendar-projects.png) | ![Global Search](docs/screenshots/19-global-search.png) |

### Application Template Gallery & Custom Dashboard Builder
![Application Template Gallery](docs/screenshots/template-gallery.png)

![Custom Dashboard Builder](docs/screenshots/dashboard-builder.png)

### CMS Editor, Workflows, Reports & Notifications
| Built-in WYSIWYG CMS Editor | Workflow Automation | Reports & Analytics |
|---|---|---|
| ![CMS WYSIWYG Editor](docs/screenshots/cms-editor.png) | ![Workflow Builder](docs/screenshots/workflow-builder.png) | ![Reports](docs/screenshots/10-reports-analytics.png) |

---

## Architecture

```mermaid
flowchart TD
    Web["CMSStudio.Web<br/>MVC + Razor + Indigo Design System"] --> App["CMSStudio.Application<br/>DTOs, Interfaces, Validators"]
    Web --> Infra["CMSStudio.Infrastructure<br/>EF Core 10, Identity, Services"]
    Api["CMSStudio.API<br/>REST v1 + JWT + Swagger"] --> App
    Api --> Infra
    Infra --> App
    Infra --> Domain["CMSStudio.Domain<br/>Entities, Enums, Permissions"]
    App --> Domain
```

- **Metadata-Driven Typed Storage:** Modules/fields live in `DynamicModules`, `DynamicFields`, `DynamicFieldOptions`, and `DynamicModuleRelationships`; values live in strongly typed indexed columns in `DynamicRecordValues` — no runtime `CREATE TABLE` DDL or arbitrary SQL.
- **Design System:** Token-driven CSS custom properties in [design-tokens.css](src/CMSStudio.Web/wwwroot/css/design-tokens.css) + [studio.css](src/CMSStudio.Web/wwwroot/css/studio.css). See [docs/design-system.md](docs/design-system.md) and [docs/architecture/overview.md](docs/architecture/overview.md).

---

## Technology Stack

| Layer | Technology |
|---|---|
| Backend | ASP.NET Core 10 LTS (MVC + Web API) |
| ORM & Database | Entity Framework Core 10 + Microsoft SQL Server |
| Frontend | Bootstrap 5, CSS Design Tokens (Light/Dark), Inter, Chart.js, Zero-dependency WYSIWYG |
| Auth & Security | ASP.NET Core Identity (Cookies + JWT), Permission Policies, Rate Limiting, CSRF |
| Exports & Cloud | ClosedXML (`.xlsx`), CWE-1236-safe CSV, Azure Blob Storage & AWS S3 providers |
| Background Jobs | Built-in `BackgroundService` (default) or optional **Hangfire** (SQL Server) |
| Logging & Docs | Serilog, Swagger / OpenAPI |
| Testing | xUnit (`14` Unit, `10` Integration, `3` Architecture tests) |

---

## Quick Start

### Prerequisites
- **.NET 10 SDK** (or .NET 11 SDK targeting `net10.0`)
- **Microsoft SQL Server** (`localhost` or `(localdb)\MSSQLLocalDB`)

### 1. Restore, Build & Test
```bash
dotnet restore CMSStudio.sln
dotnet build CMSStudio.sln
dotnet test CMSStudio.sln
```

### 2. Run Migrations & Start
Migrations and rich development seed data (**8 core CRM modules + 5 installable templates + 2 custom dashboards + 7 pages + 7 blog posts**) apply automatically on startup in `Development`:
```bash
# Public Website + Admin Studio
dotnet run --project src/CMSStudio.Web --urls http://localhost:5150

# Optional: Versioned REST API + Swagger UI (/swagger)
dotnet run --project src/CMSStudio.API --urls http://localhost:5250
```

### 3. Development Demo Credentials
*(Only seeded when `ASPNETCORE_ENVIRONMENT=Development` — rotate before any non-local deployment.)*

| Role | Email | Password |
|---|---|---|
| **Super Admin** | `admin@cmsstudio.local` | `Admin@12345!` |
| **Editor** | `elena.editor@cmsstudio.local` | `Demo@12345!` |
| **CRM Manager** | `marcus.crm@cmsstudio.local` | `Demo@12345!` |
| **Employee** | `priya.emp@cmsstudio.local` | `Demo@12345!` |
| **Viewer** | `david.viewer@cmsstudio.local` | `Demo@12345!` |

---

## REST API (`/api/v1`)

| Method | Endpoint | Auth | Description |
|---|---|---|---|
| `POST` | `/api/v1/auth/token` | Public | Exchange credentials for JWT Bearer token |
| `GET` | `/api/v1/modules` & `/api/v1/modules/{slug}` | JWT | List modules & fetch field metadata |
| `GET` / `POST` / `PUT` / `DELETE` | `/api/v1/modules/{slug}/records` | JWT | Full dynamic record CRUD with validation & paging |
| `GET` | `/api/v1/pages` & `/api/v1/posts` | Public | Published CMS pages & blog posts only |
| `POST` | `/api/v1/forms/{slug}/submit` | Public | Submit public form (syncs to CRM module) |
| `GET` | `/api/v1/templates` & `POST .../import\|install\|uninstall` | JWT | Template Gallery lifecycle API |
| `GET` / `POST` | `/api/v1/dashboards` & `GET .../render` | JWT | Custom dashboards & live authorized widget rendering |
| `GET` | `/api/v1/search` & `/api/v1/search/suggest` | JWT | Permission-aware global search & autocomplete |
| `GET` / `POST` | `/api/v1/records/{slug}/{recordId}/comments` | JWT | Record comments & `@mentions` |
| `GET` | `/api/v1/audit` | JWT | Immutable audit trail |

---

## Configuration Options (`appsettings.json`)
```json
{
  "Storage": {
    "Provider": "Local",
    "AzureBlob": { "ConnectionString": "", "ContainerName": "cmsstudio-media", "PublicBaseUrl": "" },
    "S3": { "BucketName": "", "Region": "us-east-1", "AccessKey": "", "SecretKey": "", "ServiceUrl": "" }
  },
  "BackgroundJobs": {
    "Provider": "BuiltIn"
  }
}
```
Set `Storage:Provider` to `"AzureBlob"` or `"S3"`, or `BackgroundJobs:Provider` to `"Hangfire"` (mounts admin-only dashboard at `/Admin/Jobs`).

---

## Roadmap & Contributing
- See [ROADMAP.md](ROADMAP.md) for upcoming milestones (Visual Page Builder, Plugin SDK & CLI, Webhooks, SSO/MFA, Optional AI Generator).
- See [CHANGELOG.md](CHANGELOG.md) for release history.
- See [CONTRIBUTING.md](CONTRIBUTING.md), [GOOD_FIRST_ISSUES.md](GOOD_FIRST_ISSUES.md), and [docs/templates/authoring-guide.md](docs/templates/authoring-guide.md) to contribute code or JSON app templates!
- Security disclosures: [SECURITY.md](SECURITY.md)

## License
Released under the [MIT License](LICENSE).
