using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using ShellGF.Editor.Catalogs;
using ShellGF.Editor.Excel;
using ShellGF.Runtime.Localization;
using ShellGF.Runtime.Settings;
using UnityEditor;

namespace ShellGF.Editor.Localization
{
    /// <summary>把同一个 Key 一次添加到或删除出所有已配置语言的源表，再统一导出 JSON。</summary>
    public static class LocalizationKeyEditor
    {
        private static readonly XNamespace Main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";

        public static string AddKey(
            LocalizationCatalog catalog,
            string key,
            string context,
            IReadOnlyDictionary<Language, string> translations,
            string excelFolder = LocalizationExcelImporter.DefaultExcelFolder,
            string jsonFolder = LocalizationExcelImporter.DefaultJsonFolder)
        {
            CheckKey(key);
            if (!translations.TryGetValue(Language.Chinese, out string chinese) || string.IsNullOrWhiteSpace(chinese))
                throw new ArgumentException("请填写基础中文文本。");
            var expected = LocalizationExcelImporter.ReadPlaceholders(chinese, "新增", "Chinese");
            var edits = new List<LocalizationWorkbookEdit>();
            var languages = new HashSet<Language>();
            foreach (var entry in catalog.Languages)
            {
                if (!languages.Add(entry.Language)) throw new ArgumentException("同一种语言不能重复配置。");
                string path = LocalizationExcelImporter.GetSourcePath(entry.Language, excelFolder);
                if (LocalizationExcelImporter.ReadRows(path).Any(row => row.Key == key))
                    throw new ArgumentException($"{entry.DisplayName} 的 Excel 已存在 Key：{key}，未覆盖原译文。");
                string text = translations.TryGetValue(entry.Language, out var value) && !string.IsNullOrWhiteSpace(value) ? value : string.Empty;
                if (text.Length > 0 && !expected.SetEquals(LocalizationExcelImporter.ReadPlaceholders(text, "新增", entry.Language.ToString())))
                    throw new FormatException(entry.DisplayName + " 的格式参数与中文不同，请保留 {0} 等参数。");
                byte[] before = File.ReadAllBytes(path);
                edits.Add(new LocalizationWorkbookEdit { Path = path, Before = before, After = EditWorkbook(before, key, context ?? string.Empty, text, false) });
            }
            if (!languages.Contains(Language.Chinese)) throw new InvalidOperationException("必须配置基础中文 Excel。");
            return $"已向 {edits.Count} 份 Excel 添加 {key}。" + Commit(catalog, edits, excelFolder, jsonFolder);
        }

        public static string RemoveKey(
            LocalizationCatalog catalog,
            string key,
            string excelFolder = LocalizationExcelImporter.DefaultExcelFolder,
            string jsonFolder = LocalizationExcelImporter.DefaultJsonFolder)
        {
            CheckKey(key);
            var chinese = catalog.GetEntry(Language.Chinese) ?? throw new InvalidOperationException("请先配置基础中文 Excel。");
            if (!LocalizationExcelImporter.ReadRows(LocalizationExcelImporter.GetSourcePath(chinese.Language, excelFolder)).Any(row => row.Key == key))
                throw new ArgumentException("中文 Excel 中不存在 Key：" + key);
            var edits = new List<LocalizationWorkbookEdit>();
            var languages = new HashSet<Language>();
            foreach (var entry in catalog.Languages)
            {
                if (!languages.Add(entry.Language)) throw new ArgumentException("同一种语言不能重复配置。");
                string path = LocalizationExcelImporter.GetSourcePath(entry.Language, excelFolder);
                if (!LocalizationExcelImporter.ReadRows(path).Any(row => row.Key == key)) continue;
                byte[] before = File.ReadAllBytes(path);
                edits.Add(new LocalizationWorkbookEdit { Path = path, Before = before, After = EditWorkbook(before, key, null, null, true) });
            }
            return $"已从 {edits.Count} 份 Excel 删除 {key}。" + Commit(catalog, edits, excelFolder, jsonFolder);
        }

