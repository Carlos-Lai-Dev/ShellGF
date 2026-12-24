using System;
using System.IO;
using ShellGF.Runtime.Configuration;
using UnityEditor;
using UnityEngine;

namespace ShellGF.Editor.Configuration
{
    /// <summary>独立 Excel 导表工具窗口：通过文件夹与 SO 资产 GUID 灵活引用，移动目录或资产不断链。</summary>
    public sealed class ConfigExcelWindow : EditorWindow
    {
        private const string ExcelFolderGuidPrefKey = "ShellGF.ConfigExcelWindow.ExcelFolderGuid";
        private const string JsonFolderGuidPrefKey = "ShellGF.ConfigExcelWindow.JsonFolderGuid";
        private const string CatalogGuidPrefKey = "ShellGF.ConfigExcelWindow.CatalogGuid";

        private DefaultAsset excelFolderAsset;
        private DefaultAsset jsonFolderAsset;
        private ConfigCatalog targetCatalog;
        private string newTableName = string.Empty;
        private string newTableParameters = string.Empty;
        private string statusMessage;
        private bool statusFailed;
        private Vector2 scrollPosition;

        [MenuItem("ShellGF/工具/Excel 导表")]
        public static void OpenMenu() => Open(null);

        public static void Open(ConfigCatalog catalog)
        {
            var window = GetWindow<ConfigExcelWindow>("Excel 导表工具");
            window.minSize = new Vector2(460f, 420f);
            if (catalog != null)
            {
                window.targetCatalog = catalog;
                SaveAssetGuid(CatalogGuidPrefKey, catalog);
            }
            window.Show();
        }

        private void OnEnable()
        {
            excelFolderAsset = LoadFolderByGuidOrFallback(ExcelFolderGuidPrefKey, ConfigExcelImporter.DefaultExcelFolder);
            jsonFolderAsset = LoadFolderByGuidOrFallback(JsonFolderGuidPrefKey, ConfigExcelImporter.DefaultJsonFolder);
            if (targetCatalog == null)
            {
                targetCatalog = LoadAssetByGuid<ConfigCatalog>(CatalogGuidPrefKey);
                if (targetCatalog == null)
                {
                    string[] guids = AssetDatabase.FindAssets("t:ConfigCatalog");
                    if (guids.Length > 0)
                    {
                        targetCatalog = AssetDatabase.LoadAssetAtPath<ConfigCatalog>(AssetDatabase.GUIDToAssetPath(guids[0]));
                        SaveAssetGuid(CatalogGuidPrefKey, targetCatalog);
                    }
                }
            }
        }

        private void OnGUI()
        {
            EditorGUILayout.HelpBox("独立 Excel → JSON 导表工具。目录与 ConfigCatalog 均通过资产引用（GUID）关联，移动或重命名文件夹不会失效。", MessageType.Info);

            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating))
            {
                DrawReferenceSettings();
                EditorGUILayout.Space();

                string excelFolder = GetFolderPath(excelFolderAsset);
                string jsonFolder = GetFolderPath(jsonFolderAsset);
                var excelPaths = ConfigExcelImporter.FindExcelAssetPaths(excelFolder);

                using (new EditorGUI.DisabledScope(excelPaths.Length == 0 || string.IsNullOrEmpty(jsonFolder)))
                {
                    if (GUILayout.Button($"导出全部 Excel → JSON（{excelPaths.Length} 份）", GUILayout.Height(30f)))
                        Run(() => ConfigExcelImporter.ImportFiles(excelPaths, jsonFolder, targetCatalog));
                }

                EditorGUILayout.Space();
                scrollPosition = EditorGUILayout.BeginScrollView(scrollPosition);
                DrawExcelList(excelPaths, jsonFolder);
                EditorGUILayout.Space();
                DrawCreateTableSection(excelFolder, jsonFolder);
                EditorGUILayout.EndScrollView();
            }

