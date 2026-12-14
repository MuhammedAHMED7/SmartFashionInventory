using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Xml;
using SmartFashionInventory.Contracts;

namespace SmartFashionInventory.Api.Operations;

internal static class ReportExport
{
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");
    private static readonly TimeZoneInfo Istanbul = TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul");
    private static readonly string[] Headers = ["Tarih", "Belge", "Ad", "SKU", "Konum", "Durum", "Miktar", "Rezerve", "Kullanılabilir"];
    private static readonly string[] Financial = ["Satış / Alım (TRY)", "İade (TRY)", "Net (TRY)"];

    internal static byte[] Csv(ReportPage report)
    {
        using var output = new MemoryStream();
        using (var writer = new StreamWriter(output, new UTF8Encoding(true), leaveOpen: true))
        {
            writer.WriteLine(string.Join(';', Columns(report.Financial).Select(Quoted)));
            foreach (var row in report.Rows)
                writer.WriteLine(string.Join(';', Cells(row, report.Financial).Select(x => Quoted(x is string text ?
                    Protect(text) : x is decimal money ? money.ToString("0.00", Turkish) : Convert.ToString(x, Turkish) ?? ""))));
        }
        return output.ToArray();
    }

    internal static byte[] Excel(ReportPage report)
    {
        using var stream = new MemoryStream();
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            WriteText(archive, "[Content_Types].xml", """
                <Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">
                <Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/>
                <Default Extension="xml" ContentType="application/xml"/>
                <Override PartName="/xl/workbook.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml"/>
                <Override PartName="/xl/worksheets/sheet1.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml"/>
                <Override PartName="/xl/styles.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml"/>
                </Types>
                """);
            WriteText(archive, "_rels/.rels", """
                <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
                <Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="xl/workbook.xml"/>
                </Relationships>
                """);
            WriteText(archive, "xl/workbook.xml", """
                <workbook xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main" xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships">
                <sheets><sheet name="Rapor" sheetId="1" r:id="rId1"/></sheets></workbook>
                """);
            WriteText(archive, "xl/_rels/workbook.xml.rels", """
                <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
                <Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet" Target="worksheets/sheet1.xml"/>
                <Relationship Id="rId2" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles" Target="styles.xml"/>
                </Relationships>
                """);
            WriteText(archive, "xl/styles.xml", """
                <styleSheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main">
                <fonts count="1"><font><sz val="11"/><name val="Calibri"/></font></fonts>
                <fills count="2"><fill><patternFill patternType="none"/></fill><fill><patternFill patternType="gray125"/></fill></fills>
                <borders count="1"><border><left/><right/><top/><bottom/><diagonal/></border></borders>
                <cellStyleXfs count="1"><xf numFmtId="0" fontId="0" fillId="0" borderId="0"/></cellStyleXfs>
                <cellXfs count="2"><xf numFmtId="0" fontId="0" fillId="0" borderId="0" xfId="0"/>
                <xf numFmtId="2" fontId="0" fillId="0" borderId="0" xfId="0" applyNumberFormat="1"/></cellXfs>
                <cellStyles count="1"><cellStyle name="Normal" xfId="0" builtinId="0"/></cellStyles>
                </styleSheet>
                """);
            using var xml = XmlWriter.Create(archive.CreateEntry("xl/worksheets/sheet1.xml").Open(),
                new XmlWriterSettings { Encoding = new UTF8Encoding(false), CloseOutput = true });
            xml.WriteStartElement("worksheet", "http://schemas.openxmlformats.org/spreadsheetml/2006/main");
            xml.WriteStartElement("sheetData");
            Row(Columns(report.Financial));
            foreach (var row in report.Rows) Row(Cells(row, report.Financial));
            xml.WriteEndElement();
            xml.WriteEndElement();

            void Row(IEnumerable<object?> values)
            {
                xml.WriteStartElement("row");
                foreach (var item in values)
                {
                    xml.WriteStartElement("c");
                    if (item is string || item is null)
                    {
                        xml.WriteAttributeString("t", "inlineStr");
                        xml.WriteStartElement("is");
                        var text = item as string ?? "";
                        xml.WriteElementString("t", string.Concat(text.Where(XmlConvert.IsXmlChar)));
                        xml.WriteEndElement();
                    }
                    // Excel numeric cells have 15 significant digits. Preserve larger values as explicit text.
                    else if (item is decimal amount && decimal.Abs(amount) >= 10_000_000_000_000m ||
                             item is long count && Math.Abs((decimal)count) >= 1_000_000_000_000_000m)
                    {
                        xml.WriteAttributeString("t", "inlineStr");
                        xml.WriteStartElement("is");
                        xml.WriteElementString("t", Convert.ToString(item, Turkish));
                        xml.WriteEndElement();
                    }
                    else
                    {
                        if (item is decimal) xml.WriteAttributeString("s", "1");
                        xml.WriteElementString("v", Convert.ToString(item, CultureInfo.InvariantCulture));
                    }
                    xml.WriteEndElement();
                }
                xml.WriteEndElement();
            }
        }
        return stream.ToArray();
    }

    private static string[] Columns(bool financial) => financial ? Headers.Concat(Financial).ToArray() : Headers;

    private static object?[] Cells(ReportRow row, bool money)
    {
        object?[] values = [row.At is { } time ? TimeZoneInfo.ConvertTime(time, Istanbul).ToString("dd.MM.yyyy HH:mm", Turkish) : null,
            row.Reference, row.Name, row.Sku, row.Location, row.Status, row.Quantity, row.Reserved, row.Available];
        return money ? [.. values, row.GrossKurus / 100m, row.ReturnedKurus / 100m, row.NetKurus / 100m] : values;
    }

    private static string Protect(string text)
    {
        var start = text.TrimStart();
        return (start.Length > 0 && start[0] is '=' or '+' or '-' or '@' || text.Length > 0 && text[0] is '\t' or '\r' or '\n')
            ? "'" + text : text;
    }

    private static string Quoted(string text) => "\"" + text.Replace("\"", "\"\"") + "\"";

    private static void WriteText(ZipArchive zip, string path, string value)
    {
        using var writer = new StreamWriter(zip.CreateEntry(path).Open(), new UTF8Encoding(false));
        writer.Write(value);
    }
}
