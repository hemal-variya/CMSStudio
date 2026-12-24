# CMS Studio — Architecture Overview

## Clean Architecture Layers

```mermaid
flowchart TD
    Web["CMSStudio.Web (MVC + Razor + Admin Studio)"] --> App["CMSStudio.Application (DTOs, Interfaces, Validators)"]
    Web --> Infra["CMSStudio.Infrastructure (EF Core 10, Identity, Services)"]
    Api["CMSStudio.API (REST + JWT + Swagger)"] --> App
    Api --> Infra
    Infra --> App
    Infra --> Domain["CMSStudio.Domain (Entities, Enums, Permissions)"]
    App --> Domain
```

Dependency rules are enforced by `tests/CMSStudio.ArchitectureTests`:
- `CMSStudio.Domain` has **zero** outward dependencies (not even EF Core).
- `CMSStudio.Application` has **zero** references to `Infrastructure`, `Web`, or `API`.
- `CMSStudio.Infrastructure` has **zero** references to `Web` or `API`.

## Dynamic CRM Storage Strategy

Rather than issuing `CREATE TABLE` DDL at runtime (which risks SQL injection, backup drift, migration breakage, and cross-tenant hazards), CMS Studio uses **metadata-driven typed storage**:

- `DynamicModules`: module definition, slug, icon, navigation group, publish state, auto-number counter.
- `DynamicFields` & `DynamicFieldOptions`: typed field definitions, validation constraints, section/grid layout, dropdown options, lookup targets, and safe formula expressions.
- `DynamicModuleRelationships`: explicit cross-module relationship metadata (e.g. `Projects -> Customers`).
- `DynamicRecords`: core record envelope (`RecordNumber`, `DisplayTitle`, `OwnerId`, `Status`, `TenantId`, soft delete, `RowVersion`).
- `DynamicRecordValues`: strongly typed, indexed value columns (`TextValue`, `LongTextValue`, `IntValue`, `DecimalValue`, `BoolValue`, `DateTimeValue`, `RelatedRecordId`, `FileId`, `JsonValue`).
- `DynamicRecordAttachments` & `DynamicRecordHistories`: file links and field-level change diffs.

### Trade-offs & Scaling Path
- **Strengths**: Zero schema churn, instant publishing, full multi-tenant isolation, safe parameterized querying, effortless backup/restore.
- **Limitations**: High-volume analytical modules (>1M records per module) incur EAV joins when filtering across many fields simultaneously. For those workloads, add optional JSON-projected read models or materialized reporting tables per module.

## Security Controls
- Server-side authorization policies (`perm:<code>`) + module/record-level access scopes (`All`, `Own`, `None`).
- Cookie auth (`HttpOnly`, `SameSite=Lax`, secure in production) for Admin Studio; JWT Bearer for REST API.
- Rate limiting on login, public forms, and API endpoints.
- Global Antiforgery (CSRF) tokens on all state-changing MVC forms.
- Magic-byte file signature checks + GUID filenames on uploads.
- Spreadsheet formula injection neutralization (CWE-1236) on CSV exports.
- Safe recursive-descent arithmetic evaluator for Formula fields — never executes arbitrary code or SQL.