            if (!string.IsNullOrEmpty(statusMessage))
                EditorGUILayout.HelpBox(statusMessage, statusFailed ? MessageType.Error : MessageType.Info);
        }

        private void DrawReferenceSettings()
        {
            EditorGUILayout.LabelField("资产与目录引用", EditorStyles.boldLabel);

            var nextExcelFolder = (DefaultAsset)EditorGUILayout.ObjectField("Excel 源目录", excelFolderAsset, typeof(DefaultAsset), false);
            if (nextExcelFolder != excelFolderAsset)
            {
                if (nextExcelFolder == null || AssetDatabase.IsValidFolder(AssetDatabase.GetAssetPath(nextExcelFolder)))
                {
                    excelFolderAsset = nextExcelFolder;
                    SaveAssetGuid(ExcelFolderGuidPrefKey, excelFolderAsset);
                    statusMessage = string.Empty;
                    statusFailed = false;
                }
                else
                {
                    statusMessage = "请拖入项目内的文件夹作为 Excel 源目录。";
                    statusFailed = true;
                }
            }

            var nextJsonFolder = (DefaultAsset)EditorGUILayout.ObjectField("JSON 输出目录", jsonFolderAsset, typeof(DefaultAsset), false);
            if (nextJsonFolder != jsonFolderAsset)
            {
                if (nextJsonFolder == null || AssetDatabase.IsValidFolder(AssetDatabase.GetAssetPath(nextJsonFolder)))
                {
                    jsonFolderAsset = nextJsonFolder;
                    SaveAssetGuid(JsonFolderGuidPrefKey, jsonFolderAsset);
                    statusMessage = string.Empty;
                    statusFailed = false;
                }
                else
                {
                    statusMessage = "请拖入项目内的文件夹作为 JSON 输出目录。";
                    statusFailed = true;
                }
            }

            var nextCatalog = (ConfigCatalog)EditorGUILayout.ObjectField("同步到 ConfigCatalog", targetCatalog, typeof(ConfigCatalog), false);
            if (nextCatalog != targetCatalog)
            {
                targetCatalog = nextCatalog;
                SaveAssetGuid(CatalogGuidPrefKey, targetCatalog);
            }
        }

        private void DrawExcelList(string[] excelPaths, string jsonFolder)
        {
            EditorGUILayout.LabelField($"源目录 Excel 列表（{excelPaths.Length}）", EditorStyles.boldLabel);
            if (excelFolderAsset == null)
            {
                EditorGUILayout.HelpBox("请先拖入一个 Excel 源目录文件夹。", MessageType.None);
                return;
            }
            if (excelPaths.Length == 0)
            {
                EditorGUILayout.HelpBox("当前源目录下没有找到 .xlsx 文件。", MessageType.None);
                return;
            }

            for (int i = 0; i < excelPaths.Length; i++)
            {
                string excelPath = excelPaths[i];
                string tableName = Path.GetFileNameWithoutExtension(excelPath);
                string resolvedJsonPath = ConfigExcelImporter.ResolveJsonAssetPath(tableName, jsonFolder, targetCatalog);
                var excelAsset = AssetDatabase.LoadMainAssetAtPath(excelPath);
                var jsonAsset = AssetDatabase.LoadAssetAtPath<TextAsset>(resolvedJsonPath);

                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    EditorGUILayout.ObjectField("Excel 源文件", excelAsset, typeof(UnityEngine.Object), false);
                    EditorGUILayout.ObjectField("对应 JSON", jsonAsset, typeof(TextAsset), false);

                    using (new EditorGUILayout.HorizontalScope())
                    {
                        if (GUILayout.Button("打开 Excel"))
                        {
                            Run(() =>
                            {
                                EditorUtility.OpenWithDefaultApp(ConfigExcelImporter.ToFullPath(excelPath));
                                return $"已打开 {tableName}.xlsx。";
                            });
                        }
                        using (new EditorGUI.DisabledScope(string.IsNullOrEmpty(jsonFolder)))
                        {
                            if (GUILayout.Button("单独导出"))
                                Run(() => ConfigExcelImporter.ImportFiles(new[] { excelPath }, jsonFolder, targetCatalog));
                        }
                        if (GUILayout.Button("定位 JSON"))
                        {
                            Run(() =>
                            {
                                if (jsonAsset == null) throw new FileNotFoundException("尚无对应 JSON，请先导出。");
                                EditorGUIUtility.PingObject(jsonAsset);
                                return "JSON：" + resolvedJsonPath;
                            });
                        }
                        if (GUILayout.Button("删除"))
                        {
                            if (EditorUtility.DisplayDialog("删除配置表", $"确认将 {tableName}.xlsx 及其对应 JSON 移入回收站，并移除目录登记？", "删除", "取消"))
                            {
                                Run(() => ConfigTableEditor.DeleteExcel(excelPath, jsonFolder, targetCatalog));
                                GUIUtility.ExitGUI();
                            }
                        }
                    }
                }
            }
        }

        private void DrawCreateTableSection(string excelFolder, string jsonFolder)
        {
            EditorGUILayout.LabelField("新建 Excel 模板表", EditorStyles.boldLabel);
            newTableName = EditorGUILayout.TextField("表名", newTableName);
            newTableParameters = EditorGUILayout.TextField("参数列（逗号分隔）", newTableParameters);
            EditorGUILayout.HelpBox("例如表名 Skills，参数列 cost,cooldown。自动创建带标准样式的 .xlsx 并导出空 JSON。", MessageType.None);
            using (new EditorGUI.DisabledScope(string.IsNullOrWhiteSpace(newTableName) || string.IsNullOrEmpty(excelFolder) || string.IsNullOrEmpty(jsonFolder)))
            {
                if (GUILayout.Button("创建 Excel 并导出空 JSON"))
                {
                    if (Run(() => ConfigTableEditor.CreateExcel(excelFolder, jsonFolder, newTableName, newTableParameters, targetCatalog)))
                    {
                        newTableName = string.Empty;
                        newTableParameters = string.Empty;
                        GUIUtility.ExitGUI();
                    }
                }
            }
        }

        private static string GetFolderPath(DefaultAsset folder)
        {
            if (folder == null) return string.Empty;
            string path = AssetDatabase.GetAssetPath(folder);
            return AssetDatabase.IsValidFolder(path) ? path : string.Empty;
        }

        private static DefaultAsset LoadFolderByGuidOrFallback(string prefKey, string fallbackPath)
        {
            var saved = LoadAssetByGuid<DefaultAsset>(prefKey);
            if (saved != null && AssetDatabase.IsValidFolder(AssetDatabase.GetAssetPath(saved)))
                return saved;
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
            if (asset == null)
            {
                EditorPrefs.DeleteKey(prefKey);
                return;
            }
            string path = AssetDatabase.GetAssetPath(asset);
            string guid = string.IsNullOrEmpty(path) ? string.Empty : AssetDatabase.AssetPathToGUID(path);
            EditorPrefs.SetString(prefKey, guid);
        }

        private bool Run(Func<string> action)
        {
            try
            {
                statusMessage = action();
                statusFailed = false;
                return true;
            }
            catch (Exception error)
            {
                statusMessage = error.Message;
                statusFailed = true;
                return false;
            }
        }
    }
}
