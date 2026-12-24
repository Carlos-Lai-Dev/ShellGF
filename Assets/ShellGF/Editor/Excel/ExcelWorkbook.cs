using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace ShellGF.Editor.Excel
{
    /// <summary>本地化和数值配置共用的 xlsx 读取，不依赖 Office。</summary>
    internal static class ExcelWorkbook
    {
        internal static readonly XNamespace Main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";

        internal static IEnumerable<string> SheetNames(ZipArchive zip) => ReadXml(zip, "xl/workbook.xml").Descendants(Main + "sheet")
            .Select(sheet => (string)sheet.Attribute("name"));

        internal static XDocument ReadWorksheet(ZipArchive zip, string name, out string path)
        {
            var sheet = ReadXml(zip, "xl/workbook.xml").Descendants(Main + "sheet").SingleOrDefault(item => (string)item.Attribute("name") == name);
            if (sheet == null) throw new FormatException("Excel 缺少 " + name + " 工作表。");
            XNamespace relationships = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
            var relation = ReadXml(zip, "xl/_rels/workbook.xml.rels").Root.Elements()
                .Single(item => (string)item.Attribute("Id") == (string)sheet.Attribute(relationships + "id"));
            path = Uri.UnescapeDataString(new Uri(new Uri("https://xlsx.local/xl/"), (string)relation.Attribute("Target")).AbsolutePath).TrimStart('/');
            return ReadXml(zip, path);
        }

        internal static string[] ReadSharedStrings(ZipArchive zip) => zip.GetEntry("xl/sharedStrings.xml") == null ? Array.Empty<string>() :
            ReadXml(zip, "xl/sharedStrings.xml").Root.Elements(Main + "si").Select(ReadText).ToArray();

        internal static string GetColumnName(XElement cell)
        {
            string address = (string)cell.Attribute("r");
            if (string.IsNullOrEmpty(address)) throw new FormatException("Excel 单元格缺少坐标属性 r。");
            string column = new string(address.TakeWhile(char.IsLetter).ToArray());
            if (string.IsNullOrEmpty(column)) throw new FormatException("Excel 单元格坐标无效：" + address);
            return column;
        }

        internal static Dictionary<string, string> ReadCells(XElement row, string[] shared)
        {
            var result = new Dictionary<string, string>();
            foreach (var cell in row.Elements(Main + "c"))
            {
                string column = GetColumnName(cell);
                string address = (string)cell.Attribute("r");
                if (cell.Element(Main + "f") != null) throw new FormatException(address + " 使用了公式，请粘贴为数值后导入。");
                if ((string)cell.Attribute("t") == "e") throw new FormatException(address + " 包含 Excel 错误值。");
                string value = (string)cell.Element(Main + "v") ?? string.Empty;
                string type = (string)cell.Attribute("t");
                string text;
                if (type == "s")
                {
                    if (string.IsNullOrEmpty(value)) text = string.Empty;
                    else if (!int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int index) || index < 0 || index >= shared.Length)
                        throw new FormatException(address + " 的共享字符串索引无效：" + value);
                    else text = shared[index];
                }
                else text = type == "inlineStr" ? ReadText(cell) : value;
                result.Add(column, text);
            }
            return result;
        }

        private static string ReadText(XElement element)
        {
            string value = string.Concat(element.Descendants(Main + "t").Where(text => !text.Ancestors(Main + "rPh").Any()).Select(text => text.Value));
            return Regex.Replace(value, @"_x([0-9A-Fa-f]{4})_", match => ((char)Convert.ToInt32(match.Groups[1].Value, 16)).ToString());
        }

        internal static XDocument ReadXml(ZipArchive zip, string path)
        {
            var entry = zip.GetEntry(path) ?? throw new InvalidDataException("Excel 缺少 " + path);
            using var stream = entry.Open();
            return XDocument.Load(stream);
        }
    }
}
