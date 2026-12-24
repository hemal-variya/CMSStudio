# Security Policy

## Reporting a Vulnerability
Please **do not** open public issues for security vulnerabilities. Use GitHub Security Advisories (private vulnerability reporting) with:
- Affected route, API endpoint, or service
- Reproduction steps or minimal proof of concept
- Potential impact

## Core Security Guarantees
- Server-side authorization via ASP.NET Core Identity policies and `IPermissionService`
- Magic-byte file upload validation across Local, Azure Blob, and S3 providers
- Spreadsheet formula injection neutralization (CWE-1236) on CSV and Excel exports
- Side-effect-free arithmetic parser for Formula fields (never `eval` or dynamic SQL)
- Strict Template Manifest JSON validation (512 KB size limit, schema version checks, safe identifier checks)
- Global EF Core tenant & soft-delete query filters across auditable entities
