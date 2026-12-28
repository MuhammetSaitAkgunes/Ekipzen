using System.Globalization;
using System.IO.Compression;
using System.Xml;

namespace Ekipzen.Infrastructure.Spreadsheets;

/// <summary>Bugünkü Excel biçimi (.xlsx): birkaç XML dosyası taşıyan bir zip.</summary>
/// <remarks>
/// ClosedXML yalnız testlerdedir: uygulamaya altı paket daha getirir. Biçim: ECMA-376 (SpreadsheetML), hücrelerdeki metin
/// satır içi yazılır.
/// </remarks>
public static class XlsxWriter
{
    private const string Main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private const string Links = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private const string PackageLinks = "http://schemas.openxmlformats.org/package/2006/relationships";
    private const string SheetType = "application/vnd.openxmlformats-officedocument.spreadsheetml.";

    /// <summary><see cref="CellLook"/> sırasıyla: sayı biçimi (49 metin, 0 genel, 4 iki ondalık, 164 tarih) ve yazı tipi.</summary>
    private const string Styles = $"""
        <styleSheet xmlns="{Main}">
        <numFmts count="1"><numFmt numFmtId="164" formatCode="dd/mm/yyyy"/></numFmts>
        <fonts count="3"><font><sz val="11"/><name val="Calibri"/></font><font><b/><sz val="11"/><name val="Calibri"/></font>
        <font><b/><sz val="11"/><color rgb="FFFF0000"/><name val="Calibri"/></font></fonts>
        <fills count="2"><fill><patternFill patternType="none"/></fill><fill><patternFill patternType="gray125"/></fill></fills>
        <borders count="1"><border/></borders>
        <cellStyleXfs count="1"><xf numFmtId="0" fontId="0" fillId="0" borderId="0"/></cellStyleXfs>
        <cellXfs count="6">
        <xf numFmtId="49" fontId="0" fillId="0" borderId="0" xfId="0" applyNumberFormat="1"/>
        <xf numFmtId="0" fontId="0" fillId="0" borderId="0" xfId="0"/>
        <xf numFmtId="4" fontId="0" fillId="0" borderId="0" xfId="0" applyNumberFormat="1"/>
        <xf numFmtId="164" fontId="0" fillId="0" borderId="0" xfId="0" applyNumberFormat="1"/>
        <xf numFmtId="49" fontId="1" fillId="0" borderId="0" xfId="0" applyNumberFormat="1" applyFont="1"/>
        <xf numFmtId="49" fontId="2" fillId="0" borderId="0" xfId="0" applyNumberFormat="1" applyFont="1"/>
        </cellXfs>
        </styleSheet>
        """;

    public static byte[] Write(params IReadOnlyList<OutputSheet> sheets)
    {
        using var content = new MemoryStream();
        using (var zip = new ZipArchive(content, ZipArchiveMode.Create))
        {
            AddPart(zip, "[Content_Types].xml", xml => WriteContentTypes(xml, sheets.Count));
            AddPart(zip, "_rels/.rels", xml => WriteLinks(xml, [("officeDocument", "xl/workbook.xml")]));
            AddPart(zip, "xl/workbook.xml", xml => WriteBook(xml, sheets));
            AddPart(zip, "xl/_rels/workbook.xml.rels", xml => WriteLinks(xml,
                [.. sheets.Select((_, index) => ("worksheet", $"worksheets/sheet{index + 1}.xml")), ("styles", "styles.xml")]));
            AddPart(zip, "xl/styles.xml", xml => xml.WriteRaw(Styles));
            for (var i = 0; i < sheets.Count; i++)
            {
                var sheet = sheets[i];
                AddPart(zip, $"xl/worksheets/sheet{i + 1}.xml", xml => WriteSheet(xml, sheet));
            }
        }

        return content.ToArray();
    }

    private static void AddPart(ZipArchive zip, string path, Action<XmlWriter> write)
    {
        using var part = zip.CreateEntry(path).Open();
        using var xml = XmlWriter.Create(part);
        xml.WriteStartDocument(standalone: true);
        write(xml);
    }

    private static void WriteContentTypes(XmlWriter xml, int sheetCount)
    {
        xml.WriteStartElement("Types", "http://schemas.openxmlformats.org/package/2006/content-types");
        WriteEmpty(xml, "Default", ("Extension", "rels"), ("ContentType", "application/vnd.openxmlformats-package.relationships+xml"));
        WriteEmpty(xml, "Default", ("Extension", "xml"), ("ContentType", "application/xml"));
        WriteEmpty(xml, "Override", ("PartName", "/xl/workbook.xml"), ("ContentType", SheetType + "sheet.main+xml"));
        WriteEmpty(xml, "Override", ("PartName", "/xl/styles.xml"), ("ContentType", SheetType + "styles+xml"));
        for (var i = 1; i <= sheetCount; i++)
        {
            WriteEmpty(xml, "Override", ("PartName", $"/xl/worksheets/sheet{i}.xml"), ("ContentType", SheetType + "worksheet+xml"));
        }

        xml.WriteEndElement();
    }

