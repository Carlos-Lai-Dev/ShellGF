using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEngine;

namespace ShellGF.Editor.Catalogs
{
    /// <summary>保存目录 Inspector 的临时状态，并在资产导入或脚本重载后恢复。</summary>
    [Serializable]
    internal sealed class CatalogInspectorState
    {
        private const string StateKey = "ShellGF.CatalogInspector.State.";
        private const string PendingKey = "ShellGF.CatalogInspector.Pending";

        [Serializable]
        private sealed class CatalogFoldout
        {
            public string key;
            public bool expanded;
        }

        public string catalogGuid;
        public string[] selection;
        public string memberName;
        public int deletionId;
        public string message;
        public bool failed;
        [SerializeField] private CatalogFoldout[] foldouts;

        internal static CatalogInspectorState Capture(SerializedObject catalog)
        {
            var folds = new List<CatalogFoldout>();
            var property = catalog.GetIterator();
            while (property.Next(true))
                if (property.hasVisibleChildren)
                    folds.Add(new CatalogFoldout { key = PropertyKey(property, catalog), expanded = property.isExpanded });
            return new CatalogInspectorState
            {
                catalogGuid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(catalog.targetObject)),
                selection = Selection.objects.Select(o => GlobalObjectId.GetGlobalObjectIdSlow(o).ToString()).ToArray(),
                foldouts = folds.ToArray()
            };
        }

        internal static CatalogInspectorState Load(UnityEngine.Object catalog)
        {
            string guid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(catalog));
            string json = SessionState.GetString(StateKey + guid, string.Empty);
            return string.IsNullOrEmpty(json) ? null : JsonUtility.FromJson<CatalogInspectorState>(json);
        }

        internal void Save() => SessionState.SetString(StateKey + catalogGuid, JsonUtility.ToJson(this));

        internal void RestoreFoldouts(SerializedObject catalog)
        {
            var saved = foldouts.ToDictionary(f => f.key, f => f.expanded);
            var property = catalog.GetIterator();
            while (property.Next(true))
                if (property.hasVisibleChildren && saved.TryGetValue(PropertyKey(property, catalog), out bool expanded))
                    property.isExpanded = expanded;
        }

        private static string PropertyKey(SerializedProperty property, SerializedObject catalog)
        {
            // 数组增删会改变下标，用枚举编号关联原来的展开状态。
            string path = property.propertyPath;
            bool language = path.StartsWith("languages.Array.data[", StringComparison.Ordinal);
            bool resolution = path.StartsWith("resolutions.Array.data[", StringComparison.Ordinal);
            string arrayName = language ? "languages" : resolution ? "resolutions" : "entries";
            string idName = language ? "language" : "id";
            string prefix = arrayName + ".Array.data[";
            if (!path.StartsWith(prefix, StringComparison.Ordinal)) return path;
            int end = path.IndexOf(']', prefix.Length);
            string rowPath = path.Substring(0, end + 1);
            int id = catalog.FindProperty(rowPath).FindPropertyRelative(idName).intValue;
            int index = int.Parse(path.Substring(prefix.Length, end - prefix.Length));
            int occurrence = 0;
            var entries = catalog.FindProperty(arrayName);
            for (int i = 0; i < index; i++)
                if (entries.GetArrayElementAtIndex(i).FindPropertyRelative(idName).intValue == id) occurrence++;
            return (language ? "language:" : resolution ? "resolution:" : "entry:") + id + ":" + occurrence + path.Substring(end + 1);
        }

        internal void Refresh(string sourcePath)
        {
            Save();
            SessionState.SetString(PendingKey, JsonUtility.ToJson(this));
            AssetDatabase.ImportAsset(AssetDatabase.GUIDToAssetPath(catalogGuid));
            if (sourcePath != null)
                AssetDatabase.ImportAsset(sourcePath); // 等待脚本重载完成后恢复，不能在这里提前清掉待恢复状态。
            else
                QueueRestore();
        }

        [DidReloadScripts]
        private static void QueueRestore()
        {
            if (string.IsNullOrEmpty(SessionState.GetString(PendingKey, string.Empty))) return;
            EditorApplication.delayCall -= RestorePending;
            EditorApplication.delayCall += RestorePending;
        }

        private static void RestorePending()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                QueueRestore();
                return;
            }
            string json = SessionState.GetString(PendingKey, string.Empty);
            if (string.IsNullOrEmpty(json)) return;
            SessionState.EraseString(PendingKey);
            var state = JsonUtility.FromJson<CatalogInspectorState>(json);
            var selected = state.selection.Select(s => GlobalObjectId.TryParse(s, out var id)
                ? GlobalObjectId.GlobalObjectIdentifierToObjectSlow(id) : null).Where(o => o != null).ToArray();
            if (!Selection.objects.SequenceEqual(selected)) Selection.objects = selected;
            foreach (var inspector in Resources.FindObjectsOfTypeAll<UnityEditor.Editor>())
                if (inspector.target != null && AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(inspector.target)) == state.catalogGuid)
                {
                    if (inspector is ResourceCatalogInspector resourceInspector) resourceInspector.RestoreState(state);
                    else
                    {
                        inspector.serializedObject.Update();
                        state.RestoreFoldouts(inspector.serializedObject);
                        inspector.Repaint();
                    }
                }
        }
    }
}
