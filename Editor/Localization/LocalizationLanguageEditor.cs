using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using ShellGF.Editor.Catalogs;
using ShellGF.Editor.Configuration;
using ShellGF.Runtime.Localization;
using ShellGF.Runtime.Settings;
using UnityEditor;
using UnityEngine;

namespace ShellGF.Editor.Localization
{
    /// <summary>Inspector 增删语言配置，同步 Excel、JSON 及目录引用；保留枚举编号。</summary>
    public static class LocalizationLanguageEditor
    {
        public static string AddLanguage(
            LocalizationCatalog catalog,
            string memberName,
            string displayName,
            string cultureCode,
            string excelFolder = LocalizationExcelImporter.DefaultExcelFolder,
            string jsonFolder = LocalizationExcelImporter.DefaultJsonFolder)
        {
            EnsureEditable();
            string enumAssetPath = EnumSourceWriter.ResolveEnumSourcePath(typeof(Language));
            if (!EnumSourceWriter.TryGetWritableFullPath(enumAssetPath, out string enumFullPath, out string reason))
                throw new InvalidOperationException(reason);
            string targetExcelFolder = string.IsNullOrWhiteSpace(excelFolder) ? LocalizationExcelImporter.DefaultExcelFolder : excelFolder.TrimEnd('/');
            string targetJsonFolder = string.IsNullOrWhiteSpace(jsonFolder) ? LocalizationExcelImporter.DefaultJsonFolder : jsonFolder.TrimEnd('/');
            memberName = (memberName ?? string.Empty).Trim();
            displayName = (displayName ?? string.Empty).Trim();
            cultureCode = (cultureCode ?? string.Empty).Trim();
            if (displayName.Length == 0 || cultureCode.Length == 0) throw new ArgumentException("请填写语言名称和地区代码。");
            cultureCode = CultureInfo.GetCultureInfo(cultureCode).Name;
            var chinese = catalog.GetEntry(Language.Chinese) ?? throw new InvalidOperationException("请先配置基础中文 Excel。");
            byte[] originalSource = File.ReadAllBytes(enumFullPath);
            string source = EnumSourceWriter.Append(File.ReadAllText(enumFullPath), typeof(Language), memberName, out int id);
            string excelPath = targetExcelFolder + "/" + memberName + ".xlsx";
            string jsonPath = targetJsonFolder + "/" + memberName + ".json";
            if (File.Exists(excelPath)) throw new IOException("该语言 Excel 已存在，请先选择其他名称，原文件未覆盖。");
            if (File.Exists(jsonPath)) throw new IOException("该语言 JSON 已存在，原文件未覆盖。");
            var serialized = new SerializedObject(catalog);
            var state = CatalogInspectorState.Capture(serialized);
            string originalCatalog = EditorJsonUtility.ToJson(catalog);
            bool templateCreated = false, sourceWritten = false, jsonWritten = false;
            ConfigExcelImporter.EnsureFolder(targetExcelFolder);
            try
            {
                LocalizationExcelImporter.CreateTemplate(LocalizationExcelImporter.GetSourcePath(chinese.Language, targetExcelFolder), excelPath);
                templateCreated = true;
                AssetDatabase.ImportAsset(excelPath, ImportAssetOptions.ForceSynchronousImport);
                var rows = LocalizationExcelImporter.ReadRows(Path.GetFullPath(excelPath));
                string json = JsonUtility.ToJson(new LocalizationTable(rows.Select(row => new LocalizationTextEntry(row.Key, row.Text)).ToArray()), true) + "\n";
                ConfigExcelImporter.EnsureFolder(Path.GetDirectoryName(jsonPath).Replace('\\', '/'));
                CatalogAssetFiles.WriteAtomic(jsonPath, new UTF8Encoding(false).GetBytes(json));
                jsonWritten = true;
                AssetDatabase.ImportAsset(jsonPath, ImportAssetOptions.ForceSynchronousImport);
                var languages = serialized.FindProperty("languages");
                int index = languages.arraySize;
                languages.arraySize = index + 1;
                var entry = languages.GetArrayElementAtIndex(index);
                entry.FindPropertyRelative("language").intValue = id;
                entry.FindPropertyRelative("displayName").stringValue = displayName;
                entry.FindPropertyRelative("cultureCode").stringValue = cultureCode;
                entry.FindPropertyRelative("json").objectReferenceValue = AssetDatabase.LoadAssetAtPath<TextAsset>(jsonPath);
                serialized.ApplyModifiedPropertiesWithoutUndo();
                AssetDatabase.SaveAssetIfDirty(catalog);
                bool hasBom = originalSource.Length >= 3 && originalSource[0] == 239 && originalSource[1] == 187 && originalSource[2] == 191;
                var encoding = new UTF8Encoding(hasBom);
                CatalogAssetFiles.WriteAtomic(enumFullPath, encoding.GetPreamble().Concat(encoding.GetBytes(source)).ToArray());
                sourceWritten = true;
            }
            catch
            {
                if (sourceWritten) CatalogAssetFiles.WriteAtomic(enumFullPath, originalSource);
                EditorJsonUtility.FromJsonOverwrite(originalCatalog, catalog);
                EditorUtility.SetDirty(catalog);
                AssetDatabase.SaveAssetIfDirty(catalog);
                if (templateCreated && !AssetDatabase.DeleteAsset(excelPath) && File.Exists(excelPath)) File.Delete(excelPath);
                if (jsonWritten && !AssetDatabase.DeleteAsset(jsonPath) && File.Exists(jsonPath)) File.Delete(jsonPath);
                throw;
            }
            state.Refresh(enumAssetPath);
            return $"已新增 {memberName}（编号 {id}），Excel、JSON 和引用已同步。填写译文后重新导出；空译文显示中文。";
        }

