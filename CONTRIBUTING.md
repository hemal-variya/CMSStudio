# Contributing to CMS Studio

Thank you for helping make **CMS Studio** a stronger open-source business application platform!

## Ways to Contribute
- **Application Templates** (`templates/<AppName>/template.json`): Ready-made CRM apps (HR, Clinic, School, Real Estate, Fleet, etc.) — zero C# required! See [docs/templates/authoring-guide.md](docs/templates/authoring-guide.md).
- **Dashboard Widgets & Reports:** New visualization widgets and aggregation modes.
- **Core Platform Features:** Bug fixes, accessibility improvements, tests, and performance tuning.
- **Documentation & Guides:** Tutorials, deployment recipes, and localization packs.

## Development Workflow
1. Fork the repository and create a branch (`feat/my-feature` or `template/clinic-suite`).
2. Restore & build: `dotnet restore CMSStudio.sln && dotnet build CMSStudio.sln`.
3. Run tests: `dotnet test CMSStudio.sln`.
4. Open a Pull Request describing your changes, screenshots (for UI changes), and test coverage.

## Architectural Rules
- Keep `CMSStudio.Domain` free of external dependencies (no EF Core, no ASP.NET).
- Never generate SQL tables at runtime or execute untrusted user-supplied expressions.
- Enforce authorization server-side via `IPermissionService` and ASP.NET Core policies.
- Preserve multi-tenant query filters on all new auditable entities.