    private static void WriteLinks(XmlWriter xml, IReadOnlyList<(string Type, string Target)> links)
    {
        xml.WriteStartElement("Relationships", PackageLinks);
        for (var i = 0; i < links.Count; i++)
        {
            WriteEmpty(xml, "Relationship", ("Id", $"rId{i + 1}"), ("Type", $"{Links}/{links[i].Type}"), ("Target", links[i].Target));
        }

        xml.WriteEndElement();
    }

    private static void WriteBook(XmlWriter xml, IReadOnlyList<OutputSheet> sheets)
    {
        xml.WriteStartElement("workbook", Main);
        xml.WriteStartElement("sheets");
        for (var i = 0; i < sheets.Count; i++)
        {
            xml.WriteStartElement("sheet");
            xml.WriteAttributeString("name", sheets[i].Name);
            xml.WriteAttributeString("sheetId", Text(i + 1));
            xml.WriteAttributeString("r", "id", Links, $"rId{i + 1}");
            xml.WriteEndElement();
        }

        xml.WriteEndElement();
        xml.WriteEndElement();
    }

    /// <summary>Bölümlerin sırası biçimin kuralıdır: görünüm, sütunlar, satırlar, birleşik hücreler.</summary>
    private static void WriteSheet(XmlWriter xml, OutputSheet sheet)
    {
        xml.WriteStartElement("worksheet", Main);
        WriteView(xml, sheet.FrozenRows);
        WriteColumns(xml, sheet.ColumnWidths);
        xml.WriteStartElement("sheetData");
        for (var row = 0; row < sheet.Rows.Count; row++)
        {
            xml.WriteStartElement("row");
            xml.WriteAttributeString("r", Text(row + 1));
            for (var column = 0; column < sheet.Rows[row].Count; column++)
            {
                WriteCell(xml, Address(row, column), sheet.Rows[row][column]);
            }

            xml.WriteEndElement();
        }

        xml.WriteEndElement();
        WriteMerged(xml, sheet.Merged);
        xml.WriteEndElement();
    }

    private static void WriteView(XmlWriter xml, int frozenRows)
    {
        if (frozenRows == 0)
        {
            return;
        }

        xml.WriteStartElement("sheetViews");
        xml.WriteStartElement("sheetView");
        xml.WriteAttributeString("workbookViewId", "0");
        WriteEmpty(xml, "pane",
            ("ySplit", Text(frozenRows)), ("topLeftCell", Address(frozenRows, 0)), ("activePane", "bottomLeft"), ("state", "frozen"));
        xml.WriteEndElement();
        xml.WriteEndElement();
    }

    private static void WriteColumns(XmlWriter xml, IReadOnlyList<int> widths)
    {
        if (widths.Count == 0)
        {
            return;
        }

        xml.WriteStartElement("cols");
        for (var i = 0; i < widths.Count; i++)
        {
            WriteEmpty(xml, "col", ("min", Text(i + 1)), ("max", Text(i + 1)), ("width", Text(widths[i])), ("customWidth", "1"));
        }

        xml.WriteEndElement();
    }

    /// <remarks>Formül (<c>f</c>) hiç yazılmaz; metnin türü metindir, içinde ne yazarsa yazsın.</remarks>
    private static void WriteCell(XmlWriter xml, string address, OutputCell cell)
    {
        xml.WriteStartElement("c");
        xml.WriteAttributeString("r", address);
        xml.WriteAttributeString("s", Text((int)cell.Look));
        if (cell.Text is { } text)
        {
            xml.WriteAttributeString("t", "inlineStr");
            xml.WriteStartElement("is");
            xml.WriteStartElement("t");
            xml.WriteAttributeString("xml", "space", null, "preserve");
            xml.WriteString(text);
            xml.WriteEndElement();
            xml.WriteEndElement();
        }
        else if (cell.Number is { } number)
        {
            xml.WriteElementString("v", number.ToString("R", CultureInfo.InvariantCulture));
        }

        xml.WriteEndElement();
    }

    private static void WriteMerged(XmlWriter xml, IReadOnlyList<MergedCells> merged)
    {
        if (merged.Count == 0)
        {
            return;
        }

        xml.WriteStartElement("mergeCells");
        foreach (var (row, first, last) in merged)
        {
            WriteEmpty(xml, "mergeCell", ("ref", $"{Address(row, first)}:{Address(row, last)}"));
        }

        xml.WriteEndElement();
    }

    private static void WriteEmpty(XmlWriter xml, string name, params (string Name, string Value)[] attributes)
    {
        xml.WriteStartElement(name);
        foreach (var (attribute, value) in attributes)
        {
            xml.WriteAttributeString(attribute, value);
        }

        xml.WriteEndElement();
    }

    /// <summary>"A1" yazımı; sütun 26'dan sonra "AA" diye sürer.</summary>
    private static string Address(int row, int column)
    {
        var letters = string.Empty;
        for (var rest = column + 1; rest > 0; rest = (rest - 1) / 26)
        {
            letters = (char)('A' + ((rest - 1) % 26)) + letters;
        }

        return letters + Text(row + 1);
    }

    private static string Text(int number) => number.ToString(CultureInfo.InvariantCulture);
}
