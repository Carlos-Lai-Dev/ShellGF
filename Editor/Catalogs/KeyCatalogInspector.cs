using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace ShellGF.Editor.Catalogs
{
    /// <summary>在基于字符串 Key 的目录 SO Inspector 中维护资源映射与校验，不修改框架枚举源码。</summary>
    public abstract class KeyCatalogInspector : UnityEditor.Editor
    {
        [SerializeField] private string newKey = string.Empty;
        private string message;
        private bool failed;

        private ScriptableObject Catalog => (ScriptableObject)target;
        protected abstract string ResourcePropertyPath { get; }
        protected virtual string EntriesPropertyPath => "entries";
        protected virtual string HelpText => "填写唯一字符串 Key 并拖入 Addressables 资源；运行时将资源引用转换为 key 加载。业务常量表维护在游戏层（如 GameUIKeys）。";

        protected abstract void InitializeEntry(SerializedProperty entry);

        protected static void ClearAssetReference(SerializedProperty entry, string field)
        {
            foreach (string name in new[] { "m_AssetGUID", "m_SubObjectName", "m_SubObjectType" })
            {
                var property = entry.FindPropertyRelative(field + "." + name);
                if (property != null) property.stringValue = string.Empty;
            }
        }

        protected virtual void OnEnable()
        {
            CatalogInspectorState.Load(target)?.RestoreFoldouts(serializedObject);
        }

        protected virtual void OnDisable()
        {
            if (target != null) CatalogInspectorState.Capture(serializedObject).Save();
        }

        public override void OnInspectorGUI()
        {
            EditorGUILayout.HelpBox(HelpText, MessageType.Info);
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
            {
                DrawDefaultInspector();
                ValidateMappings(out string error, out string warning);
                if (!string.IsNullOrEmpty(error)) EditorGUILayout.HelpBox(error, MessageType.Error);
                if (!string.IsNullOrEmpty(warning)) EditorGUILayout.HelpBox(warning, MessageType.Warning);
                using (new EditorGUI.DisabledScope(!string.IsNullOrEmpty(error)))
                    if (GUILayout.Button("保存当前映射"))
                    {
                        AssetDatabase.SaveAssetIfDirty(Catalog);
                        failed = false;
                        message = "目录映射已保存。";
                    }

                EditorGUILayout.Space();
                EditorGUILayout.LabelField("新增映射行", EditorStyles.boldLabel);
                newKey = EditorGUILayout.TextField("新 Key 名称", newKey);
                EditorGUILayout.HelpBox("新增映射行不修改框架源码，无需等待编译；在游戏层常量表同步维护同名 Key 即可。", MessageType.None);
                using (new EditorGUI.DisabledScope(string.IsNullOrWhiteSpace(newKey)))
                    if (GUILayout.Button("新增映射行"))
                        AddEntry();
            }
            if (!string.IsNullOrEmpty(message)) EditorGUILayout.HelpBox(message, failed ? MessageType.Error : MessageType.Info);
        }

        protected virtual void ValidateMappings(out string error, out string warning)
        {
            var keys = new HashSet<string>(StringComparer.Ordinal);
            var errors = new List<string>();
            var warnings = new List<string>();
            var entries = serializedObject.FindProperty(EntriesPropertyPath);
            for (int i = 0; i < entries.arraySize; i++)
            {
                var entry = entries.GetArrayElementAtIndex(i);
                string rawKey = entry.FindPropertyRelative("id.value")?.stringValue ?? string.Empty;
                string key = rawKey.Trim();
                if (rawKey != key)
                    errors.Add($"第 {i + 1} 行的 Key 包含首尾空白，请去掉多余空格。");
                else if (!string.IsNullOrEmpty(key) && !keys.Add(key))
                    errors.Add($"第 {i + 1} 行的 {key} 重复，一个 Key 只能对应一条映射。");

                if (string.IsNullOrEmpty(key) && !string.IsNullOrEmpty(entry.FindPropertyRelative(ResourcePropertyPath)?.stringValue))
                    warnings.Add($"第 {i + 1} 行已配置资源但 Key 为空，请填写对应标识或清空资源。");
            }
            error = string.Join("\n", errors);
            warning = string.Join("\n", warnings);
        }

        private void AddEntry()
        {
            string trimmed = newKey.Trim();
            serializedObject.Update();
            var entries = serializedObject.FindProperty(EntriesPropertyPath);
            for (int i = 0; i < entries.arraySize; i++)
            {
                string existing = entries.GetArrayElementAtIndex(i).FindPropertyRelative("id.value")?.stringValue?.Trim();
                if (string.Equals(existing, trimmed, StringComparison.Ordinal))
                {
                    failed = true;
                    message = $"Key {trimmed} 已存在，不能重复添加。";
                    return;
                }
            }
            Undo.RecordObject(Catalog, "新增目录映射行");
            int index = entries.arraySize;
            entries.arraySize++;
            var row = entries.GetArrayElementAtIndex(index);
            row.FindPropertyRelative("id.value").stringValue = trimmed;
            InitializeEntry(row);
            row.isExpanded = true;
            serializedObject.ApplyModifiedProperties();
            AssetDatabase.SaveAssetIfDirty(Catalog);
            newKey = string.Empty;
            failed = false;
            message = $"已新增映射行：{trimmed}，请拖入对应资源并保存。";
        }
    }
}
