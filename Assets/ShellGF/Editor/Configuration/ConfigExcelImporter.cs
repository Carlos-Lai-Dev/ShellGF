using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Xml.Linq;
using ShellGF.Editor.Catalogs;
using ShellGF.Editor.Excel;
using ShellGF.Runtime.Configuration;
using UnityEditor;
using UnityEngine;

namespace ShellGF.Editor.Configuration
{
    /// <summary>独立 Excel 导表器：全部源表先解析校验通过，再原子导出为同名 JSON，可选同步登记到 ConfigCatalog。</summary>
    public static class ConfigExcelImporter
    {
        public const string DefaultExcelFolder = "Assets/ShellGF/Configuration/Editor/Excel";
        public const string DefaultJsonFolder = "Assets/ShellGF/Configuration/Json";

        private sealed class ConfigImportTable
        {
            public string Name;
            public string OutputPath;
            public string[] Headers;
            public readonly List<string[]> Rows = new List<string[]>();
        }

        public static string[] FindExcelAssetPaths(string excelFolder)
        {
            if (string.IsNullOrWhiteSpace(excelFolder) || !AssetDatabase.IsValidFolder(excelFolder))
                return Array.Empty<string>();
            string fullFolder = ToFullPath(excelFolder);
            if (!Directory.Exists(fullFolder)) return Array.Empty<string>();
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            return Directory.GetFiles(fullFolder, "*.xlsx", SearchOption.AllDirectories)
                .Where(file => !Path.GetFileName(file).StartsWith("~$", StringComparison.Ordinal))
                .OrderBy(file => file, StringComparer.OrdinalIgnoreCase)
                .Select(file => Path.GetRelativePath(projectRoot, file).Replace('\\', '/'))
                .ToArray();
        }

        public static string GetSourcePath(UnityEngine.Object source)
        {
            string path = AssetDatabase.GetAssetPath(source);
            if (string.IsNullOrEmpty(path) || !path.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("请引用项目内的 .xlsx 源表。");
            return ToFullPath(path);
        }

        public static string ImportFolder(string excelFolder, string defaultJsonFolder, ConfigCatalog catalog = null)
        {
            var assetPaths = FindExcelAssetPaths(excelFolder);
            if (assetPaths.Length == 0)
                throw new ArgumentException("指定目录中未找到 .xlsx 源表：" + excelFolder);
            return ImportFiles(assetPaths, defaultJsonFolder, catalog);
        }

        public static string ImportFiles(IEnumerable<string> excelAssetPaths, string defaultJsonFolder, ConfigCatalog catalog = null)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("请退出 Play 后再导入配置。");
            var normalizedPaths = (excelAssetPaths ?? Array.Empty<string>())
                .Where(path => !string.IsNullOrWhiteSpace(path))
                .Select(path => path.Replace('\\', '/'))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();
            if (normalizedPaths.Length == 0)
                throw new ArgumentException("请至少指定一份 .xlsx 源表。");

            var fullPaths = new string[normalizedPaths.Length];
            var tableNames = new string[normalizedPaths.Length];
            for (int i = 0; i < normalizedPaths.Length; i++)
            {
                if (!normalizedPaths[i].EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase))
                    throw new ArgumentException("仅支持项目内的 .xlsx 源表：" + normalizedPaths[i]);
                fullPaths[i] = ToFullPath(normalizedPaths[i]);
                if (!File.Exists(fullPaths[i]))
                    throw new FileNotFoundException("未找到 Excel 源文件：" + normalizedPaths[i], fullPaths[i]);
                tableNames[i] = Path.GetFileNameWithoutExtension(fullPaths[i]);
            }

            if (tableNames.Distinct(StringComparer.OrdinalIgnoreCase).Count() != tableNames.Length)
                throw new ArgumentException("Excel 文件名不能重复，每个文件需要独立的同名 JSON。");

            if (catalog != null && string.IsNullOrEmpty(AssetDatabase.GetAssetPath(catalog)))
                throw new ArgumentException("请先将 ConfigCatalog 保存为项目资产。");

            string jsonFolder = NormalizeFolder(defaultJsonFolder, DefaultJsonFolder);
            var tables = fullPaths.Select(ReadSource).ToArray();
            foreach (var table in tables)
                table.OutputPath = ResolveJsonAssetPath(table.Name, jsonFolder, catalog);

            var outputs = BuildOutputs(tables);
            Commit(tables, outputs, catalog);

