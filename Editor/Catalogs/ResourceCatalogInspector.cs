using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace ShellGF.Editor.Catalogs
{
    /// <summary>在目录 SO 的 Inspector 中维护资源映射与枚举成员。</summary>
    public abstract class ResourceCatalogInspector : UnityEditor.Editor
    {
        [SerializeField] private string memberName = string.Empty;
        [SerializeField] private int deletionId;
        private string message;
        private bool failed;

        private ScriptableObject Catalog => (ScriptableObject)target;
        protected abstract Type IdType { get; }
        protected abstract string SourcePath { get; }
        protected abstract string ResourcePropertyPath { get; }
        protected virtual string EntriesPropertyPath => "entries";
        protected virtual bool HasNoneId => true;
        protected virtual string HelpText => "选择枚举并拖入 Addressables 资源；运行时将资源引用转换为 key 加载。";

        // 数组追加可能复制上一行；由各目录明确重置自己的字段。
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
            var state = CatalogInspectorState.Load(target);
            if (state != null) RestoreState(state);
        }

        protected virtual void OnDisable()
        {
            if (target != null) CaptureState().Save();
        }

        private CatalogInspectorState CaptureState()
        {
            var state = CatalogInspectorState.Capture(serializedObject);
            state.memberName = memberName;
            state.deletionId = deletionId;
            state.message = message;
            state.failed = failed;
            return state;
        }

        internal void RestoreState(CatalogInspectorState state)
        {
            memberName = state.memberName;
            deletionId = state.deletionId;
            message = state.message;
            failed = state.failed;
            serializedObject.Update();
            state.RestoreFoldouts(serializedObject);
            Repaint();
        }

        private void RefreshCatalog(CatalogInspectorState previous, string sourcePath)
        {
            var state = CaptureState();
            state.selection = previous.selection;
            state.Refresh(sourcePath);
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
                        Run(() =>
                        {
                            var state = CaptureState();
                            AssetDatabase.SaveAssetIfDirty(Catalog);
                            failed = false;
                            message = "目录映射已保存，未修改枚举源码。";
                            RefreshCatalog(state, null);
                        });
            }
            bool sourceWritable = EnumSourceWriter.TryGetWritableFullPath(SourcePath, out _, out string readOnlyReason);
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("追加枚举与映射", EditorStyles.boldLabel);
            memberName = EditorGUILayout.TextField("新成员名称", memberName);
            EditorGUILayout.HelpBox(sourceWritable
                ? "填写名称后新增枚举和映射行，Unity 自动导入完成后填写新映射。"
                : readOnlyReason, MessageType.None);
            using (new EditorGUI.DisabledScope(!sourceWritable || EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode))
                if (GUILayout.Button("新增枚举并添加映射行")) Run(AddMember);
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("删除枚举与映射", EditorStyles.boldLabel);
            // 删除选择器的 0 表示未选择，编号 0 的保留成员不列入删除项。
            var removable = Enum.GetValues(IdType).Cast<object>().Select(Convert.ToInt32).Where(id => id != 0).ToArray();
            deletionId = EditorGUILayout.IntPopup("待删除枚举", deletionId,
                new[] { "None" }.Concat(removable.Select(id => Enum.GetName(IdType, id))).ToArray(),
                new[] { 0 }.Concat(removable).ToArray());
            EditorGUILayout.HelpBox("仅删映射保留枚举。删除枚举会修改源码，同时移除当前 SO 中该枚举的映射；需先处理脚本、其他目录及预制体等资产中的引用。资源文件不会删除，编号 0 的成员保留。", MessageType.None);
            using (new EditorGUI.DisabledScope(deletionId == 0 || EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode))
            {
                if (GUILayout.Button("仅删除当前 SO 的映射")) Run(() => DeleteMember(false));
                using (new EditorGUI.DisabledScope(!sourceWritable))
                    if (GUILayout.Button("删除枚举及当前映射")) Run(() => DeleteMember(true));
            }
            if (!string.IsNullOrEmpty(message)) EditorGUILayout.HelpBox(message, failed ? MessageType.Error : MessageType.Info);
        }

        protected virtual void ValidateMappings(out string error, out string warning)
        {
            var ids = new HashSet<int>();
            var errors = new List<string>();
            var warnings = new List<string>();
            var entries = serializedObject.FindProperty(EntriesPropertyPath);
            for (int i = 0; i < entries.arraySize; i++)
            {
                var entry = entries.GetArrayElementAtIndex(i);
                int id = entry.FindPropertyRelative("id").intValue;
                if ((!HasNoneId || id != 0) && !ids.Add(id))
                    errors.Add($"第 {i + 1} 行的 {Enum.ToObject(IdType, id)} 重复，一个 ID 只能对应一条映射。");
                if (HasNoneId && id == 0 && !string.IsNullOrEmpty(entry.FindPropertyRelative(ResourcePropertyPath)?.stringValue))
                    warnings.Add($"第 {i + 1} 行已配置资源但 ID 为 None，请选择对应标识或清空资源。");
            }
            error = string.Join("\n", errors);
            warning = string.Join("\n", warnings);
        }

        private void AddMember()
        {
            if (!EnumSourceWriter.TryGetWritableFullPath(SourcePath, out string fullPath, out string reason))
                throw new InvalidOperationException(reason);
            string original = File.ReadAllText(fullPath);
            string updated = EnumSourceWriter.Append(original, IdType, memberName.Trim(), out int value);
            var state = CommitChange(updated, entries =>
            {
                int index = entries.arraySize;
                entries.arraySize++;
                var row = entries.GetArrayElementAtIndex(index);
                row.FindPropertyRelative("id").intValue = value;
                InitializeEntry(row);
                row.isExpanded = true;
            }, "已追加 " + memberName.Trim() + " = " + value + "，等待 Unity 导入后填写新映射。");
            memberName = string.Empty;
            RefreshCatalog(state, SourcePath);
        }

        private void DeleteMember(bool deleteEnum)
        {
            int value = deletionId;
            string name = Enum.GetName(IdType, value);
            if (value == 0 || name == null) throw new InvalidOperationException("请选择有效的可删除枚举，编号 0 的成员保留。");
            string updated = null;
            if (deleteEnum)
            {
                if (!EnumSourceWriter.TryGetWritableFullPath(SourcePath, out string fullPath, out string reason))
                    throw new InvalidOperationException(reason);
                CheckMemberReferences(name, value);
                updated = EnumSourceWriter.Remove(File.ReadAllText(fullPath), IdType, name);
                if (!EditorUtility.DisplayDialog("删除枚举及映射", $"删除 {IdType.Name}.{name} 和当前 SO 的对应映射？\n请先处理预制体、场景及其他资产中的序列化引用。其余编号保持不变，资源文件保留。", "删除", "取消")) return;
            }
            var state = CommitChange(updated, entries =>
            {
                for (int i = entries.arraySize - 1; i >= 0; i--)
                    if (entries.GetArrayElementAtIndex(i).FindPropertyRelative("id").intValue == value)
                        entries.DeleteArrayElementAtIndex(i);
            }, deleteEnum ? "已删除 " + name + " 及当前映射，等待 Unity 导入。" : "已删除 " + name + " 的当前映射，枚举和资源文件保留。");
            if (deleteEnum) deletionId = 0;
            RefreshCatalog(state, deleteEnum ? SourcePath : null);
        }

        private void Run(Action action)
        {
            try { action(); }
            catch (Exception error) { failed = true; message = error.Message; }
        }

        private void CheckMemberReferences(string name, int value)
        {
            // 在删除源码的边界拦住常见的直接引用，避免删除后项目立即出现缺失成员错误。
            string pattern = @"\b" + Regex.Escape(IdType.Name) + @"\s*\.\s*" + Regex.Escape(name) + @"\b";
            foreach (string guid in AssetDatabase.FindAssets("t:MonoScript", new[] { "Assets" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (path != SourcePath && path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) && Regex.IsMatch(File.ReadAllText(path), pattern))
                    throw new InvalidOperationException("脚本仍引用该枚举，请先处理：" + path);
            }
            foreach (string guid in AssetDatabase.FindAssets("t:" + Catalog.GetType().Name))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var other = AssetDatabase.LoadMainAssetAtPath(path);
                if (other == null || other == Catalog) continue;
                var serialized = new SerializedObject(other);
                var entries = serialized.FindProperty(EntriesPropertyPath);
                for (int i = 0; i < entries.arraySize; i++)
                    if (entries.GetArrayElementAtIndex(i).FindPropertyRelative("id").intValue == value)
                        throw new InvalidOperationException("其他目录仍使用该枚举，请先删除对应映射：" + path);
            }
        }

        private CatalogInspectorState CommitChange(string updatedSource, Action<SerializedProperty> editEntries, string success)
        {
            var state = CaptureState();
            string path = null;
            if (updatedSource != null && !EnumSourceWriter.TryGetWritableFullPath(SourcePath, out path, out string reason))
                throw new InvalidOperationException(reason);
            byte[] originalBytes = updatedSource == null ? null : File.ReadAllBytes(path);
            string catalogJson = EditorJsonUtility.ToJson(Catalog);
            try
            {
                if (originalBytes != null)
                {
                    bool hasBom = originalBytes.Length >= 3 && originalBytes[0] == 239 && originalBytes[1] == 187 && originalBytes[2] == 191;
                    var encoding = new UTF8Encoding(hasBom);
                    CatalogAssetFiles.WriteAtomic(path, encoding.GetPreamble().Concat(encoding.GetBytes(updatedSource)).ToArray());
                }
                if (originalBytes == null) Undo.RecordObject(Catalog, "修改枚举映射");
                serializedObject.Update();
                editEntries(serializedObject.FindProperty(EntriesPropertyPath));
                if (originalBytes == null) serializedObject.ApplyModifiedProperties();
                else serializedObject.ApplyModifiedPropertiesWithoutUndo();
                state.RestoreFoldouts(serializedObject);
                AssetDatabase.SaveAssetIfDirty(Catalog);
            }
            catch
            {
                if (originalBytes != null) CatalogAssetFiles.WriteAtomic(path, originalBytes);
                EditorJsonUtility.FromJsonOverwrite(catalogJson, Catalog);
                serializedObject.Update();
                EditorUtility.SetDirty(Catalog);
                AssetDatabase.SaveAssetIfDirty(Catalog);
                throw;
            }
            failed = false;
            message = success;
            return state;
        }

    }
}
