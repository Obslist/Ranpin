using System.Globalization;
using System.IO.Compression;
using System.Text;

namespace Ranpin.Core;

public static class RosterExcel
{
    private const string XmlHead = "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>";

    public static void Export(Stream output, ClassGroup group, WeightMode weightMode)
    {
        using var zip = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true);
        Add(zip, "[Content_Types].xml", ContentTypes);
        Add(zip, "_rels/.rels", RootRelationships);
        Add(zip, "xl/workbook.xml", Workbook);
        Add(zip, "xl/_rels/workbook.xml.rels", WorkbookRelationships);
        Add(zip, "xl/styles.xml", Styles);
        Add(zip, "xl/worksheets/sheet1.xml", BuildSheet(group, weightMode));
    }

    private static string BuildSheet(ClassGroup group, WeightMode weightMode)
    {
        var sb = new StringBuilder();
        sb.Append(XmlHead);
        sb.Append("<worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\">");
        sb.Append("<cols>");
        sb.Append("<col min=\"1\" max=\"1\" width=\"24\" customWidth=\"1\"/>");
        sb.Append("<col min=\"2\" max=\"2\" width=\"14\" customWidth=\"1\"/>");
        sb.Append("<col min=\"3\" max=\"3\" width=\"14\" customWidth=\"1\"/>");
        sb.Append("</cols><sheetData>");

        sb.Append("<row r=\"1\">");
        AppendInline(sb, "A1", "姓名", header: true);
        AppendInline(sb, "B1", "抽取次数", header: true);
        AppendInline(sb, "C1", "权重", header: true);
        sb.Append("</row>");

        var row = 2;
        foreach (var student in group.Students)
        {
            var weight = WeightCalculator.GetWeight(student, weightMode);
            sb.Append("<row r=\"").Append(row).Append("\">");
            AppendInline(sb, "A" + row, student.Name, header: false);
            sb.Append("<c r=\"B").Append(row).Append("\"><v>")
                .Append(student.Count.ToString(CultureInfo.InvariantCulture))
                .Append("</v></c>");
            sb.Append("<c r=\"C").Append(row).Append("\" s=\"2\"><v>")
                .Append(weight.ToString("0.00", CultureInfo.InvariantCulture))
                .Append("</v></c>");
            sb.Append("</row>");
            row++;
        }

        var lastRow = row - 1;
        sb.Append("</sheetData>");
        // 表头三列都带 Excel 自动筛选下拉。
        sb.Append("<autoFilter ref=\"A1:C").Append(lastRow).Append("\"/>");
        sb.Append("</worksheet>");
        return sb.ToString();
    }

    private static void AppendInline(StringBuilder sb, string reference, string value, bool header)
    {
        sb.Append("<c r=\"").Append(reference).Append('"');
        if (header)
        {
            sb.Append(" s=\"1\"");
        }

        sb.Append(" t=\"inlineStr\"><is><t xml:space=\"preserve\">")
            .Append(Escape(value))
            .Append("</t></is></c>");
    }

    private static string Escape(string value) =>
        value.Replace("&", "&amp;", StringComparison.Ordinal)
            .Replace("<", "&lt;", StringComparison.Ordinal)
            .Replace(">", "&gt;", StringComparison.Ordinal)
            .Replace("\"", "&quot;", StringComparison.Ordinal)
            .Replace("'", "&apos;", StringComparison.Ordinal);

    private static void Add(ZipArchive zip, string path, string content)
    {
        var entry = zip.CreateEntry(path, CompressionLevel.Optimal);
        using var stream = entry.Open();
        using var writer = new StreamWriter(stream, new UTF8Encoding(false));
        writer.Write(content);
    }

    private const string ContentTypes = XmlHead + """
<Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">
  <Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/>
  <Default Extension="xml" ContentType="application/xml"/>
  <Override PartName="/xl/workbook.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml"/>
  <Override PartName="/xl/worksheets/sheet1.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml"/>
  <Override PartName="/xl/styles.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml"/>
</Types>
""";

    private const string RootRelationships = XmlHead + """
<Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
  <Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="xl/workbook.xml"/>
</Relationships>
""";

    private const string Workbook = XmlHead + """
<workbook xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main" xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships">
  <sheets><sheet name="名单" sheetId="1" r:id="rId1"/></sheets>
</workbook>
""";

    private const string WorkbookRelationships = XmlHead + """
<Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
  <Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet" Target="worksheets/sheet1.xml"/>
  <Relationship Id="rId2" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles" Target="styles.xml"/>
</Relationships>
""";

    private const string Styles = XmlHead + """
<styleSheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main">
  <numFmts count="1"><numFmt numFmtId="164" formatCode="0.00"/></numFmts>
  <fonts count="2">
    <font><sz val="11"/><name val="等线"/></font>
    <font><b/><sz val="11"/><name val="等线"/></font>
  </fonts>
  <fills count="2">
    <fill><patternFill patternType="none"/></fill>
    <fill><patternFill patternType="gray125"/></fill>
  </fills>
  <borders count="1"><border/></borders>
  <cellStyleXfs count="1"><xf numFmtId="0" fontId="0" fillId="0" borderId="0"/></cellStyleXfs>
  <cellXfs count="3">
    <xf numFmtId="0" fontId="0" fillId="0" borderId="0" xfId="0"/>
    <xf numFmtId="0" fontId="1" fillId="0" borderId="0" xfId="0" applyFont="1"/>
    <xf numFmtId="164" fontId="0" fillId="0" borderId="0" xfId="0" applyNumberFormat="1"/>
  </cellXfs>
  <cellStyles count="1"><cellStyle name="Normal" xfId="0" builtinId="0"/></cellStyles>
</styleSheet>
""";
}
