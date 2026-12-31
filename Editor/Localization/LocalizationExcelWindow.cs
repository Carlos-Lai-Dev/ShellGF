using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ShellGF.Runtime.Localization;
using ShellGF.Runtime.Settings;
using UnityEditor;
using UnityEngine;

namespace ShellGF.Editor.Localization
{
    /// <summary>独立本地化 Excel 导表工具窗口：通过文件夹与 SO 资产 GUID 灵活引用，移动目录或资产不断链。</summary>
    public sealed class LocalizationExcelWindow : EditorWindow
    {
        private const string ExcelFolderGuidPrefKey = "ShellGF.LocalizationExcelWindow.ExcelFolderGuid";
        private const string JsonFolderGuidPrefKey = "ShellGF.LocalizationExcelWindow.JsonFolderGuid";
        private const string CatalogGuidPrefKey = "ShellGF.LocalizationExcelWindow.CatalogGuid";

        private DefaultAsset excelFolderAsset;
        private DefaultAsset jsonFolderAsset;
        private LocalizationCatalog targetCatalog;
        private string statusMessage;
        private bool statusFailed;
        private int deletionIndex;
        private string newLanguage = string.Empty;
        private string newDisplayName = string.Empty;
        private string newCultureCode = string.Empty;
        private string newKey = string.Empty;
        private string newContext = string.Empty;
        private string deleteKey = string.Empty;
        private readonly List<LocalizationTranslationInput> translations = new List<LocalizationTranslationInput>();
        private Vector2 scrollPosition;

        [Serializable]
        private sealed class LocalizationTranslationInput
        {
            public Language language;
            public string text = string.Empty;
        }

        [MenuItem("ShellGF/工具/本地化 Excel 导表")]
        public static void OpenMenu() => Open(null);

        public static void Open(LocalizationCatalog catalog)
        {
            var window = GetWindow<LocalizationExcelWindow>("本地化 Excel 导表");
            window.minSize = new Vector2(480f, 520f);
            if (catalog != null)
            {
                window.targetCatalog = catalog;
                SaveAssetGuid(CatalogGuidPrefKey, catalog);
            }
            window.Show();
        }

        private void OnEnable()
        {
            deletionIndex = 0;
            excelFolderAsset = LoadFolderByGuidOrFallback(ExcelFolderGuidPrefKey, LocalizationExcelImporter.DefaultExcelFolder);
            jsonFolderAsset = LoadFolderByGuidOrFallback(JsonFolderGuidPrefKey, LocalizationExcelImporter.DefaultJsonFolder);
            if (targetCatalog == null)
            {
                targetCatalog = LoadAssetByGuid<LocalizationCatalog>(CatalogGuidPrefKey);
                if (targetCatalog == null)
                {
                    string[] guids = AssetDatabase.FindAssets("t:LocalizationCatalog");
                    if (guids.Length > 0)
                    {
                        targetCatalog = AssetDatabase.LoadAssetAtPath<LocalizationCatalog>(AssetDatabase.GUIDToAssetPath(guids[0]));
                        SaveAssetGuid(CatalogGuidPrefKey, targetCatalog);
                    }
                }
            }
        }