        private static void CheckKey(string key)
        {
            if (string.IsNullOrWhiteSpace(key) || key != key.Trim()) throw new ArgumentException("Key 不能为空，也不能包含首尾空白。");
        }

        private static string Commit(LocalizationCatalog catalog, List<LocalizationWorkbookEdit> edits, string excelFolder, string jsonFolder)
        {
            var written = new List<LocalizationWorkbookEdit>();
            try
            {
                foreach (var edit in edits)
                {
                    CatalogAssetFiles.WriteAtomic(edit.Path, edit.After);
                    written.Add(edit);
                }
                return LocalizationExcelImporter.Import(catalog, excelFolder, jsonFolder);
            }
            catch
            {
                foreach (var edit in written.AsEnumerable().Reverse()) CatalogAssetFiles.WriteAtomic(edit.Path, edit.Before);
                throw;
            }
            finally
            {
                foreach (var edit in written)
                {
                    string assetPath = FileUtil.GetProjectRelativePath(edit.Path.Replace('\\', '/'));
                    if (assetPath?.StartsWith("Assets/", StringComparison.Ordinal) == true) AssetDatabase.ImportAsset(assetPath);
                }
            }
        }

        private static byte[] EditWorkbook(byte[] source, string key, string context, string text, bool remove)
        {
            using var memory = new MemoryStream();
            memory.Write(source, 0, source.Length);
            memory.Position = 0;
            using (var zip = new ZipArchive(memory, ZipArchiveMode.Update, true))
            {
                var sheet = LocalizationExcelImporter.ReadWorksheet(zip, out string sheetPath);
                var data = sheet.Root.Element(Main + "sheetData");
                var rows = data.Elements(Main + "row").OrderBy(RowNumber).ToArray();
                var shared = LocalizationExcelImporter.ReadSharedStrings(zip);
                var header = LocalizationExcelImporter.ReadCells(rows[0], shared);
                var columns = new[] { "Key", "Context", "Text" }.ToDictionary(name => name, name => header.Single(pair => pair.Value == name).Key);
                if (remove)
                {
                    var target = rows.Skip(1).Single(row => LocalizationExcelImporter.ReadCells(row, shared).TryGetValue(columns["Key"], out var value) && value == key);
                    // 清空内容并保留预铺边框，其他数据行的位置不变。
                    foreach (var cell in target.Elements(Main + "c")) SetText(cell, string.Empty);
                }
                else
                {
                    var lastData = rows.Skip(1).LastOrDefault(row => LocalizationExcelImporter.ReadCells(row, shared).Values.Any(value => !string.IsNullOrWhiteSpace(value))) ?? rows[0];
                    int number = RowNumber(lastData) + 1;
                    if (number > 1048576) throw new InvalidOperationException("Excel 已达到最大行数，无法追加 Key。");
                    var blank = rows.FirstOrDefault(row => RowNumber(row) == number);
                    var previous = blank ?? lastData;
                    var textStyleRow = rows.Skip(1).FirstOrDefault(row => LocalizationExcelImporter.ReadCells(row, shared).Values.Any(value => !string.IsNullOrWhiteSpace(value))) ?? previous;
                    var added = blank != null ? new XElement(blank) : new XElement(Main + "row", previous.Attributes());
                    added.SetAttributeValue("r", number);
                    var values = new Dictionary<string, string> { ["Key"] = key, ["Context"] = context, ["Text"] = text };
                    int maxLines = 1;
                    foreach (var column in columns.OrderBy(pair => pair.Value.Length).ThenBy(pair => pair.Value, StringComparer.Ordinal))
                    {
                        // 沿用已有正文的字体和换行，预铺空白格只提供边框。
                        var style = textStyleRow.Elements(Main + "c").FirstOrDefault(cell => Column(cell) == column.Value)?.Attribute("s");
                        var cell = added.Elements(Main + "c").FirstOrDefault(item => Column(item) == column.Value);
                        if (cell == null)
                        {
                            cell = new XElement(Main + "c", new XAttribute("r", column.Value + number));
                            added.Add(cell);
                        }
                        if (style != null && previous != rows[0]) cell.SetAttributeValue("s", style.Value);
                        SetText(cell, values[column.Key]);
                        int index = column.Value.Aggregate(0, (value, letter) => value * 26 + letter - 'A' + 1);
                        var width = sheet.Root.Element(Main + "cols")?.Elements(Main + "col").FirstOrDefault(col =>
                            (int)col.Attribute("min") <= index && (int)col.Attribute("max") >= index);
                        double characters = (double?)width?.Attribute("width") ?? 12;
                        int lines = values[column.Key].Replace("\r\n", "\n").Split('\n').Sum(line =>
                            Math.Max(1, (int)Math.Ceiling(line.Sum(character => character > 255 ? 2d : 1d) / Math.Max(1, characters - 2))));
                        maxLines = Math.Max(maxLines, lines);
                    }
                    added.SetAttributeValue("ht", Math.Min(409.5, Math.Max(18, maxLines * 15 + 3)));
                    added.SetAttributeValue("customHeight", 1);
                    if (blank != null) blank.ReplaceWith(added);
                    else data.Add(added);
                }
                int last = data.Elements(Main + "row").Max(RowNumber);
                var dimension = sheet.Root.Element(Main + "dimension");
                if (dimension != null) dimension.SetAttributeValue("ref", ResizeRange((string)dimension.Attribute("ref"), last));
                var filter = sheet.Root.Element(Main + "autoFilter");
                if (filter != null) filter.SetAttributeValue("ref", ResizeRange((string)filter.Attribute("ref"), last));
                UpdateTables(zip, sheet, sheetPath, last);
                SaveXml(zip, sheetPath, sheet);
            }
            return memory.ToArray();
        }

