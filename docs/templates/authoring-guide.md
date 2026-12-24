# Authoring CMS Studio Application Templates

CMS Studio templates are portable, versioned **JSON manifest packages** that install complete business applications (modules, fields, relationships, reports, and workflows) with a single click — without writing C# or modifying core source code.

## File Location
Save community templates under:
```text
templates/<YourAppName>/template.json
```

## Schema v1.0 Structure
```json
{
  "schemaVersion": "1.0",
  "code": "clinic-management",
  "name": "Clinic Management",
  "version": "1.0.0",
  "category": "Healthcare",
  "description": "Manage patients, appointments, and billing.",
  "icon": "bi-heart-pulse",
  "author": "Your Name",
  "minPlatformVersion": "1.0.0",
  "modules": [
    {
      "name": "Patient",
      "displayName": "Patient",
      "pluralName": "Patients",
      "slug": "clinic-patients",
      "navigationGroup": "Clinic",
      "autoNumberPrefix": "PAT-",
      "fields": [
        { "name": "full_name", "label": "Full Name", "fieldType": "Text", "isRequired": true, "isPrimaryTitle": true, "showInGrid": true },
        { "name": "status", "label": "Status", "fieldType": "Dropdown", "optionsCsv": "Active,Discharged", "defaultValue": "Active", "isFilterable": true, "showInGrid": true }
      ]
    }
  ],
  "relationships": [],
  "reports": [],
  "workflows": []
}
```

## Validation Rules (`TemplateManifestValidator`)
- Maximum file size: **512 KB**
- Supported `schemaVersion`: `"1.0"`
- Unique `code` and unique module `slug`s within the manifest
- Safe field identifiers (`[a-z_][a-z0-9_]*`, max 64 chars)
- `Lookup` / `Relation` fields must specify `targetModuleSlug` (referencing a module in the manifest or an already-installed module)
- Never include SQL or executable code; formulas use the safe arithmetic parser (`[qty] * [price]`)
- All installations run inside a database transaction and roll back cleanly on failure