        private void OnGUI()
        {
            EditorGUILayout.HelpBox("每种语言一份 Excel（Texts 表：Key、Context、Text）。在此独立窗口完成导出、增删 Key 与语言管理，不耦合运行时 SO。", MessageType.Info);

            using (var scroll = new EditorGUILayout.ScrollViewScope(scrollPosition))
            {
                scrollPosition = scroll.scrollPosition;
                bool busy = EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating;

                using (new EditorGUI.DisabledScope(busy))
                {
                    DrawFolderAndCatalogFields();
                    if (targetCatalog == null)
                    {
                        EditorGUILayout.HelpBox("请先指定目标 LocalizationCatalog SO。", MessageType.Warning);
                        return;
                    }

                    string excelFolder = GetFolderPath(excelFolderAsset, LocalizationExcelImporter.DefaultExcelFolder);
                    string jsonFolder = GetFolderPath(jsonFolderAsset, LocalizationExcelImporter.DefaultJsonFolder);

                    EditorGUILayout.Space(6f);
                    EditorGUILayout.LabelField("源表与导出", EditorStyles.boldLabel);
                    foreach (var entry in targetCatalog.Languages)
                    {
                        string excelAssetPath = LocalizationExcelImporter.GetSourceAssetPath(entry.Language, excelFolder);
                        bool exists = File.Exists(excelAssetPath);
                        using (new EditorGUILayout.HorizontalScope())
                        {
                            EditorGUILayout.LabelField($"{entry.DisplayName} ({entry.Language})", GUILayout.Width(160f));
                            EditorGUILayout.LabelField(exists ? excelAssetPath : $"缺失：{excelAssetPath}");
                            using (new EditorGUI.DisabledScope(!exists))
                            {
                                if (GUILayout.Button("打开 Excel", GUILayout.Width(86f)))
                                    Run(() => EditorUtility.OpenWithDefaultApp(LocalizationExcelImporter.GetSourcePath(entry.Language, excelFolder)));
                            }
                        }
                    }

                    if (GUILayout.Button("导出各语言 JSON", GUILayout.Height(28f)))
                        Run(() => { statusMessage = LocalizationExcelImporter.Import(targetCatalog, excelFolder, jsonFolder); statusFailed = false; });

                    DrawAddKey(targetCatalog, excelFolder, jsonFolder);
                    DrawDeleteKey(targetCatalog, excelFolder, jsonFolder);
                    DrawAddLanguage(targetCatalog, excelFolder, jsonFolder);
                    DrawDeleteLanguage(targetCatalog, excelFolder, jsonFolder);
                }

                if (!string.IsNullOrEmpty(statusMessage))
                {
                    EditorGUILayout.Space(6f);
                    EditorGUILayout.HelpBox(statusMessage, statusFailed ? MessageType.Error : MessageType.Info);
                }
            }
        }

        private void DrawFolderAndCatalogFields()
        {
            var nextExcel = (DefaultAsset)EditorGUILayout.ObjectField("Excel 源表目录", excelFolderAsset, typeof(DefaultAsset), false);
            if (nextExcel != excelFolderAsset)
            {
                excelFolderAsset = nextExcel;
                SaveAssetGuid(ExcelFolderGuidPrefKey, excelFolderAsset);
            }

            var nextJson = (DefaultAsset)EditorGUILayout.ObjectField("JSON 输出目录", jsonFolderAsset, typeof(DefaultAsset), false);
            if (nextJson != jsonFolderAsset)
            {
                jsonFolderAsset = nextJson;
                SaveAssetGuid(JsonFolderGuidPrefKey, jsonFolderAsset);
            }

            var nextCatalog = (LocalizationCatalog)EditorGUILayout.ObjectField("目标 LocalizationCatalog", targetCatalog, typeof(LocalizationCatalog), false);
            if (nextCatalog != targetCatalog)
            {
                targetCatalog = nextCatalog;
                SaveAssetGuid(CatalogGuidPrefKey, targetCatalog);
            }
        }

        private void DrawAddKey(LocalizationCatalog catalog, string excelFolder, string jsonFolder)
        {
            EditorGUILayout.Space(8f);
            EditorGUILayout.LabelField("新增文本 Key", EditorStyles.boldLabel);
            newKey = EditorGUILayout.TextField("Key", newKey);
            newContext = EditorGUILayout.TextField("翻译说明（可选）", newContext);

            foreach (var entry in catalog.Languages)
            {
                var input = translations.FirstOrDefault(item => item.language == entry.Language);
                if (input == null)
                {
                    input = new LocalizationTranslationInput { language = entry.Language };
                    translations.Add(input);
                }
                EditorGUILayout.LabelField(entry.DisplayName + (entry.Language == Language.Chinese ? "（必填）" : "（可选）"));
                input.text = EditorGUILayout.TextArea(input.text, GUILayout.MinHeight(34f));
            }

            if (GUILayout.Button("新增 Key 并同步所有语言"))
            {
                Run(() =>
                {
                    statusMessage = LocalizationKeyEditor.AddKey(
                        catalog, newKey, newContext,
                        translations.ToDictionary(item => item.language, item => item.text),
                        excelFolder, jsonFolder);
                    statusFailed = false;
                    newKey = newContext = string.Empty;
                    foreach (var input in translations) input.text = string.Empty;
                });
            }
        }

