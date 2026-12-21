using System.Globalization;
using System.IO.Compression;
using System.Security;
using System.Text;
using Rems.Modules.Reports.Domain;
using Rems.Modules.Reports.Features.Evaluation;

namespace Rems.Modules.Reports.Features.Export;

public sealed record ReportExportFile(byte[] Content, string ContentType, string FileName);

/// <summary>
/// Writes a dataset result as CSV (UTF-8 with BOM) or as a minimal OOXML workbook (.xlsx)
/// built with System.IO.Compression so no third-party spreadsheet package is required.
/// </summary>
public static class ReportExporters
{
    public const string CsvContentType = "text/csv";
    public const string ExcelContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    public static ReportExportFile Build(ReportDatasetResultDto result, ExportFormat format, string baseName) =>
        format == ExportFormat.Excel
            ? new ReportExportFile(ToExcel(result), ExcelContentType, $"{baseName}.xlsx")
            : new ReportExportFile(ToCsv(result), CsvContentType, $"{baseName}.csv");

    public static byte[] ToCsv(ReportDatasetResultDto result)
    {
        var text = new StringBuilder();
        text.AppendLine(string.Join(",", result.Columns.Select(c => EscapeCsv(c.Label))));
        foreach (var row in result.Rows)
        {
            text.AppendLine(string.Join(",",
                result.Columns.Select(c => EscapeCsv(FormatValue(row.GetValueOrDefault(c.Key))))));
        }

        var preamble = Encoding.UTF8.GetPreamble();
        var body = Encoding.UTF8.GetBytes(text.ToString());
        var bytes = new byte[preamble.Length + body.Length];
        Buffer.BlockCopy(preamble, 0, bytes, 0, preamble.Length);
        Buffer.BlockCopy(body, 0, bytes, preamble.Length, body.Length);
        return bytes;
    }

