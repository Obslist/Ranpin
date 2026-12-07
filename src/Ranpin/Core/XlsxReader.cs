using System.IO.Compression;
using System.Text;
using System.Xml.Linq;

namespace Ranpin.Core;

public static class XlsxReader
{
    private static readonly XNamespace MainNs = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private static readonly XNamespace RelNs = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private static readonly XNamespace PackageRelNs = "http://schemas.openxmlformats.org/package/2006/relationships";

    private static readonly HashSet<string> NameHeaders = new(StringComparer.OrdinalIgnoreCase)
    {
        "姓名", "名字", "学生姓名", "学生", "学生名单", "学员姓名", "名称", "name", "student", "studentname"
    };

    public static IReadOnlyList<string> ReadNames(string path)
    {
        if (!path.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException("只支持 .xlsx 格式的 Excel 文件。");
        }

        using var zip = ZipFile.OpenRead(path);
        var shared = ReadSharedStrings(zip);
        var sheetPath = FindFirstSheet(zip);
        var entry = zip.GetEntry(sheetPath) ?? throw new InvalidDataException("Excel 中找不到工作表。");

        XDocument doc;
        using (var stream = entry.Open())
        {
            doc = XDocument.Load(stream);
        }

        var rows = new List<Dictionary<int, string>>();
        foreach (var row in doc.Descendants(MainNs + "row"))
        {
            rows.Add(ReadRow(row, shared));
        }

        var nameColumn = 0;
        var dataStart = 0;
        var headerFound = false;

        // 在前 20 行里寻找“姓名”表头，这样即使 A 列是学号/序号也能正确取到姓名。
        for (var r = 0; r < Math.Min(20, rows.Count); r++)
        {
            foreach (var (column, text) in rows[r])
            {
                if (NameHeaders.Contains(text.Trim()))
                {
                    nameColumn = column;
                    dataStart = r + 1;
                    headerFound = true;
                    break;
                }
            }

            if (headerFound)
            {
                break;
            }
        }

        var result = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        for (var r = dataStart; r < rows.Count; r++)
        {
            if (!rows[r].TryGetValue(nameColumn, out var value))
            {
                continue;
            }

            var name = Normalize(value);
            if (name.Length is > 0 and <= 60 && seen.Add(name))
            {
                result.Add(name);
            }
        }

        if (result.Count == 0)
        {
            throw new InvalidDataException(headerFound
                ? "找到“姓名”表头，但姓名列为空。"
                : "第一个工作表中没有找到姓名。请把姓名放在一列，或将表头命名为“姓名”。");
        }

        return result;
    }

    private static Dictionary<int, string> ReadRow(XElement row, List<string> shared)
    {
        var values = new Dictionary<int, string>();
        var sequential = 0;

        foreach (var cell in row.Elements(MainNs + "c"))
        {
            var reference = (string?)cell.Attribute("r");
            var column = reference == null ? sequential : ColumnIndex(reference);
            sequential++;

            var text = ReadCellText(cell, shared);
            if (!string.IsNullOrWhiteSpace(text))
            {
                values[column] = text;
            }
        }

        return values;
    }

    private static int ColumnIndex(string reference)
    {
        var index = 0;
        var found = false;
        foreach (var ch in reference)
        {
            if (!char.IsLetter(ch))
            {
                break;
            }

            found = true;
            index = index * 26 + (char.ToUpperInvariant(ch) - 'A' + 1);
        }

        return found ? index - 1 : 0;
    }

    private static string Normalize(string value)
    {
        var builder = new StringBuilder(value.Length);
        var space = false;
        foreach (var ch in value.Replace('\u00A0', ' ').Trim())
        {
            if (char.IsWhiteSpace(ch))
            {
                if (!space)
                {
                    builder.Append(' ');
                    space = true;
                }
            }
            else
            {
                builder.Append(ch);
                space = false;
            }
        }

        return builder.ToString();
    }

    private static string ReadCellText(XElement cell, List<string> shared)
    {
        var type = (string?)cell.Attribute("t");

        if (type == "s")
        {
            var indexText = (string?)cell.Element(MainNs + "v");
            if (int.TryParse(indexText, out var index) && index >= 0 && index < shared.Count)
            {
                return shared[index];
            }

            return "";
        }

        if (type == "inlineStr")
        {
            var inline = cell.Element(MainNs + "is");
            return inline == null ? "" : string.Concat(inline.Descendants(MainNs + "t").Select(t => t.Value));
        }

        var value = (string?)cell.Element(MainNs + "v");
        if (value != null)
        {
            return value;
        }

        var isElement = cell.Element(MainNs + "is");
        return isElement == null ? "" : string.Concat(isElement.Descendants(MainNs + "t").Select(t => t.Value));
    }

    private static List<string> ReadSharedStrings(ZipArchive zip)
    {
        var result = new List<string>();
        var entry = zip.GetEntry("xl/sharedStrings.xml");
        if (entry == null)
        {
            return result;
        }

        using var stream = entry.Open();
        var doc = XDocument.Load(stream);
        foreach (var item in doc.Descendants(MainNs + "si"))
        {
            result.Add(string.Concat(item.Descendants(MainNs + "t").Select(t => t.Value)));
        }

        return result;
    }

    private static string FindFirstSheet(ZipArchive zip)
    {
        var workbookEntry = zip.GetEntry("xl/workbook.xml");
        if (workbookEntry != null)
        {
            using var stream = workbookEntry.Open();
            var doc = XDocument.Load(stream);
            var sheet = doc.Descendants(MainNs + "sheet").FirstOrDefault();
            var relationshipId = (string?)sheet?.Attribute(RelNs + "id");

            if (!string.IsNullOrEmpty(relationshipId))
            {
                var relsEntry = zip.GetEntry("xl/_rels/workbook.xml.rels");
                if (relsEntry != null)
                {
                    using var relsStream = relsEntry.Open();
                    var rels = XDocument.Load(relsStream);
                    var relationship = rels.Descendants(PackageRelNs + "Relationship")
                        .FirstOrDefault(r => (string?)r.Attribute("Id") == relationshipId);
                    var target = (string?)relationship?.Attribute("Target");
                    if (!string.IsNullOrWhiteSpace(target))
                    {
                        var normalized = NormalizeSheetPath(target);
                        if (zip.GetEntry(normalized) != null)
                        {
                            return normalized;
                        }
                    }
                }
            }
        }

        if (zip.GetEntry("xl/worksheets/sheet1.xml") != null)
        {
            return "xl/worksheets/sheet1.xml";
        }

        var firstSheet = zip.Entries
            .Select(e => e.FullName)
            .FirstOrDefault(n => n.StartsWith("xl/worksheets/", StringComparison.OrdinalIgnoreCase)
                                 && n.EndsWith(".xml", StringComparison.OrdinalIgnoreCase));
        return firstSheet ?? throw new InvalidDataException("Excel 中找不到工作表。");
    }

    private static string NormalizeSheetPath(string target)
    {
        target = target.Replace('\\', '/').TrimStart('/');
        if (!target.StartsWith("xl/", StringComparison.OrdinalIgnoreCase))
        {
            target = "xl/" + target;
        }

        while (target.Contains("/../", StringComparison.Ordinal))
        {
            var index = target.IndexOf("/../", StringComparison.Ordinal);
            var before = target[..index];
            var slash = before.LastIndexOf('/');
            target = slash < 0 ? target[(index + 4)..] : before[..slash] + target[(index + 3)..];
        }

        return target;
    }
}
