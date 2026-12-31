using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Xml.Linq;
using ShellGF.Editor.Catalogs;
using ShellGF.Editor.Configuration;
using ShellGF.Editor.Excel;
using ShellGF.Runtime.Localization;
using ShellGF.Runtime.Settings;
using UnityEditor;
using UnityEngine;

namespace ShellGF.Editor.Localization
{
    /// <summary>每种语言独立 xlsx → JSON；中文维护文本 Key，所有源表检查通过后统一导出。</summary>
    public static class LocalizationExcelImporter
    {
        public const string DefaultExcelFolder = "Assets/ShellGF/Localization/Editor/Excel";
        public const string DefaultJsonFolder = "Assets/ShellGF/Localization/Json";
        private static readonly string[] Headers = { "Key", "Context", "Text" };
        private static readonly XNamespace Main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";

        public static string GetSourceAssetPath(Language language, string excelFolder = DefaultExcelFolder)
        {
            string folder = string.IsNullOrWhiteSpace(excelFolder) ? DefaultExcelFolder : excelFolder.TrimEnd('/');
            return folder + "/" + language + ".xlsx";
        }

        public static string GetSourcePath(Language language, string excelFolder = DefaultExcelFolder)
        {
            string assetPath = GetSourceAssetPath(language, excelFolder);
            string fullPath = Path.GetFullPath(Path.Combine(Directory.GetParent(Application.dataPath).FullName, assetPath));
            if (!File.Exists(fullPath))
                throw new FileNotFoundException($"未找到 {language} 的 Excel 源表：{assetPath}");
            return fullPath;
        }

        public static string Import(LocalizationCatalog catalog, string excelFolder = DefaultExcelFolder, string jsonFolder = DefaultJsonFolder)
        {
            string targetJsonFolder = string.IsNullOrWhiteSpace(jsonFolder) ? DefaultJsonFolder : jsonFolder.TrimEnd('/');
            var tables = new Dictionary<Language, List<LocalizationExcelRow>>();
            foreach (var entry in catalog.Languages)
            {
                if (tables.ContainsKey(entry.Language)) throw new ArgumentException($"重复配置了 {entry.Language}。");
                if (string.IsNullOrWhiteSpace(entry.DisplayName) || string.IsNullOrWhiteSpace(entry.CultureCode))
                    throw new ArgumentException($"{entry.Language} 的语言名称和地区代码不能为空。");
                CultureInfo.GetCultureInfo(entry.CultureCode);
                tables.Add(entry.Language, ReadRows(GetSourcePath(entry.Language, excelFolder)));
            }
            if (!tables.TryGetValue(Language.Chinese, out var chinese)) throw new ArgumentException("必须配置基础中文 Excel。");
            var basis = new Dictionary<string, HashSet<int>>(StringComparer.Ordinal);
            foreach (var row in chinese)
            {
                if (row.Text.Length == 0)
                    throw new FormatException($"中文第 {row.Number} 行 {row.Key} 缺少基础文本。");
                basis.Add(row.Key, ReadPlaceholders(row.Text, row.Number, "Chinese"));
            }
            foreach (var table in tables.Where(table => table.Key != Language.Chinese))
                foreach (var row in table.Value)
                {
                    if (!basis.TryGetValue(row.Key, out var expected))
                        throw new FormatException($"{table.Key} 第 {row.Number} 行 {row.Key} 的 Key 不在中文表中。");
                    if (row.Text.Length > 0 && !expected.SetEquals(ReadPlaceholders(row.Text, row.Number, table.Key.ToString())))
                        throw new FormatException($"{table.Key} 第 {row.Number} 行 {row.Key} 的占位符与中文不同，请保留 {{0}} 等参数。");
                }
            var outputs = tables.ToDictionary(table => JsonPath(table.Key, targetJsonFolder), table => JsonUtility.ToJson(
                new LocalizationTable(table.Value.Select(row => new LocalizationTextEntry(row.Key, row.Text)).ToArray()), true) + "\n");
            var before = outputs.Keys.ToDictionary(path => path, path => File.Exists(path) ? File.ReadAllBytes(path) : null);
            var serialized = new SerializedObject(catalog);
            var state = CatalogInspectorState.Capture(serialized);
            string originalCatalog = EditorJsonUtility.ToJson(catalog);
            ConfigExcelImporter.EnsureFolder(targetJsonFolder);
            try
            {
                foreach (var output in outputs) CatalogAssetFiles.WriteAtomic(output.Key, new UTF8Encoding(false).GetBytes(output.Value));
                foreach (var language in tables.Keys) AssetDatabase.ImportAsset(JsonPath(language, targetJsonFolder), ImportAssetOptions.ForceSynchronousImport);
                serialized.Update();
                var languages = serialized.FindProperty("languages");
                for (int i = 0; i < languages.arraySize; i++)
                {
                    var entry = languages.GetArrayElementAtIndex(i);
                    entry.FindPropertyRelative("json").objectReferenceValue = AssetDatabase.LoadAssetAtPath<TextAsset>(
                        JsonPath((Language)entry.FindPropertyRelative("language").intValue, targetJsonFolder));
                }
                serialized.ApplyModifiedPropertiesWithoutUndo();
                AssetDatabase.SaveAssetIfDirty(catalog);
            }
            catch
            {
                foreach (var file in before)
                {
                    if (file.Value != null) CatalogAssetFiles.WriteAtomic(file.Key, file.Value);
                    else if (File.Exists(file.Key)) AssetDatabase.DeleteAsset(file.Key);
                    if (file.Key.EndsWith(".json") && file.Value != null) AssetDatabase.ImportAsset(file.Key, ImportAssetOptions.ForceSynchronousImport);
                }
                EditorJsonUtility.FromJsonOverwrite(originalCatalog, catalog);
                EditorUtility.SetDirty(catalog);
                AssetDatabase.SaveAssetIfDirty(catalog);
                throw;
            }
            state.Refresh(null);
            int missing = tables.Where(table => table.Key != Language.Chinese)
                .Sum(table => chinese.Count - table.Value.Count(row => row.Text.Length > 0));
            return $"已导出 {tables.Count} 份独立 JSON，基础文本 {chinese.Count} 条；缺译 {missing} 处（显示中文）。";
        }

