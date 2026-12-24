using CMSStudio.Application.Common;

namespace CMSStudio.UnitTests;

public class TemplateManifestValidatorTests
{
    [Fact]
    public void ParseAndValidate_AcceptsValidManifest()
    {
        const string json = """
        {
          "schemaVersion": "1.0",
          "code": "clinic-app",
          "name": "Clinic App",
          "version": "1.0.0",
          "modules": [
            {
              "name": "Patient",
              "pluralName": "Patients",
              "slug": "clinic-patients",
              "fields": [
                { "name": "full_name", "label": "Full Name", "fieldType": "Text", "isRequired": true, "isPrimaryTitle": true }
              ]
            }
          ]
        }
        """;

        var res = TemplateManifestValidator.ParseAndValidate(json);
        Assert.True(res.Succeeded);
        Assert.Equal("clinic-app", res.Value!.Code);
    }

    [Fact]
    public void ParseAndValidate_RejectsBadSchemaVersion_And_DuplicateSlugs_And_BrokenLookup()
    {
        const string json = """
        {
          "schemaVersion": "9.9",
          "code": "bad-app",
          "name": "Bad App",
          "version": "invalid",
          "modules": [
            {
              "name": "One",
              "slug": "dup-slug",
              "fields": [
                { "name": "ref", "label": "Ref", "fieldType": "Lookup" }
              ]
            },
            {
              "name": "Two",
              "slug": "dup-slug",
              "fields": [
                { "name": "a", "label": "A", "fieldType": "Text" }
              ]
            }
          ]
        }
        """;

        var res = TemplateManifestValidator.ParseAndValidate(json);
        Assert.False(res.Succeeded);
        Assert.Contains(res.Errors, e => e.Contains("schemaVersion"));
        Assert.Contains(res.Errors, e => e.Contains("semantic version"));
        Assert.Contains(res.Errors, e => e.Contains("Duplicate module slug"));
        Assert.Contains(res.Errors, e => e.Contains("targetModuleSlug"));
    }

    [Fact]
    public void ParseAndValidate_RejectsOversizedPayload()
    {
        var huge = new string('a', TemplateManifestValidator.MaxManifestBytes + 100);
        var res = TemplateManifestValidator.ParseAndValidate(huge);
        Assert.False(res.Succeeded);
        Assert.Contains(res.Errors, e => e.Contains("512 KB"));
    }
}
