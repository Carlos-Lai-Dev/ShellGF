using System;
using System.IO;
using ShellGF.Editor.Catalogs;
using ShellGF.Runtime.Configuration;
using UnityEditor;
using UnityEngine;

namespace ShellGF.Editor.Configuration
{
    /// <summary>纯运行时 JSON 目录 Inspector；支持直接拖拽替换/新增/移除 JSON 引用。</summary>
    [CustomEditor(typeof(ConfigCatalog))]
    public sealed class ConfigCatalogInspector : UnityEditor.Editor
    {
        [SerializeField] private string statusMessage;
        [SerializeField] private bool statusFailed;
        [SerializeField] private TextAsset pendingJson;

        private void OnEnable() => CatalogInspectorState.Load(target)?.RestoreFoldouts(serializedObject);

        private void OnDisable()
        {
            if (target != null) CatalogInspectorState.Capture(serializedObject).Save();
        }

        public override void OnInspectorGUI()
        {
            EditorGUILayout.HelpBox("此处仅管理运行时 JSON 配置目录（配置名 → JSON 资产引用）。可直接拖拽替换 JSON 资产或修改配置名。", MessageType.Info);

            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating))
            {
                var catalog = (ConfigCatalog)target;
                serializedObject.Update();
                var tables = serializedObject.FindProperty("tables");

                EditorGUILayout.LabelField($"已登记 JSON 配置（{tables.arraySize}）", EditorStyles.boldLabel);
                bool modified = false;

                for (int i = 0; i < tables.arraySize; i++)
                {
                    var entry = tables.GetArrayElementAtIndex(i);
                    var nameProp = entry.FindPropertyRelative("name");
                    var textProp = entry.FindPropertyRelative("text");
                    string configName = nameProp.stringValue;
                    var textAsset = textProp.objectReferenceValue as TextAsset;

                    using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                    {
                        string nextName = EditorGUILayout.DelayedTextField("配置名", configName);
                        if (nextName != configName)
                        {
                            string trimmed = (nextName ?? string.Empty).Trim();
                            if (string.IsNullOrEmpty(trimmed))
                            {
                                statusMessage = "配置名不能为空。";
                                statusFailed = true;
                            }
                            else if (HasDuplicateName(tables, i, trimmed))
                            {
                                statusMessage = $"配置名重复：{trimmed}。";
                                statusFailed = true;
                            }
                            else
                            {
                                nameProp.stringValue = trimmed;
                                modified = true;
                                statusMessage = $"已更新配置名为：{trimmed}。";
                                statusFailed = false;
                            }
                        }

                        var nextAsset = (TextAsset)EditorGUILayout.ObjectField("JSON 资产", textAsset, typeof(TextAsset), false);
                        if (nextAsset != textAsset)
                        {
                            if (nextAsset == null)
                            {
                                textProp.objectReferenceValue = null;
                                modified = true;
                            }
                            else
                            {
                                string path = AssetDatabase.GetAssetPath(nextAsset);
                                if (string.IsNullOrEmpty(path) || !path.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
                                {
                                    statusMessage = "请拖入项目内的 .json 文件。";
                                    statusFailed = true;
                                }
                                else
                                {
                                    textProp.objectReferenceValue = nextAsset;
                                    if (string.IsNullOrWhiteSpace(nameProp.stringValue))
                                        nameProp.stringValue = Path.GetFileNameWithoutExtension(path);
                                    modified = true;
                                    statusMessage = $"已替换 {nameProp.stringValue} 的 JSON 引用。";
                                    statusFailed = false;
                                }
                            }
                        }

                        using (new EditorGUILayout.HorizontalScope())
                        {
                            using (new EditorGUI.DisabledScope(textAsset == null))
                            {
                                if (GUILayout.Button("定位 JSON"))
                                {
                                    EditorGUIUtility.PingObject(textAsset);
                                    statusMessage = "JSON：" + AssetDatabase.GetAssetPath(textAsset);
                                    statusFailed = false;
                                }
                            }
                            if (GUILayout.Button("移除"))
                            {
                                tables.DeleteArrayElementAtIndex(i);
                                serializedObject.ApplyModifiedProperties();
                                AssetDatabase.SaveAssetIfDirty(catalog);
                                statusMessage = $"已移除配置登记：{configName}（原 JSON 文件保留未删）。";
                                statusFailed = false;
                                GUIUtility.ExitGUI();
                            }
                        }
                    }
                }

                if (modified)
                {
                    serializedObject.ApplyModifiedProperties();
                    AssetDatabase.SaveAssetIfDirty(catalog);
                }

                EditorGUILayout.Space();
                EditorGUILayout.LabelField("新增 JSON 登记", EditorStyles.boldLabel);
                pendingJson = (TextAsset)EditorGUILayout.ObjectField("拖入 JSON", pendingJson, typeof(TextAsset), false);
                using (new EditorGUI.DisabledScope(pendingJson == null))
                {
                    if (GUILayout.Button("登记到目录") && Run(() => ConfigTableEditor.RegisterJson(catalog, pendingJson)))
                    {
                        pendingJson = null;
                        GUIUtility.ExitGUI();
                    }
                }

                EditorGUILayout.Space();
                if (GUILayout.Button("打开 Excel 导表工具窗口"))
                    ConfigExcelWindow.Open(catalog);
            }

            if (!string.IsNullOrEmpty(statusMessage))
                EditorGUILayout.HelpBox(statusMessage, statusFailed ? MessageType.Error : MessageType.Info);
        }

        private static bool HasDuplicateName(SerializedProperty tables, int selfIndex, string candidate)
        {
            for (int i = 0; i < tables.arraySize; i++)
            {
                if (i == selfIndex) continue;
                if (string.Equals(tables.GetArrayElementAtIndex(i).FindPropertyRelative("name").stringValue, candidate, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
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
