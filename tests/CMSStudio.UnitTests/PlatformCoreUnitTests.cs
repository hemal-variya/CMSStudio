using System.Text;
using CMSStudio.Application.Common;
using CMSStudio.Domain.Entities.Platform;
using CMSStudio.Infrastructure.Services;
using CMSStudio.Infrastructure.Storage;
using Microsoft.Extensions.Configuration;

namespace CMSStudio.UnitTests;

public class PlatformCoreUnitTests
{
    [Theory]
    [InlineData("Hello World!", "hello-world")]
    [InlineData("  Dynamic CRM — Module #1 ", "dynamic-crm-module-1")]
    [InlineData("Café & Bistro", "cafe-bistro")]
    public void SlugHelper_GeneratesCleanSlugs(string input, string expected)
    {
        Assert.Equal(expected, SlugHelper.GenerateSlug(input));
    }

    [Theory]
    [InlineData("Full Name", "full_name")]
    [InlineData("123code", "f_123code")]
    [InlineData("drop table; --", "drop_table")]
    public void SlugHelper_SanitizesIdentifiers(string input, string expected)
    {
        var result = SlugHelper.ToSafeFieldName(input);
        Assert.Equal(expected, result);
        Assert.True(SlugHelper.IsSafeIdentifier(result));
    }

    [Fact]
    public void FormulaEvaluator_EvaluatesSafeArithmeticWithVariables()
    {
        var vars = new Dictionary<string, decimal> { ["qty"] = 4, ["price"] = 25.5m };
        Assert.Equal(102m, FormulaEvaluator.Evaluate("[qty] * [price]", vars));
        Assert.Equal(112m, FormulaEvaluator.Evaluate("([qty] * [price]) + 10", vars));
        Assert.Equal(0m, FormulaEvaluator.Evaluate("100 / 0", vars));
        Assert.Null(FormulaEvaluator.Evaluate("System.IO.File.Delete('x')", vars));
    }

    [Fact]
    public void CsvSafeHelper_NeutralizesFormulaInjectionAndRoundTrips()
    {
        Assert.Equal("'=CMD|' /C calc'!A0", CsvSafeHelper.EscapeCell("=CMD|' /C calc'!A0"));
        Assert.Equal("'+1+1", CsvSafeHelper.EscapeCell("+1+1"));
        Assert.Equal("\"Hello, \"\"World\"\"\"", CsvSafeHelper.EscapeCell("Hello, \"World\""));

        var parsed = CsvSafeHelper.ParseCsv("Name,Email\n\"Doe, John\",john@example.com\nJane,jane@example.com");
        Assert.Equal(3, parsed.Count);
        Assert.Equal("Doe, John", parsed[1][0]);
        Assert.Equal("jane@example.com", parsed[2][1]);
    }

    [Fact]
    public void WorkflowRules_EvaluatesAllOperators()
    {
        var vals = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["status"] = "Qualified",
            ["deal_value"] = "50000",
            ["notes"] = "Enterprise client"
        };

        Assert.True(WorkflowService.EvaluateRules([
            new WorkflowRule { FieldName = "status", Operator = "Equals", CompareValue = "qualified" },
            new WorkflowRule { FieldName = "deal_value", Operator = "GreaterThan", CompareValue = "25000" },
            new WorkflowRule { FieldName = "notes", Operator = "Contains", CompareValue = "Enterprise" }
        ], vals));

        Assert.False(WorkflowService.EvaluateRules([
            new WorkflowRule { FieldName = "deal_value", Operator = "LessThan", CompareValue = "1000" }
        ], vals));
    }

    [Fact]
    public void FileSignatureValidator_AcceptsRealPngAndRejectsSpoofedPng()
    {
        var config = new ConfigurationBuilder().Build();
        var validator = new LocalFileStorageService(null!, config, null!);

        using var realPng = new MemoryStream([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00, 0x00, 0x0D]);
        Assert.True(validator.ValidateFileSignature(realPng, ".png", out var cat));
        Assert.Equal("Image", cat);

        using var spoofedPng = new MemoryStream(Encoding.UTF8.GetBytes("<script>alert(1)</script>"));
        Assert.False(validator.ValidateFileSignature(spoofedPng, ".png", out _));
    }

    [Fact]
    public void ExcelExportService_GeneratesValidXlsxWorkbook()
    {
        var svc = new ExcelExportService();
        var bytes = svc.BuildWorkbook("Employees:Test/2026", ["Name", "Salary", "Note"],
        [
            ["Aarav Mehta", "112000", "=CMD|' /C calc'!A0"],
            ["Priya Nair", "105000", "Product Manager"]
        ]);

        Assert.True(bytes.Length > 200);
        // .xlsx files are ZIP archives starting with PK (0x50 0x4B)
        Assert.Equal(0x50, bytes[0]);
        Assert.Equal(0x4B, bytes[1]);
    }
}