        private void DrawDeleteKey(LocalizationCatalog catalog, string excelFolder, string jsonFolder)
        {
            EditorGUILayout.Space(8f);
            EditorGUILayout.LabelField("删除文本 Key", EditorStyles.boldLabel);
            deleteKey = EditorGUILayout.TextField("Key", deleteKey);
            if (GUILayout.Button("删除 Key 并同步所有语言"))
            {
                Run(() =>
                {
                    statusMessage = LocalizationKeyEditor.RemoveKey(catalog, deleteKey, excelFolder, jsonFolder);
                    statusFailed = false;
                    deleteKey = string.Empty;
                });
            }
        }

        private void DrawAddLanguage(LocalizationCatalog catalog, string excelFolder, string jsonFolder)
        {
            EditorGUILayout.Space(8f);
            EditorGUILayout.LabelField("新增语言", EditorStyles.boldLabel);
            newLanguage = EditorGUILayout.TextField("语言标识", newLanguage);
            newDisplayName = EditorGUILayout.TextField("显示名称", newDisplayName);
            newCultureCode = EditorGUILayout.TextField("地区代码", newCultureCode);
            if (GUILayout.Button("新增语言"))
            {
                Run(() =>
                {
                    statusMessage = LocalizationLanguageEditor.AddLanguage(catalog, newLanguage, newDisplayName, newCultureCode, excelFolder, jsonFolder);
                    statusFailed = false;
                    newLanguage = newDisplayName = newCultureCode = string.Empty;
                });
            }
        }

        private void DrawDeleteLanguage(LocalizationCatalog catalog, string excelFolder, string jsonFolder)
        {
            EditorGUILayout.Space(8f);
            EditorGUILayout.LabelField("删除语言", EditorStyles.boldLabel);
            var removable = catalog.Languages.Where(entry => entry.Language != Language.Chinese).ToArray();
            deletionIndex = Mathf.Clamp(deletionIndex, 0, removable.Length);
            deletionIndex = EditorGUILayout.Popup("待删除语言", deletionIndex,
                new[] { "None" }.Concat(removable.Select(entry => entry.DisplayName + " (" + entry.Language + ")")).ToArray());
            using (new EditorGUI.DisabledScope(deletionIndex == 0))
            {
                if (GUILayout.Button("删除语言和对应文件"))
                {
                    Run(() =>
                    {
                        statusMessage = LocalizationLanguageEditor.RemoveLanguage(catalog, removable[deletionIndex - 1].Language, excelFolder, jsonFolder);
                        statusFailed = false;
                        deletionIndex = 0;
                    });
                }
            }
        }

        private void Run(Action action)
        {
            try { action(); }
            catch (Exception error) { statusMessage = error.Message; statusFailed = true; }
        }

        private static string GetFolderPath(DefaultAsset folderAsset, string fallback)
        {
            if (folderAsset == null) return fallback;
            string path = AssetDatabase.GetAssetPath(folderAsset);
            return AssetDatabase.IsValidFolder(path) ? path : fallback;
        }

        private static DefaultAsset LoadFolderByGuidOrFallback(string prefKey, string fallbackPath)
        {
            var cached = LoadAssetByGuid<DefaultAsset>(prefKey);
            if (cached != null && AssetDatabase.IsValidFolder(AssetDatabase.GetAssetPath(cached))) return cached;
            var fallback = AssetDatabase.LoadAssetAtPath<DefaultAsset>(fallbackPath);
            if (fallback != null) SaveAssetGuid(prefKey, fallback);
            return fallback;
        }

        private static T LoadAssetByGuid<T>(string prefKey) where T : UnityEngine.Object
        {
            string guid = EditorPrefs.GetString(prefKey, string.Empty);
            if (string.IsNullOrEmpty(guid)) return null;
            string path = AssetDatabase.GUIDToAssetPath(guid);
            return string.IsNullOrEmpty(path) ? null : AssetDatabase.LoadAssetAtPath<T>(path);
        }

        private static void SaveAssetGuid(string prefKey, UnityEngine.Object asset)
        {
            if (asset == null) return;
            string path = AssetDatabase.GetAssetPath(asset);
            string guid = AssetDatabase.AssetPathToGUID(path);
            if (!string.IsNullOrEmpty(guid)) EditorPrefs.SetString(prefKey, guid);
        }
    }
}
