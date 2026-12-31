using ShellGF.Editor.Catalogs;
using ShellGF.Runtime.Localization;
using UnityEditor;
using UnityEngine;

namespace ShellGF.Editor.Localization
{
    /// <summary>纯运行时本地化 JSON 目录 Inspector；支持像数组一样自由增删语言条目与拖拽替换 JSON。</summary>
    [CustomEditor(typeof(LocalizationCatalog))]
    public sealed class LocalizationCatalogInspector : UnityEditor.Editor
    {
        private void OnEnable() => CatalogInspectorState.Load(target)?.RestoreFoldouts(serializedObject);

        private void OnDisable()
        {
            if (target != null) CatalogInspectorState.Capture(serializedObject).Save();
        }

        public override void OnInspectorGUI()
        {
            EditorGUILayout.HelpBox(
                "此处仅管理运行时本地化 JSON 目录（语言标识 → 显示名称 / 地区代码 / JSON 资产引用），不耦合 Excel 源表。\n可直接增删数组项、调整顺序或拖拽替换 JSON。",
                MessageType.Info);

            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating))
            {
                serializedObject.Update();
                var languages = serializedObject.FindProperty("languages");
                EditorGUILayout.PropertyField(languages, new GUIContent("语言与 JSON 配置列表"), true);
                serializedObject.ApplyModifiedProperties();
            }

            EditorGUILayout.Space(8f);
            if (GUILayout.Button("打开本地化 Excel 导表工具", GUILayout.Height(26f)))
                LocalizationExcelWindow.Open((LocalizationCatalog)target);
        }
    }
}