            string syncHint = catalog != null ? $"并已同步登记到 {catalog.name}。" : "未指定 ConfigCatalog，仅写出 JSON 文件。";
            return $"已导出 {outputs.Count} 份配置表 JSON，共 {tables.Sum(table => table.Rows.Count)} 行，{syncHint}";
        }

        public static string ResolveJsonAssetPath(string tableName, string defaultJsonFolder, ConfigCatalog catalog = null)
        {
            if (catalog != null)
            {
                var entries = new SerializedObject(catalog).FindProperty("tables");
                for (int i = 0; i < entries.arraySize; i++)
                {
                    var entry = entries.GetArrayElementAtIndex(i);
                    var text = entry.FindPropertyRelative("text").objectReferenceValue;
                    if (string.Equals(entry.FindPropertyRelative("name").stringValue, tableName, StringComparison.OrdinalIgnoreCase) && text != null)
                        return AssetDatabase.GetAssetPath(text);
                }
            }
            return NormalizeFolder(defaultJsonFolder, DefaultJsonFolder) + "/" + tableName + ".json";
        }

        private static Dictionary<string, string> BuildOutputs(ConfigImportTable[] tables)
        {
            return tables.ToDictionary(table => table.OutputPath,
                table => ConfigJsonCodec.WriteTable(table.Headers, table.Rows));
        }

        private static ConfigImportTable ReadSource(string path)
        {
            using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var zip = new ZipArchive(file, ZipArchiveMode.Read);
            var shared = ExcelWorkbook.ReadSharedStrings(zip);
            var sheets = ExcelWorkbook.SheetNames(zip).Where(name => !name.StartsWith("_", StringComparison.Ordinal)).ToArray();
            if (sheets.Length != 1)
                throw new FormatException(Path.GetFileName(path) + " 必须保留一张数据工作表；说明表请以下划线开头。");
            string sheetName = sheets[0];
            var sheet = ExcelWorkbook.ReadWorksheet(zip, sheetName, out _);
            var rows = sheet.Descendants(ExcelWorkbook.Main + "sheetData").Elements(ExcelWorkbook.Main + "row").ToArray();
            if (rows.Length == 0) throw new FormatException(Path.GetFileName(path) + "/" + sheetName + " 缺少表头。");
            var headers = ExcelWorkbook.ReadCells(rows[0], shared).Where(cell => !string.IsNullOrWhiteSpace(cell.Value)).ToArray();
            if (headers.Any(cell => cell.Value != cell.Value.Trim()) || headers.Select(cell => cell.Value).Distinct(StringComparer.Ordinal).Count() != headers.Length || !headers.Any(cell => cell.Value == "Id"))
                throw new FormatException(Path.GetFileName(path) + "/" + sheetName + " 表头必须含 Id，列名不能重复或包含首尾空格。");
            var table = new ConfigImportTable { Name = Path.GetFileNameWithoutExtension(path), Headers = headers.Select(header => header.Value).ToArray() };
            int idColumn = Array.IndexOf(table.Headers, "Id");
            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (var line in rows.Skip(1))
            {
                var cells = ExcelWorkbook.ReadCells(line, shared);
                if (cells.Values.All(string.IsNullOrWhiteSpace)) continue;
                string location = Path.GetFileName(path) + "/" + sheetName + " 第 " + (string)line.Attribute("r") + " 行";
                if (cells.Any(cell => !string.IsNullOrWhiteSpace(cell.Value) && !headers.Any(header => header.Key == cell.Key)))
                    throw new FormatException(location + "：有数据的列缺少表头。");
                var raw = line.Elements(ExcelWorkbook.Main + "c").ToDictionary(ExcelWorkbook.GetColumnName);
                var values = new string[headers.Length];
                for (int i = 0; i < headers.Length; i++)
                {
                    cells.TryGetValue(headers[i].Key, out string value);
                    raw.TryGetValue(headers[i].Key, out var cell);
                    try { values[i] = ReadValue(cell, value); }
                    catch (FormatException error) { throw new FormatException(location + " " + headers[i].Value + "：" + error.Message, error); }
                }
                string id = values[idColumn];
                if (string.IsNullOrWhiteSpace(id) || id != id.Trim()) throw new FormatException(location + " Id 不能为空或包含首尾空白。");
                if (!names.Add(id)) throw new FormatException(location + " 当前表中的 Id 重复：" + id);
                table.Rows.Add(values);
            }
            return table;
        }

