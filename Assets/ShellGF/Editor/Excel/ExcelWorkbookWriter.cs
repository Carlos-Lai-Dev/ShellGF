using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Xml.Linq;

namespace ShellGF.Editor.Excel
{
    /// <summary>为新增参数表创建带表头和实线输入区的标准 xlsx，不依赖 Office。</summary>
    internal static class ExcelWorkbookWriter
    {
        internal static void Write(Stream output, string[] headers)
        {
            if (headers.Length > 16384) throw new ArgumentException("Excel 的列数不能超过 16384。");
            using var zip = new ZipArchive(output, ZipArchiveMode.Create, true);
            XNamespace main = ExcelWorkbook.Main;
            XNamespace relation = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
            XNamespace package = "http://schemas.openxmlformats.org/package/2006/relationships";
            XNamespace content = "http://schemas.openxmlformats.org/package/2006/content-types";
            Save(zip, "[Content_Types].xml", new XElement(content + "Types",
                new XElement(content + "Default", new XAttribute("Extension", "rels"), new XAttribute("ContentType", "application/vnd.openxmlformats-package.relationships+xml")),
                new XElement(content + "Default", new XAttribute("Extension", "xml"), new XAttribute("ContentType", "application/xml")),
                new XElement(content + "Override", new XAttribute("PartName", "/xl/workbook.xml"), new XAttribute("ContentType", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml")),
                new XElement(content + "Override", new XAttribute("PartName", "/xl/styles.xml"), new XAttribute("ContentType", "application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml")),
                new XElement(content + "Override", new XAttribute("PartName", "/xl/worksheets/sheet1.xml"), new XAttribute("ContentType", "application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml"))));
            Save(zip, "_rels/.rels", new XElement(package + "Relationships", new XElement(package + "Relationship", new XAttribute("Id", "rId1"),
                new XAttribute("Type", relation.NamespaceName + "/officeDocument"), new XAttribute("Target", "xl/workbook.xml"))));
            Save(zip, "xl/workbook.xml", new XElement(main + "workbook", new XElement(main + "sheets", new XElement(main + "sheet",
                new XAttribute("name", "Data"), new XAttribute("sheetId", 1), new XAttribute(relation + "id", "rId1")))));
            Save(zip, "xl/_rels/workbook.xml.rels", new XElement(package + "Relationships",
                new XElement(package + "Relationship", new XAttribute("Id", "rId1"), new XAttribute("Type", relation.NamespaceName + "/worksheet"), new XAttribute("Target", "worksheets/sheet1.xml")),
                new XElement(package + "Relationship", new XAttribute("Id", "rId2"), new XAttribute("Type", relation.NamespaceName + "/styles"), new XAttribute("Target", "styles.xml"))));
            Save(zip, "xl/styles.xml", new XElement(main + "styleSheet",
                new XElement(main + "fonts", new XAttribute("count", 2),
                    new XElement(main + "font", new XElement(main + "sz", new XAttribute("val", 11)), new XElement(main + "color", new XAttribute("rgb", "FF202020")), new XElement(main + "name", new XAttribute("val", "Microsoft YaHei")), new XElement(main + "family", new XAttribute("val", 2))),
                    new XElement(main + "font", new XElement(main + "b"), new XElement(main + "sz", new XAttribute("val", 11)), new XElement(main + "color", new XAttribute("rgb", "FF202020")), new XElement(main + "name", new XAttribute("val", "Microsoft YaHei")), new XElement(main + "family", new XAttribute("val", 2)))),
                new XElement(main + "fills", new XAttribute("count", 2),
                    new XElement(main + "fill", new XElement(main + "patternFill", new XAttribute("patternType", "none"))),
                    new XElement(main + "fill", new XElement(main + "patternFill", new XAttribute("patternType", "gray125")))),
                new XElement(main + "borders", new XAttribute("count", 2), new XElement(main + "border"),
                    new XElement(main + "border", new[] { "left", "right", "top", "bottom" }.Select(edge =>
                        new XElement(main + edge, new XAttribute("style", "thin"), new XElement(main + "color", new XAttribute("rgb", "FF000000")))))),
                new XElement(main + "cellStyleXfs", new XAttribute("count", 1), new XElement(main + "xf", new XAttribute("numFmtId", 0), new XAttribute("fontId", 0), new XAttribute("fillId", 0), new XAttribute("borderId", 1), new XAttribute("applyBorder", 1))),
                new XElement(main + "cellXfs", new XAttribute("count", 3),
                    new XElement(main + "xf", new XAttribute("numFmtId", 0), new XAttribute("fontId", 0), new XAttribute("fillId", 0), new XAttribute("borderId", 1), new XAttribute("xfId", 0), new XAttribute("applyBorder", 1)),
                    new XElement(main + "xf", new XAttribute("numFmtId", 0), new XAttribute("fontId", 1), new XAttribute("fillId", 0), new XAttribute("borderId", 1), new XAttribute("xfId", 0), new XAttribute("applyBorder", 1), new XAttribute("applyAlignment", 1), new XElement(main + "alignment", new XAttribute("horizontal", "center"), new XAttribute("vertical", "center"))),
                    new XElement(main + "xf", new XAttribute("numFmtId", 0), new XAttribute("fontId", 0), new XAttribute("fillId", 0), new XAttribute("borderId", 1), new XAttribute("xfId", 0), new XAttribute("applyBorder", 1))),
                new XElement(main + "cellStyles", new XAttribute("count", 1), new XElement(main + "cellStyle", new XAttribute("name", "Normal"), new XAttribute("xfId", 0), new XAttribute("builtinId", 0)))));
            var row = new XElement(main + "row", new XAttribute("r", 1), new XAttribute("ht", 28), new XAttribute("customHeight", 1));
            for (int i = 0; i < headers.Length; i++) row.Add(new XElement(main + "c", new XAttribute("r", Column(i) + "1"), new XAttribute("t", "inlineStr"), new XAttribute("s", 1), new XElement(main + "is", new XElement(main + "t", headers[i]))));
            int columnCount = Math.Max(52, headers.Length);
            for (int i = headers.Length; i < columnCount; i++) row.Add(new XElement(main + "c", new XAttribute("r", Column(i) + "1"), new XAttribute("s", 2)));
            var data = new XElement(main + "sheetData", row);
            for (int number = 2; number <= 1000; number++)
            {
                var emptyRow = new XElement(main + "row", new XAttribute("r", number));
                for (int i = 0; i < columnCount; i++) emptyRow.Add(new XElement(main + "c", new XAttribute("r", Column(i) + number), new XAttribute("s", 2)));
                data.Add(emptyRow);
            }
            Save(zip, "xl/worksheets/sheet1.xml", new XElement(main + "worksheet",
                new XElement(main + "dimension", new XAttribute("ref", "A1:" + Column(columnCount - 1) + "1000")),
                new XElement(main + "sheetViews", new XElement(main + "sheetView", new XAttribute("workbookViewId", 0), new XAttribute("showGridLines", 0), new XElement(main + "pane", new XAttribute("ySplit", 1), new XAttribute("topLeftCell", "A2"), new XAttribute("activePane", "bottomLeft"), new XAttribute("state", "frozen")))),
                new XElement(main + "sheetFormatPr", new XAttribute("defaultRowHeight", 24)),
                // 空白输入区预铺四边实线；新增属性列可直接填写表头。
                new XElement(main + "cols", headers.Select((header, i) => new XElement(main + "col", new XAttribute("min", i + 1), new XAttribute("max", i + 1), new XAttribute("width", i == 0 ? 24 : i == 1 ? 28 : Math.Max(16, header.Length + 2)), new XAttribute("customWidth", 1), new XAttribute("style", 0))),
                    headers.Length < columnCount ? new XElement(main + "col", new XAttribute("min", headers.Length + 1), new XAttribute("max", columnCount), new XAttribute("style", 2)) : null),
                data));
        }

        private static string Column(int index)
        {
            string name = string.Empty;
            for (index++; index > 0; index = (index - 1) / 26) name = (char)('A' + (index - 1) % 26) + name;
            return name;
        }

        private static void Save(ZipArchive zip, string path, XElement root)
        {
            using var stream = zip.CreateEntry(path).Open();
            new XDocument(root).Save(stream);
        }
    }
}
