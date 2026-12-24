# CMS Studio Roadmap

## v1.0 — Core Platform (Completed)
- Clean Architecture .NET 10 + EF Core 10 + SQL Server
- Enterprise CMS, WYSIWYG editor, Blog, Menus, Magic-byte Media Library, SEO/Sitemap
- Dynamic CRM Module Builder (22 field types, Formulas, Lookups, Relations, Conditional Visibility)
- Dynamic CRUD Engine, CSV/Excel exports, Forms, Workflows, Reports, RBAC, Audit Log, REST API v1
- Local / Azure Blob / S3 storage & Built-in / Hangfire job runners

## v1.1 — Template Gallery & Custom Dashboards (Completed)
- Application Template Gallery with 5 installable JSON app packages & transactional rollback
- Custom Dashboard Builder with drag-and-drop widgets, sharing & per-widget authorization
- Open-source contributor templates & documentation

## v1.2 — Visual Builders & Productivity (Completed)
- Global search across CRM modules, CMS pages, blog posts & media (`Ctrl+K`)
- Advanced saved views with `AND` / `OR` filter conditions & role sharing
- Drag-and-drop Kanban board & Month Calendar views for dynamic modules
- Notification Center with user preferences
- Record-level comments & `@mentions`

## v1.3 — Visual Builders & Developer Ecosystem (Planned)
- Plugin SDK (`CMSStudio.Plugin.Abstractions`) & lifecycle hooks
- Outbound Webhooks with HMAC signatures, retries & delivery logs
- Community Theme & Language packs

## v1.4 — Enterprise SaaS (Planned)
- Full tenant provisioning & management console
- OpenID Connect / SSO & TOTP Authenticator MFA
- Automated backup/restore scheduler

## v2.0 — Optional AI Layer (Planned)
- `IAIProvider` abstraction
- AI Module Generator, Form Generator & Content Assistant