        private static string ReadValue(XElement cell, string text)
        {
            if (cell == null || string.IsNullOrEmpty(text)) return string.Empty;
            string type = (string)cell.Attribute("t");
            if (type == "s" || type == "inlineStr" || type == "str") return text;
            if (type == "b")
            {
                if (text != "0" && text != "1") throw new FormatException("布尔单元格应为 true 或 false。");
                return text == "1" ? "true" : "false";
            }
            if ((type == null || type == "n") && double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double number) && !double.IsNaN(number) && !double.IsInfinity(number)) return text;
            throw new FormatException("仅支持有效数值、文本和布尔单元格。");
        }

        private static void Commit(ConfigImportTable[] tables, Dictionary<string, string> outputs, ConfigCatalog catalog)
        {
            var beforeFiles = outputs.Keys.ToDictionary(path => path, path => File.Exists(path) ? File.ReadAllBytes(path) : null);
            string catalogBefore = catalog != null ? EditorJsonUtility.ToJson(catalog) : null;
            CatalogInspectorState state = null;
            SerializedObject serialized = null;
            if (catalog != null)
            {
                serialized = new SerializedObject(catalog);
                state = CatalogInspectorState.Capture(serialized);
            }

            try
            {
                foreach (var output in outputs)
                {
                    EnsureFolder(Path.GetDirectoryName(output.Key)?.Replace('\\', '/'));
                    CatalogAssetFiles.WriteAtomic(output.Key, new UTF8Encoding(false).GetBytes(output.Value));
                    AssetDatabase.ImportAsset(output.Key, ImportAssetOptions.ForceSynchronousImport);
                }

                if (catalog != null)
                {
                    serialized.Update();
                    var entries = serialized.FindProperty("tables");
                    foreach (var table in tables)
                    {
                        var textAsset = AssetDatabase.LoadAssetAtPath<TextAsset>(table.OutputPath);
                        if (textAsset == null)
                            throw new IOException("无法加载导出的配置 JSON：" + table.OutputPath);

                        int existingIndex = FindEntryIndex(entries, table.Name);
                        if (existingIndex >= 0)
                        {
                            var entry = entries.GetArrayElementAtIndex(existingIndex);
                            entry.FindPropertyRelative("name").stringValue = table.Name;
                            entry.FindPropertyRelative("text").objectReferenceValue = textAsset;
                        }
                        else
                        {
                            int index = entries.arraySize++;
                            var entry = entries.GetArrayElementAtIndex(index);
                            entry.FindPropertyRelative("name").stringValue = table.Name;
                            entry.FindPropertyRelative("text").objectReferenceValue = textAsset;
                        }
                    }

                    serialized.ApplyModifiedPropertiesWithoutUndo();
                    AssetDatabase.SaveAssetIfDirty(catalog);
                }
            }
            catch
            {
                foreach (var saved in beforeFiles)
                {
                    if (saved.Value == null) AssetDatabase.DeleteAsset(saved.Key);
                    else
                    {
                        CatalogAssetFiles.WriteAtomic(saved.Key, saved.Value);
                        AssetDatabase.ImportAsset(saved.Key, ImportAssetOptions.ForceSynchronousImport);
                    }
                }
                if (catalog != null && catalogBefore != null)
                {
                    EditorJsonUtility.FromJsonOverwrite(catalogBefore, catalog);
                    EditorUtility.SetDirty(catalog);
                    AssetDatabase.SaveAssetIfDirty(catalog);
                }
                throw;
            }

            state?.Refresh(null);
        }

        private static int FindEntryIndex(SerializedProperty entries, string name)
        {
            for (int i = 0; i < entries.arraySize; i++)
            {
                if (string.Equals(entries.GetArrayElementAtIndex(i).FindPropertyRelative("name").stringValue, name, StringComparison.OrdinalIgnoreCase))
                    return i;
            }
            return -1;
        }

        internal static string NormalizeFolder(string folder, string fallback)
        {
            string value = string.IsNullOrWhiteSpace(folder) ? fallback : folder.Trim().Replace('\\', '/').TrimEnd('/');
            return string.IsNullOrEmpty(value) ? fallback : value;
        }

        internal static string ToFullPath(string assetPath)
        {
            return Path.GetFullPath(Path.Combine(Directory.GetParent(Application.dataPath).FullName, assetPath));
        }

        internal static void EnsureFolder(string path)
        {
            if (string.IsNullOrEmpty(path) || AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            if (string.IsNullOrEmpty(parent) || parent == path)
                throw new ArgumentException("无效的项目目录路径：" + path, nameof(path));
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