        public static string RemoveLanguage(
            LocalizationCatalog catalog,
            Language language,
            string excelFolder = LocalizationExcelImporter.DefaultExcelFolder,
            string jsonFolder = LocalizationExcelImporter.DefaultJsonFolder)
        {
            EnsureEditable();
            if (language == Language.Chinese) throw new InvalidOperationException("基础中文用于缺译时显示，不能删除。");
            var entry = catalog.GetEntry(language) ?? throw new ArgumentException("当前目录没有配置该语言。");
            string excelPath = LocalizationExcelImporter.GetSourceAssetPath(language, excelFolder);
            string targetJsonFolder = string.IsNullOrWhiteSpace(jsonFolder) ? LocalizationExcelImporter.DefaultJsonFolder : jsonFolder.TrimEnd('/');
            string jsonPath = entry.Json != null ? AssetDatabase.GetAssetPath(entry.Json) : targetJsonFolder + "/" + language + ".json";
            var serialized = new SerializedObject(catalog);
            var state = CatalogInspectorState.Capture(serialized);
            string original = EditorJsonUtility.ToJson(catalog);
            var languages = serialized.FindProperty("languages");
            for (int i = languages.arraySize - 1; i >= 0; i--)
                if (languages.GetArrayElementAtIndex(i).FindPropertyRelative("language").intValue == (int)language)
                    languages.DeleteArrayElementAtIndex(i);
            try
            {
                serialized.ApplyModifiedPropertiesWithoutUndo();
                AssetDatabase.SaveAssetIfDirty(catalog);
                CatalogAssetFiles.Delete(excelPath, jsonPath);
            }
            catch
            {
                EditorJsonUtility.FromJsonOverwrite(original, catalog);
                EditorUtility.SetDirty(catalog);
                AssetDatabase.SaveAssetIfDirty(catalog);
                throw;
            }
            state.Refresh(null);
            return $"已删除 {language} 的 Excel、JSON、配置和玩家选项，文件已移入回收站；枚举编号保留。";
        }

        private static void EnsureEditable()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("请退出 Play 后操作语言文件。");
        }
    }
}