        private static int RowNumber(XElement row) => (int)row.Attribute("r");
        private static string Column(XElement cell) => ExcelWorkbook.GetColumnName(cell);
        private static void SetText(XElement cell, string text)
        {
            cell.RemoveNodes();
            cell.SetAttributeValue("t", "inlineStr");
            text = Regex.Replace(text, @"_x[0-9A-Fa-f]{4}_", match => "_x005F_" + match.Value.Substring(1));
            cell.Add(new XElement(Main + "is", new XElement(Main + "t", new XAttribute(XNamespace.Xml + "space", "preserve"), text)));
        }

        private static string ResizeRange(string reference, int lastRow)
        {
            string[] ends = reference.Split(':');
            return ends[0] + ":" + Regex.Replace(ends.Last(), @"\d+$", lastRow.ToString(CultureInfo.InvariantCulture));
        }

        private static void UpdateTables(ZipArchive zip, XDocument sheet, string sheetPath, int last)
        {
            var parts = sheet.Root.Element(Main + "tableParts");
            if (parts == null) return;
            string folder = sheetPath.Substring(0, sheetPath.LastIndexOf('/') + 1);
            var relationships = LocalizationExcelImporter.ReadXml(zip, folder + "_rels/" + Path.GetFileName(sheetPath) + ".rels");
            XNamespace relation = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
            foreach (var part in parts.Elements())
            {
                string id = (string)part.Attribute(relation + "id");
                string target = (string)relationships.Root.Elements().Single(item => (string)item.Attribute("Id") == id).Attribute("Target");
                string path = new Uri(new Uri("https://xlsx.local/" + sheetPath), target).AbsolutePath.TrimStart('/');
                var table = LocalizationExcelImporter.ReadXml(zip, path);
                table.Root.SetAttributeValue("ref", ResizeRange((string)table.Root.Attribute("ref"), last));
                var filter = table.Root.Element(Main + "autoFilter");
                if (filter != null) filter.SetAttributeValue("ref", ResizeRange((string)filter.Attribute("ref"), last));
                SaveXml(zip, path, table);
            }
        }

        private static void SaveXml(ZipArchive zip, string path, XDocument document)
        {
            zip.GetEntry(path).Delete();
            using var stream = zip.CreateEntry(path).Open();
            document.Save(stream);
        }

        private sealed class LocalizationWorkbookEdit
        {
            public string Path;
            public byte[] Before;
            public byte[] After;
        }
    }
}
