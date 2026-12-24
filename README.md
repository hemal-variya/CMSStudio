# CMS Studio

> **One Platform. Unlimited Modules. Complete Content Control.**

![.NET 10 LTS](https://img.shields.io/badge/.NET-10.0%20LTS-512BD4?logo=dotnet)
![EF Core 10](https://img.shields.io/badge/EF%20Core-10.0-512BD4)
![SQL Server](https://img.shields.io/badge/SQL%20Server-Ready-CC2927?logo=microsoftsqlserver)
![Architecture](https://img.shields.io/badge/Architecture-Clean%20Architecture-0f172a)
![Tests](https://img.shields.io/badge/Tests-27%2F27%20Passing-16a34a)
![License](https://img.shields.io/badge/License-MIT-2563eb)

**CMS Studio** is a production-oriented **ASP.NET Core 10 LTS** flagship portfolio platform that combines two products into one unified, extensible system:

1. **Enterprise Content Management System (CMS):** Website pages, revision history, scheduled publishing, blog posts, nested categories, tags, dynamic menus, SEO metadata, Open Graph, XML sitemap, and magic-byte validated media library.
2. **No-Code Dynamic CRM Module Builder:** Administrators create custom modules (e.g. `Employees`, `Customers`, `Projects`, `Leads`, `Properties`, `Inventory`, `Invoices`, `Support Tickets`), define typed fields, formulas, validations, and cross-module relationships, and publish them straight into the sidebar — automatically generating full CRUD screens, search, filtering, sorting, pagination, attachments, record history, CSV import/export, and versioned REST endpoints.

---

## Screenshots

### v1.2 — Global Search, Kanban, Calendar & Notification Center
![Global Search — Highlighted Cross-Module Results](docs/screenshots/19-global-search.png)

![Kanban Board — Drag-and-Drop Leads Pipeline](docs/screenshots/20-kanban-leads.png)

![Calendar View — Scheduled Invoices & Deadlines](docs/screenshots/21-calendar-projects.png)

![Notification Center & User Preferences](docs/screenshots/22-notification-center.png)

### Application Template Gallery & Custom Dashboard Builder (v1.1)
![Custom Dashboard Builder — Drag-and-Drop Widgets](docs/screenshots/18-custom-dashboard-builder.png)

![Application Template Gallery — 5 Ready-Made Business Apps](docs/screenshots/16-template-gallery.png)

![Template Details — HR Management Suite Manifest](docs/screenshots/17-template-details.png)

### Admin Studio Dashboard (Light & Dark Themes)
![Admin Dashboard (Light Mode)](docs/screenshots/04-admin-dashboard.png)

![Admin Dashboard (Dark Mode)](docs/screenshots/11-admin-dashboard-dark.png)

### Dynamic Module Builder & Visual Field Designer
Create modules across custom sidebar groups (`CRM Modules`, `Operations`, `Finance`) and configure fields with drag-and-drop reordering, validations, lookups, relations, auto-numbers, and safe arithmetic formulas.

![Dynamic Module Builder — 8 Published Modules](docs/screenshots/05-module-builder.png)

![Visual Field Builder — Invoices Module](docs/screenshots/06-module-config-invoices.png)

### Auto-Generated Dynamic CRUD Engine & Cross-Module Relationships
Every published module automatically gets a dynamic data grid, server-side validation, CSV import/export, related records panels, attachments, and record audit history.

![Invoices Dynamic Data Grid with Formula Totals](docs/screenshots/07-dynamic-data-invoices.png)

![Inventory Dynamic Data Grid with Live Formula Valuation](docs/screenshots/08-dynamic-data-inventory.png)

![Customer Record Details with Related Invoices & Support Tickets](docs/screenshots/09-record-details-relationships.png)

### Reports, Security & Content Management
![Reports & Analytics](docs/screenshots/10-reports-analytics.png)

![Roles & Module-Level Permissions Matrix](docs/screenshots/12-roles-permissions.png)

![CMS Website Pages Management](docs/screenshots/13-cms-pages.png)

![WYSIWYG Rich-Text Editor](docs/screenshots/14-cms-wysiwyg-editor.png)

### Public Website, Blog & Authentication
| Public Home Page | Public Blog | Admin Sign-In | Forgot Password |
|---|---|---|---|
| ![Public Home](docs/screenshots/01-public-home.png) | ![Public Blog](docs/screenshots/02-public-blog.png) | ![Admin Login](docs/screenshots/03-admin-login.png) | ![Forgot Password](docs/screenshots/15-forgot-password.png) |

---

## Seeded Dynamic CRM Modules (8 Published, 62 Fields, 73 Records)

On startup in `Development` mode, [DbInitializer.cs](src/CMSStudio.Infrastructure/Persistence/DbInitializer.cs) and [ExtendedDemoSeeder.cs](src/CMSStudio.Infrastructure/Persistence/ExtendedDemoSeeder.cs) idempotently seed **8 interconnected modules**:

| Module | Sidebar Group | Prefix | Key Fields & Features | Seeded Records |
|---|---|---|---|---|
| **Employees** | CRM Modules | `EMP-` | Auto-number, Full Name, Unique Email, Phone, Department, Joining Date, Salary, Status | 12 |
| **Customers** | CRM Modules | `CUS-` | Customer Name, Company, Email, Phone, Address, Status (linked by Projects, Invoices, Tickets) | 8 |
| **Projects** | CRM Modules | `PRJ-` | Project Name, **Relation → Customers**, **Lookup → Employees**, Dates, Budget, Status | 10 |
| **Leads** | CRM Modules | `LED-` | Lead Name, Email, Phone, Source, **Lookup → Employees**, Deal Value, Status, Notes | 13 |
| **Invoices** | Finance | `INV-` | Auto-number, **Relation → Customers**, **Lookup → Projects**, Due Date, Subtotal, Tax %, **Formula Grand Total**, Status | 8 |
| **Properties** | Operations | `PRP-` | Auto-number, Title, City, Type, Area (sq ft), Price, **Lookup → Employees**, Status | 6 |
| **Inventory** | Operations | `SKU-` | Auto-number, Item Name, Category, Qty, Unit Price, **Formula Total Value (`[quantity] * [unit_price]`)**, In Stock, Status | 8 |
| **Support Tickets** | Operations | `TKT-` | Auto-number, Subject, **Relation → Customers**, **Lookup → Employees**, Priority, Channel, Status | 8 |

Also seeded in Development:
- **7 CMS Pages** (6 published + 1 hidden draft verifying public isolation)
- **7 Blog Posts** across 5 categories & 6 tags
- **3 Public Forms** (`contact-us` → Leads, `demo-request` → Leads, `support-request` → Support Tickets)
- **3 Workflows** (`New Lead Alert`, `High-Value Deal Alert`, `Critical Ticket Escalation`)
- **6 Dynamic Reports** (`Employees by Department`, `Project Budget by Status`, `Leads by Pipeline Stage`, `Inventory Value by Category`, `Invoices Total by Status`, `Support Tickets by Priority`)
- **5 Team Users** spanning `Super Admin`, `Editor`, `CRM Manager`, `Employee`, and `Viewer`
- **39 System Permissions** across 6 built-in roles

---

## Architecture

```mermaid
flowchart TD
    Web["CMSStudio.Web<br/>MVC + Razor + Admin Studio"] --> App["CMSStudio.Application<br/>DTOs, Interfaces, Validators"]
    Web --> Infra["CMSStudio.Infrastructure<br/>EF Core 10, Identity, Services"]
    Api["CMSStudio.API<br/>REST v1 + JWT + Swagger"] --> App
    Api --> Infra
    Infra --> App
    Infra --> Domain["CMSStudio.Domain<br/>Entities, Enums, Permissions"]
    App --> Domain
```

### Metadata-Driven Storage Strategy
Instead of generating physical SQL tables at runtime (which risks schema drift, SQL injection, migration issues, and cross-tenant leaks), CMS Studio persists:
- `DynamicModules`, `DynamicFields`, `DynamicFieldOptions`, `DynamicModuleViews`, `DynamicModuleRelationships` for schema metadata.
- `DynamicRecords` for the record envelope (`RecordNumber`, `DisplayTitle`, `OwnerId`, `Status`, `TenantId`, soft delete, `RowVersion`).
- `DynamicRecordValues` with strongly typed, indexed columns (`TextValue`, `LongTextValue`, `IntValue`, `DecimalValue`, `BoolValue`, `DateTimeValue`, `RelatedRecordId`, `FileId`, `JsonValue`).
- `DynamicRecordAttachments` & `DynamicRecordHistories` for files and field-level audit diffs.

See [docs/architecture/overview.md](docs/architecture/overview.md) for trade-offs and scaling paths.

---

## Supported Field Types (22)

`Text` · `Textarea` · `Integer` · `Decimal` · `Currency` · `Email` · `Phone` · `Url` · `Date` · `DateTime` · `Boolean` · `Dropdown` · `MultiSelect` · `Radio` · `Checkbox` · `File` · `Image` · `RichText` · `Lookup` · `Relation` · `AutoNumber` · `Formula`

---

## Solution Structure

```text
CMSStudio/
├── CMSStudio.sln
├── src/
│   ├── CMSStudio.Domain/          # Zero-dependency entities, enums, permissions
│   ├── CMSStudio.Application/     # Interfaces, DTOs, FluentValidation, safe Formula/CSV/Slug helpers
│   ├── CMSStudio.Infrastructure/  # EF Core 10, SQL Server, Identity, migrations, services, storage
│   ├── CMSStudio.Web/             # Public website + Admin Studio MVC app (Bootstrap 5 + Chart.js)
│   └── CMSStudio.API/             # Versioned JWT REST API + Swagger UI
├── tests/
│   ├── CMSStudio.UnitTests/       # Formula, CSV, slug, workflow & file signature unit tests
│   ├── CMSStudio.IntegrationTests/# End-to-end Module Builder, CRUD, CSV, CMS privacy & tenant tests
│   └── CMSStudio.ArchitectureTests/# Clean Architecture layer dependency tests
├── docs/
│   ├── architecture/overview.md
│   └── screenshots/               # High-resolution live application screenshots
└── .github/workflows/ci.yml
```

---

## REST API (`/api/v1`)

| Method | Endpoint | Auth | Description |
|---|---|---|---|
| `POST` | `/api/v1/auth/token` | Anonymous | Exchange credentials for a JWT Bearer token |
| `GET` | `/api/v1/modules` | JWT | List published dynamic CRM modules |
| `GET` | `/api/v1/modules/{slugOrId}` | JWT | Get module definition, fields & relationships |
| `POST` | `/api/v1/modules` | JWT (`crm.modules.create`) | Create a new dynamic module |
| `GET` | `/api/v1/modules/{slug}/records` | JWT | Paginated, searchable, sortable module records |
| `GET` | `/api/v1/modules/{slug}/records/{id}` | JWT | Get single record details & related items |
| `POST` | `/api/v1/modules/{slug}/records` | JWT | Create record with full server-side validation |
| `PUT` | `/api/v1/modules/{slug}/records/{id}` | JWT | Update record & log history diff |
| `DELETE` | `/api/v1/modules/{slug}/records/{id}` | JWT | Soft-delete record |
| `GET` | `/api/v1/pages` & `/api/v1/pages/{slug}` | Public | Fetch published CMS pages only |
| `GET` | `/api/v1/posts` | Public | Fetch published blog posts |
| `GET` | `/api/v1/media` | JWT (`cms.media.view`) | List media library files |
| `GET` | `/api/v1/forms` | JWT (`platform.forms.view`) | List form definitions |
| `POST` | `/api/v1/forms/{slug}/submit` | Public (rate-limited) | Submit public form (syncs to CRM module) |
| `GET` | `/api/v1/audit` | JWT (`security.audit.view`) | Query recent immutable audit entries |
| `GET` | `/api/v1/templates` | JWT (`platform.templates.view`) | List available & installed application templates |
| `POST` | `/api/v1/templates/import` | JWT (`platform.templates.manage`) | Validate & import a v1.0 JSON template manifest |
| `POST` | `/api/v1/templates/{id}/install` | JWT (`platform.templates.manage`) | Transactionally install template modules, reports & workflows |
| `POST` | `/api/v1/templates/{id}/uninstall` | JWT (`platform.templates.manage`) | Safely uninstall template (blocked if records exist) |
| `GET` | `/api/v1/dashboards` | JWT (`platform.dashboards.view`) | List personal & role-shared custom dashboards |
| `GET` | `/api/v1/dashboards/{id}/render` | JWT (`platform.dashboards.view`) | Render live authorized widget metrics & charts |
| `POST` | `/api/v1/dashboards` | JWT (`platform.dashboards.manage`) | Create or update a custom dashboard |
| `GET` | `/api/v1/search` | JWT | Permission-aware global search with highlights & history |
| `GET` | `/api/v1/search/suggest` | JWT | Instant search autocomplete suggestions (`Ctrl+K`) |
| `GET` / `POST` | `/api/v1/records/{slug}/{recordId}/comments` | JWT | Record comments & `@mention` notifications |

---

## Quick Start

### Prerequisites
- **.NET 10 SDK** (or .NET 11 SDK targeting `net10.0`)
- **Microsoft SQL Server** (`localhost` or `(localdb)\MSSQLLocalDB`)

### 1. Restore & Build
```bash
dotnet restore CMSStudio.sln
dotnet build CMSStudio.sln
```

### 2. Configure Database Connection
Update `ConnectionStrings:DefaultConnection` in `src/CMSStudio.Web/appsettings.json` (and `CMSStudio.API/appsettings.json`) if needed:
- Full SQL Server (default): `Server=localhost;Database=CMSStudioDb;Trusted_Connection=True;MultipleActiveResultSets=true;TrustServerCertificate=True;`
- LocalDB alternative: `Server=(localdb)\MSSQLLocalDB;Database=CMSStudioDb;Trusted_Connection=True;MultipleActiveResultSets=true;TrustServerCertificate=True;`

### 3. Apply Migrations (Optional — also runs automatically on startup)
```bash
dotnet tool restore
dotnet ef database update --project src/CMSStudio.Infrastructure --startup-project src/CMSStudio.Web
```

### 4. Run the Application
```bash
# Public Website + Admin Studio
dotnet run --project src/CMSStudio.Web --urls http://localhost:5150

# Optional: REST API + Swagger UI (/swagger)
dotnet run --project src/CMSStudio.API --urls http://localhost:5250
```

### 5. Development Demo Accounts
Only seeded when `ASPNETCORE_ENVIRONMENT=Development`:

| Role | Email | Password |
|---|---|---|
| **Super Admin** | `admin@cmsstudio.local` | `Admin@12345!` |
| **Editor** | `elena.editor@cmsstudio.local` | `Demo@12345!` |
| **CRM Manager** | `marcus.crm@cmsstudio.local` | `Demo@12345!` |
| **Employee** | `priya.emp@cmsstudio.local` | `Demo@12345!` |
| **Viewer** | `david.viewer@cmsstudio.local` | `Demo@12345!` |

> **Security reminder:** Rotate passwords and supply a strong `Jwt:SecretKey` (32+ chars) via environment variables or secret manager before any non-local deployment. Never seed demo credentials in Production.

---

## Automated Tests

```bash
dotnet test CMSStudio.sln
```

- **Unit Tests (`10`):** Slug & identifier sanitization, safe formula evaluation, CSV formula injection neutralization & parsing, workflow rule evaluation, magic-byte PNG vs spoofed-script upload validation.
- **Integration Tests (`3`):** Full Dynamic Module Builder + CRUD + Formula + Unique + Delete Guard + CSV Import/Export + Grouped Report lifecycle; CMS draft isolation; multi-tenant query filter isolation.
- **Architecture Tests (`3`):** Enforces Clean Architecture layer boundaries (`Domain` → zero dependencies, `Application` → no Infrastructure/Presentation, `Infrastructure` → no Presentation).

---

## Security Controls
- **Server-Side Authorization:** ASP.NET Core Identity policies (`perm:<code>`) + per-module CRUD flags + record-ownership scopes (`All`, `Own`, `None`).
- **Cookie & API Hardening:** `HttpOnly` / `SameSite=Lax` cookies, CSRF antiforgery tokens, JWT Bearer validation, rate limiting on login/forms/API, security headers middleware.
- **Upload Safety:** Strict extension allow-list + magic-byte content signature checks + randomized GUID filenames (15 MB max).
- **Injection Protection:** Parameterized EF Core LINQ queries, allow-listed sort columns, CWE-1236 CSV formula neutralization, and a side-effect-free recursive-descent arithmetic parser for Formula fields (no `eval`, no dynamic SQL).
- **Compliance:** Immutable `AuditLogs` and per-record `DynamicRecordHistories`.
- **Multi-Tenancy Foundation:** Global EF Core tenant query filters across auditable entities.

---

## Completed Enterprise Enhancements
- [x] **WYSIWYG rich-text editor** (built-in zero-dependency rich-text toolbar + live HTML source toggle, offline-ready, dark-mode compatible) for CMS Pages & Blog Posts
- [x] **Native Excel (`.xlsx`) export** via ClosedXML (styled headers, auto-filter, frozen row, CWE-1236 formula-injection safe) alongside CSV for Dynamic Records, Form Submissions, and Reports
- [x] **Full SMTP-backed Forgot / Reset Password flow** with Identity URL-safe tokens, anti-enumeration confirmation, rate limiting, and audit logging
- [x] **Conditional field visibility rule builder UI** inside the Dynamic Module Builder with live form evaluation (`Equals`, `NotEquals`, `Contains`, `IsNotEmpty`)
- [x] **Optional Hangfire distributed job runner** (`BackgroundJobs:Provider = "Hangfire"`) with SQL Server storage and admin-only `/Admin/Jobs` dashboard alongside the zero-config `"BuiltIn"` scheduler
- [x] **Pluggable Cloud Storage providers** (`Storage:Provider = "Local" | "AzureBlob" | "S3"`) with shared magic-byte signature validation
- [x] **Built-in Full-Access role UI indicator** for `Super Admin` and `Administrator` on the Module-Level Permissions matrix

### Switching Storage & Background Job Providers (`appsettings.json`)
```json
{
  "Storage": {
    "Provider": "Local",
    "AzureBlob": { "ConnectionString": "", "ContainerName": "cmsstudio-media", "PublicBaseUrl": "" },
    "S3": { "BucketName": "", "Region": "us-east-1", "AccessKey": "", "SecretKey": "", "ServiceUrl": "", "PublicBaseUrl": "" }
  },
  "BackgroundJobs": {
    "Provider": "BuiltIn"
  }
}
```
Set `Storage:Provider` to `"AzureBlob"` or `"S3"`, or set `BackgroundJobs:Provider` to `"Hangfire"` for multi-node SaaS deployments (Hangfire dashboard mounted at `/Admin/Jobs` for `Super Admin` / `Administrator`).

## License
Released under the [MIT License](LICENSE).