    public static byte[] ToExcel(ReportDatasetResultDto result)
    {
        using var stream = new MemoryStream();
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            AddEntry(archive, "[Content_Types].xml", ContentTypesXml);
            AddEntry(archive, "_rels/.rels", RootRelsXml);
            AddEntry(archive, "xl/workbook.xml", WorkbookXml(result.Name));
            AddEntry(archive, "xl/_rels/workbook.xml.rels", WorkbookRelsXml);
            AddEntry(archive, "xl/styles.xml", StylesXml);
            AddEntry(archive, "xl/worksheets/sheet1.xml", WorksheetXml(result));
        }
        return stream.ToArray();
    }

    private static string WorksheetXml(ReportDatasetResultDto result)
    {
        var sheet = new StringBuilder();
        sheet.Append("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>");
        sheet.Append("<worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\"><sheetData>");
        AppendRow(sheet, 1, result.Columns.Select(c => (object?)c.Label).ToArray(), header: true);
        for (var i = 0; i < result.Rows.Count; i++)
        {
            var row = result.Rows[i];
            AppendRow(sheet, i + 2,
                result.Columns.Select(c => row.GetValueOrDefault(c.Key)).ToArray(), header: false);
        }
        sheet.Append("</sheetData></worksheet>");
        return sheet.ToString();
    }

    private static void AppendRow(StringBuilder sheet, int rowIndex, IReadOnlyList<object?> values, bool header)
    {
        sheet.Append($"<row r=\"{rowIndex}\">");
        for (var index = 0; index < values.Count; index++)
        {
            var reference = $"{ColumnLetter(index)}{rowIndex}";
            var value = values[index];
            var style = header ? " s=\"1\"" : string.Empty;
            if (!header && IsNumeric(value))
            {
                sheet.Append($"<c r=\"{reference}\"{style}><v>{FormatNumeric(value!)}</v></c>");
            }
            else
            {
                sheet.Append($"<c r=\"{reference}\" t=\"inlineStr\"{style}><is><t xml:space=\"preserve\">");
                sheet.Append(Xml(FormatValue(value)));
                sheet.Append("</t></is></c>");
            }
        }
        sheet.Append("</row>");
    }

    private static string ColumnLetter(int index)
    {
        var label = string.Empty;
        var number = index + 1;
        while (number > 0)
        {
            var remainder = (number - 1) % 26;
            label = (char)('A' + remainder) + label;
            number = (number - 1) / 26;
        }
        return label;
    }

    private static bool IsNumeric(object? value) =>
        value is byte or short or int or long or float or double or decimal;

    private static string FormatNumeric(object value) => value switch
    {
        decimal number => number.ToString(CultureInfo.InvariantCulture),
        double number => number.ToString("R", CultureInfo.InvariantCulture),
        float number => number.ToString("R", CultureInfo.InvariantCulture),
        _ => Convert.ToString(value, CultureInfo.InvariantCulture) ?? "0"
    };

    private static string FormatValue(object? value) => value switch
    {
        null => string.Empty,
        string text => text,
        decimal number => number.ToString(CultureInfo.InvariantCulture),
        double number => number.ToString("R", CultureInfo.InvariantCulture),
        float number => number.ToString("R", CultureInfo.InvariantCulture),
        bool flag => flag ? "true" : "false",
        DateTimeOffset moment => moment.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
        DateTime moment => moment.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
        DateOnly day => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        _ => Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty
    };

    private static string EscapeCsv(string? value)
    {
        value ??= string.Empty;
        return value.IndexOfAny([',', '"', '\r', '\n']) >= 0
            ? $"\"{value.Replace("\"", "\"\"")}\""
            : value;
    }

    private static string Xml(string? value) => SecurityElement.Escape(value ?? string.Empty) ?? string.Empty;

    private static string WorkbookXml(string? name)
    {
        var invalid = new[] { '[', ']', ':', '*', '?', '/', '\\' };
        var cleaned = new string((name ?? "Report")
            .Where(c => !invalid.Contains(c) && !char.IsControl(c))
            .ToArray()).Trim();
        if (cleaned.Length == 0) cleaned = "Report";
        if (cleaned.Length > 31) cleaned = cleaned[..31];

        return "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
               "<workbook xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" " +
               "xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\">" +
               $"<sheets><sheet name=\"{Xml(cleaned)}\" sheetId=\"1\" r:id=\"rId1\"/></sheets></workbook>";
    }

    private static void AddEntry(ZipArchive archive, string path, string content)
    {
        var entry = archive.CreateEntry(path, CompressionLevel.Optimal);
        using var stream = entry.Open();
        using var writer = new StreamWriter(stream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        writer.Write(content);
    }

    private const string ContentTypesXml =
        "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
        "<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\">" +
        "<Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/>" +
        "<Default Extension=\"xml\" ContentType=\"application/xml\"/>" +
        "<Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/>" +
        "<Override PartName=\"/xl/worksheets/sheet1.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/>" +
        "<Override PartName=\"/xl/styles.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml\"/>" +
        "</Types>";

    private const string RootRelsXml =
        "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
        "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">" +
        "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"xl/workbook.xml\"/>" +
        "</Relationships>";

    private const string WorkbookRelsXml =
        "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
        "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">" +
        "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet1.xml\"/>" +
        "<Relationship Id=\"rId2\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles\" Target=\"styles.xml\"/>" +
        "</Relationships>";

    private const string StylesXml =
        "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
        "<styleSheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\">" +
        "<fonts count=\"2\"><font><sz val=\"11\"/><name val=\"Calibri\"/></font><font><b/><sz val=\"11\"/><name val=\"Calibri\"/></font></fonts>" +
        "<fills count=\"2\"><fill><patternFill patternType=\"none\"/></fill><fill><patternFill patternType=\"gray125\"/></fill></fills>" +
        "<borders count=\"1\"><border><left/><right/><top/><bottom/><diagonal/></border></borders>" +
        "<cellStyleXfs count=\"1\"><xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\"/></cellStyleXfs>" +
        "<cellXfs count=\"2\"><xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\"/>" +
        "<xf numFmtId=\"0\" fontId=\"1\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyFont=\"1\"/></cellXfs>" +
        "</styleSheet>";
}
