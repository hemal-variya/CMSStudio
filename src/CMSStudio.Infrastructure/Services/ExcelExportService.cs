using ClosedXML.Excel;
using CMSStudio.Application.Interfaces;

namespace CMSStudio.Infrastructure.Services;

public sealed class ExcelExportService : IExcelExportService
{
    public byte[] BuildWorkbook(string sheetName, IReadOnlyList<string> headers, IEnumerable<IReadOnlyList<string?>> rows)
    {
        var safeSheet = SanitizeSheetName(sheetName);
        using var workbook = new XLWorkbook();
        var ws = workbook.Worksheets.Add(safeSheet);

        // Styled header row
        for (var c = 0; c < headers.Count; c++)
        {
            var cell = ws.Cell(1, c + 1);
            cell.Value = headers[c];
            cell.Style.Font.Bold = true;
            cell.Style.Font.FontColor = XLColor.White;
            cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#0f172a");
            cell.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
        }
        ws.Row(1).Height = 24;

        var rowIdx = 2;
        foreach (var row in rows)
        {
            for (var c = 0; c < headers.Count && c < row.Count; c++)
            {
                var raw = row[c] ?? string.Empty;
                var cell = ws.Cell(rowIdx, c + 1);
                // Neutralize spreadsheet formula injection (CWE-1236)
                if (raw.Length > 0 && raw[0] is '=' or '+' or '-' or '@')
                {
                    cell.Value = "'" + raw;
                }
                else if (decimal.TryParse(raw, System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out var num) &&
                         !raw.StartsWith('0') && raw.Length <= 15)
                {
                    cell.Value = num;
                }
                else
                {
                    cell.Value = raw;
                }
            }
            rowIdx++;
        }

        if (headers.Count > 0)
        {
            ws.Range(1, 1, Math.Max(1, rowIdx - 1), headers.Count).SetAutoFilter();
            ws.Columns(1, headers.Count).AdjustToContents(1, Math.Min(rowIdx, 500), 10, 50);
        }
        ws.SheetView.FreezeRows(1);

        using var ms = new MemoryStream();
        workbook.SaveAs(ms);
        return ms.ToArray();
    }

    private static string SanitizeSheetName(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return "Export";
        var invalid = new[] { '\\', '/', '?', '*', '[', ']', ':' };
        var cleaned = new string(name.Where(ch => !invalid.Contains(ch)).ToArray()).Trim();
        if (cleaned.Length == 0) return "Export";
        return cleaned.Length > 31 ? cleaned[..31] : cleaned;
    }
}
