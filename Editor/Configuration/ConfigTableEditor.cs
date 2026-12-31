using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using ShellGF.Editor.Catalogs;
using ShellGF.Editor.Excel;
using ShellGF.Runtime.Configuration;
using UnityEditor;
using UnityEngine;

namespace ShellGF.Editor.Configuration
{
    /// <summary>管理 ConfigCatalog 的纯 JSON 登记，以及独立 Excel 导表工具的建表与删表操作。</summary>
    public static class ConfigTableEditor
    {
        public static bool ContainsJson(ConfigCatalog catalog, TextAsset json)
        {
            if (catalog == null || json == null) return false;
            var entries = new SerializedObject(catalog).FindProperty("tables");
            for (int i = 0; i < entries.arraySize; i++)
            {
                if (entries.GetArrayElementAtIndex(i).FindPropertyRelative("text").objectReferenceValue == json)
                    return true;
            }
            return false;
        }

        public static string RegisterJson(ConfigCatalog catalog, TextAsset json)
        {
            EnsureEditable();
            if (catalog == null) throw new ArgumentNullException(nameof(catalog));
            if (json == null) throw new ArgumentException("请拖入项目内的 .json 配置文件。");
            string path = AssetDatabase.GetAssetPath(json);
            if (string.IsNullOrEmpty(path) || !path.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("请引用项目内的 .json 配置文件。");
            string name = Path.GetFileNameWithoutExtension(path);
            ValidateJsonSyntax(json);

            var serialized = new SerializedObject(catalog);
            var entries = serialized.FindProperty("tables");
            for (int i = 0; i < entries.arraySize; i++)
            {
                var existing = entries.GetArrayElementAtIndex(i);
                if (existing.FindPropertyRelative("text").objectReferenceValue == json)
                    throw new ArgumentException($"该 JSON 已在目录中登记：{name}。");
                if (string.Equals(existing.FindPropertyRelative("name").stringValue, name, StringComparison.OrdinalIgnoreCase))
                    throw new ArgumentException($"当前目录已登记同名配置：{name}，请先修改文件名。");
            }

            string before = EditorJsonUtility.ToJson(catalog);
            try
            {
                int entryIndex = entries.arraySize++;
                var entry = entries.GetArrayElementAtIndex(entryIndex);
                entry.FindPropertyRelative("name").stringValue = name;
                entry.FindPropertyRelative("text").objectReferenceValue = json;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                AssetDatabase.SaveAssetIfDirty(catalog);
                return $"已登记 JSON 配置：{name}。";
            }
            catch
            {
                EditorJsonUtility.FromJsonOverwrite(before, catalog);
                EditorUtility.SetDirty(catalog);
                AssetDatabase.SaveAssetIfDirty(catalog);
                throw;
            }
        }

        public static string RemoveJson(ConfigCatalog catalog, string name)
        {
            EnsureEditable();
            if (catalog == null) throw new ArgumentNullException(nameof(catalog));
            var serialized = new SerializedObject(catalog);
            var entries = serialized.FindProperty("tables");
            int targetIndex = -1;
            for (int i = 0; i < entries.arraySize; i++)
            {
                if (string.Equals(entries.GetArrayElementAtIndex(i).FindPropertyRelative("name").stringValue, name, StringComparison.OrdinalIgnoreCase))
                {
                    targetIndex = i;
                    break;
                }
            }
            if (targetIndex < 0) throw new ArgumentException($"目录中未找到配置：{name}。");

            string before = EditorJsonUtility.ToJson(catalog);
            try
            {
                entries.DeleteArrayElementAtIndex(targetIndex);
                serialized.ApplyModifiedPropertiesWithoutUndo();
                AssetDatabase.SaveAssetIfDirty(catalog);
                return $"已移除配置登记：{name}（原 JSON 文件保留未删）。";
            }
            catch
            {
                EditorJsonUtility.FromJsonOverwrite(before, catalog);
                EditorUtility.SetDirty(catalog);
                AssetDatabase.SaveAssetIfDirty(catalog);
                throw;
            }
        }

        public static string RemoveJson(ConfigCatalog catalog, TextAsset json)
        {
            if (json == null) throw new ArgumentException("请指定要移除的 JSON 资产。");
            return RemoveJson(catalog, Path.GetFileNameWithoutExtension(AssetDatabase.GetAssetPath(json)));
        }

        public static string CreateExcel(string excelFolder, string jsonFolder, string name, string parameters, ConfigCatalog catalog = null)
        {
            EnsureEditable();
            name = (name ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(name) || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || name.EndsWith(".", StringComparison.Ordinal))
                throw new ArgumentException("请填写有效的表名，不含路径或扩展名，例如 Skills。");
            if (name.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase) || name.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("表名不需要填写扩展名。");

            var fields = (parameters ?? string.Empty)
                .Split(new[] { ',', '，', ';', '；' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(field => field.Trim())
                .Where(field => field.Length > 0)
                .ToArray();
            var headers = new[] { "Id", "Context" }.Concat(fields).ToArray();
            if (headers.Distinct(StringComparer.Ordinal).Count() != headers.Length)
                throw new ArgumentException("参数列不能重复，也不能使用 Id 或 Context。");

            string normalizedExcelFolder = ConfigExcelImporter.NormalizeFolder(excelFolder, ConfigExcelImporter.DefaultExcelFolder);
            string normalizedJsonFolder = ConfigExcelImporter.NormalizeFolder(jsonFolder, ConfigExcelImporter.DefaultJsonFolder);
            string excelAssetPath = normalizedExcelFolder + "/" + name + ".xlsx";
            string jsonAssetPath = ConfigExcelImporter.ResolveJsonAssetPath(name, normalizedJsonFolder, catalog);
            if (File.Exists(ConfigExcelImporter.ToFullPath(excelAssetPath)) || File.Exists(ConfigExcelImporter.ToFullPath(jsonAssetPath)))
                throw new IOException("同名 Excel 或 JSON 已存在，原文件未覆盖。");

            bool created = false;
            try
            {
                ConfigExcelImporter.EnsureFolder(normalizedExcelFolder);
                using (var output = new FileStream(ConfigExcelImporter.ToFullPath(excelAssetPath), FileMode.CreateNew, FileAccess.Write))
                {
                    created = true;
                    ExcelWorkbookWriter.Write(output, headers);
                }
                AssetDatabase.ImportAsset(excelAssetPath, ImportAssetOptions.ForceSynchronousImport);
                string result = ConfigExcelImporter.ImportFiles(new[] { excelAssetPath }, normalizedJsonFolder, catalog);
                return $"已创建 {name}.xlsx 与同名空 JSON。打开 Excel 填写数据后再导出。\n{result}";
            }
            catch
            {
                if (created && !AssetDatabase.DeleteAsset(excelAssetPath))
                {
                    string full = ConfigExcelImporter.ToFullPath(excelAssetPath);
                    if (File.Exists(full)) File.Delete(full);
                }
                throw;
            }
        }

        public static string DeleteExcel(string excelAssetPath, string defaultJsonFolder, ConfigCatalog catalog = null)
        {
            EnsureEditable();
            if (string.IsNullOrWhiteSpace(excelAssetPath) || !excelAssetPath.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("请指定项目内的 .xlsx 文件。");
            string name = Path.GetFileNameWithoutExtension(excelAssetPath);
            string jsonAssetPath = ConfigExcelImporter.ResolveJsonAssetPath(name, defaultJsonFolder, catalog);

            string catalogBefore = catalog != null ? EditorJsonUtility.ToJson(catalog) : null;
            try
            {
                if (catalog != null)
                {
                    var serialized = new SerializedObject(catalog);
                    var entries = serialized.FindProperty("tables");
                    for (int i = entries.arraySize - 1; i >= 0; i--)
                    {
                        if (string.Equals(entries.GetArrayElementAtIndex(i).FindPropertyRelative("name").stringValue, name, StringComparison.OrdinalIgnoreCase))
                            entries.DeleteArrayElementAtIndex(i);
                    }
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                    AssetDatabase.SaveAssetIfDirty(catalog);
                }

                bool hasJson = File.Exists(ConfigExcelImporter.ToFullPath(jsonAssetPath));
                if (hasJson) CatalogAssetFiles.Delete(excelAssetPath, jsonAssetPath);
                else CatalogAssetFiles.Delete(excelAssetPath);
            }
            catch
            {
                if (catalog != null && catalogBefore != null)
                {
                    EditorJsonUtility.FromJsonOverwrite(catalogBefore, catalog);
                    EditorUtility.SetDirty(catalog);
                    AssetDatabase.SaveAssetIfDirty(catalog);
                }
                throw;
            }

            return $"已删除 {name} 的 Excel、对应 JSON 与目录登记，文件已移入回收站。";
        }

        private static void ValidateJsonSyntax(TextAsset json)
        {
            if (string.IsNullOrWhiteSpace(json.text))
                throw new FormatException(json.name + ".json 内容为空。");
            try { JToken.Parse(json.text); }
            catch (JsonException error) { throw new FormatException($"{json.name}.json 语法错误：{error.Message}", error); }
        }

        private static void EnsureEditable()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("请退出 Play 后操作配置表。");
        }
    }
}