        private static string JsonPath(Language language, string jsonFolder) => jsonFolder + "/" + language + ".json";

        internal static List<LocalizationExcelRow> ReadRows(string path)
        {
            using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var zip = new ZipArchive(file, ZipArchiveMode.Read);
            var worksheet = ReadWorksheet(zip, out _);
            var shared = ReadSharedStrings(zip);
            var worksheetRows = worksheet.Descendants(Main + "sheetData").Elements(Main + "row").ToArray();
            if (worksheetRows.Length == 0) throw new FormatException("Texts 工作表为空。");
            var header = ReadCells(worksheetRows[0], shared);
            var columns = Headers.Select(name => header.SingleOrDefault(pair => pair.Value == name)).ToArray();
            if (columns.Any(pair => pair.Value == null)) throw new FormatException("表头必须包含 Key、Context、Text；允许调整列顺序。");
            var rows = new List<LocalizationExcelRow>();
            var keys = new HashSet<string>(StringComparer.Ordinal);
            foreach (var worksheetRow in worksheetRows.Skip(1))
            {
                var cells = ReadCells(worksheetRow, shared);
                string[] values = columns.Select(column => cells.TryGetValue(column.Key, out var value) ? value : string.Empty).ToArray();
                if (values.All(string.IsNullOrWhiteSpace)) continue;
                string number = (string)worksheetRow.Attribute("r");
                string key = values[0];
                if (string.IsNullOrWhiteSpace(key) || key != key.Trim())
                    throw new FormatException($"第 {number} 行 Key 不能为空，也不能包含首尾空白。");
                if (!keys.Add(key)) throw new FormatException($"第 {number} 行 Key 重复：{key}。");
                string text = string.IsNullOrWhiteSpace(values[2]) ? string.Empty : values[2];
                rows.Add(new LocalizationExcelRow { Key = key, Text = text, Number = number });
            }
            return rows;
        }

        /// <summary>复制中文表的 Key、说明和全部样式，只清空译文；不依赖 Office。</summary>
        internal static void CreateTemplate(string source, string destination)
        {
            File.Copy(source, destination);
            try
            {
                using var zip = ZipFile.Open(destination, ZipArchiveMode.Update);
                var worksheet = ReadWorksheet(zip, out string sheetPath);
                var rows = worksheet.Descendants(Main + "sheetData").Elements(Main + "row").ToArray();
                string column = ReadCells(rows[0], ReadSharedStrings(zip)).Single(pair => pair.Value == "Text").Key;
                foreach (var row in rows.Skip(1))
                    foreach (var cell in row.Elements(Main + "c").Where(cell => ExcelWorkbook.GetColumnName(cell) == column))
                    {
                        cell.RemoveNodes();
                        cell.SetAttributeValue("t", "inlineStr");
                        cell.Add(new XElement(Main + "is", new XElement(Main + "t", string.Empty)));
                    }
                zip.GetEntry(sheetPath).Delete();
                using var stream = zip.CreateEntry(sheetPath).Open();
                worksheet.Save(stream);
            }
            catch { File.Delete(destination); throw; }
        }

        internal static XDocument ReadWorksheet(ZipArchive zip, out string sheetPath)
            => ExcelWorkbook.ReadWorksheet(zip, "Texts", out sheetPath);

        internal static string[] ReadSharedStrings(ZipArchive zip) => ExcelWorkbook.ReadSharedStrings(zip);

        internal static HashSet<int> ReadPlaceholders(string text, string row, string language)
        {
            var indexes = new HashSet<int>();
            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] != '{') continue;
                if (i + 1 < text.Length && text[i + 1] == '{') { i++; continue; }
                int start = i + 1, end = start;
                while (end < text.Length && text[end] >= '0' && text[end] <= '9') end++;
                if (end > start)
                {
                    if (!int.TryParse(text.Substring(start, end - start), NumberStyles.Integer, CultureInfo.InvariantCulture, out int index) || index < 0 || index >= 64)
                        throw new FormatException($"第 {row} 行 {language} 的格式参数下标超出允许范围（0~63）。");
                    indexes.Add(index);
                }
            }
            // 普通 Get 文本可以有字面花括号；带数字参数的模板遵循完整 .NET 格式语法。
            if (indexes.Count == 0) return indexes;
            try { string.Format(CultureInfo.InvariantCulture, text, new object[indexes.Max() + 1]); }
            catch (FormatException error) { throw new FormatException($"第 {row} 行 {language} 的格式参数有误：{error.Message}", error); }
            return indexes;
        }

        internal static Dictionary<string, string> ReadCells(XElement row, string[] shared)
            => ExcelWorkbook.ReadCells(row, shared);

        internal static XDocument ReadXml(ZipArchive zip, string path) => ExcelWorkbook.ReadXml(zip, path);

        internal sealed class LocalizationExcelRow
        {
            public string Key;
            public string Text;
            public string Number;
        }
    }
}
