using System;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ShellGF.Editor.UI
{
    /// <summary>通过 Unity 原生 API 批量替换预制体和场景中的文本字体。</summary>
    public sealed class FontReplacementWindow : EditorWindow
    {
        [SerializeField] private DefaultAsset folder;
        [SerializeField] private TMP_FontAsset tmpFont;
        [SerializeField] private Material tmpMaterial;
        [SerializeField] private Font legacyFont;
        [SerializeField] private bool includePrefabs = true;
        [SerializeField] private bool includeScenes = true;
        [SerializeField] private bool updateDefaultFont = true;
        [SerializeField] private string message;
        [SerializeField] private bool failed;
        private Vector2 scroll;

        private sealed class FontReplacementReport
        {
            internal int prefabs, scenes, tmp, legacy, pendingSave;
            internal bool defaultUpdated;
            internal int TextCount => tmp + legacy;
            public override string ToString() => $"预制体 {prefabs} 份，场景 {scenes} 份；TMP 文本 {tmp} 个，旧版文本 {legacy} 个。";
        }

        [MenuItem("ShellGF/工具/一键替换字体")]
        public static void Open()
        {
            var window = GetWindow<FontReplacementWindow>("一键替换字体");
            window.minSize = new Vector2(400, 380);
            window.Show();
        }

        private void OnEnable()
        {
            if (folder == null) folder = AssetDatabase.LoadAssetAtPath<DefaultAsset>("Assets");
        }

        private void OnGUI()
        {
            scroll = EditorGUILayout.BeginScrollView(scroll);
            EditorGUILayout.HelpBox("选择目标字体，一键替换目录下预制体和场景中的文本，包含未启用对象。保留字号、颜色、对齐及粗体等设置。", MessageType.Info);
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating))
            {
                folder = (DefaultAsset)EditorGUILayout.ObjectField("项目目录", folder, typeof(DefaultAsset), false);
                EditorGUILayout.Space();
                EditorGUI.BeginChangeCheck();
                tmpFont = (TMP_FontAsset)EditorGUILayout.ObjectField("目标 TMP 字体", tmpFont, typeof(TMP_FontAsset), false);
                if (EditorGUI.EndChangeCheck()) tmpMaterial = null;
                tmpMaterial = (Material)EditorGUILayout.ObjectField("字体材质（可选）", tmpMaterial, typeof(Material), false);
                EditorGUILayout.HelpBox("TMP 使用字体 .asset；描边等效果可指定该字体的 Material Preset。材质留空时，新字体使用自身默认材质。", MessageType.None);
                legacyFont = (Font)EditorGUILayout.ObjectField("旧版 Text / TextMesh", legacyFont, typeof(Font), false);
                EditorGUILayout.HelpBox("旧版文本使用 .ttf / .otf；不需要替换的类型留空即可。", MessageType.None);
                includePrefabs = EditorGUILayout.Toggle("替换预制体", includePrefabs);
                includeScenes = EditorGUILayout.Toggle("替换场景", includeScenes);
                using (new EditorGUI.DisabledScope(tmpFont == null))
                    updateDefaultFont = EditorGUILayout.Toggle("设为 TMP 默认字体", updateDefaultFont);
                EditorGUILayout.Space();
                EditorGUILayout.HelpBox("替换会保存预制体和未打开的场景；已打开的场景或预制体保留为待保存状态，可撤销字体修改。", MessageType.None);
                if (GUILayout.Button("扫描文本使用情况")) Scan();
                using (new EditorGUI.DisabledScope(tmpFont == null && legacyFont == null))
                    if (GUILayout.Button("一键替换字体", GUILayout.Height(30))) Run(true);
            }
            if (!string.IsNullOrEmpty(message)) EditorGUILayout.HelpBox(message, failed ? MessageType.Error : MessageType.Info);
            EditorGUILayout.EndScrollView();
        }

        public string Result => message;
        public void Scan() => Run(false);

        private void Run(bool replace)
        {
            var report = new FontReplacementReport();
            var active = SceneManager.GetActiveScene();
            int undoGroup = -1;
            string currentPath = string.Empty;
            try
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("请退出 Play 后操作字体。");
                string path = AssetDatabase.GetAssetPath(folder);
                if (!AssetDatabase.IsValidFolder(path) || (path != "Assets" && !path.StartsWith("Assets/", StringComparison.Ordinal)))
                    throw new ArgumentException("请选择 Assets 内的项目目录。");
                if (replace && tmpFont == null && legacyFont == null) throw new ArgumentException("请先选择目标字体。");
                if (replace && tmpMaterial != null && (tmpFont == null || tmpMaterial.mainTexture != tmpFont.atlasTexture))
                    throw new ArgumentException("字体材质需要使用目标 TMP 字体的图集。");
                if (replace)
                {
                    Undo.IncrementCurrentGroup();
                    undoGroup = Undo.GetCurrentGroup();
                    Undo.SetCurrentGroupName("批量替换字体");
                }
                string[] prefabPaths = includePrefabs ? AssetDatabase.FindAssets("t:Prefab", new[] { path }).Select(AssetDatabase.GUIDToAssetPath)
                    .Where(file => file.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
                    .OrderBy(file => AssetDatabase.GetDependencies(file, true).Length).ToArray() : Array.Empty<string>();
                string[] scenePaths = includeScenes ? AssetDatabase.FindAssets("t:Scene", new[] { path }).Select(AssetDatabase.GUIDToAssetPath).ToArray() : Array.Empty<string>();
                int total = prefabPaths.Length + scenePaths.Length, index = 0;
                foreach (string file in prefabPaths)
                {
                    currentPath = file;
                    EditorUtility.DisplayProgressBar(replace ? "替换字体" : "扫描字体", file, (float)index++ / Math.Max(1, total));
                    ProcessPrefab(file, replace, report);
                }
                foreach (string file in scenePaths)
                {
                    currentPath = file;
                    EditorUtility.DisplayProgressBar(replace ? "替换字体" : "扫描字体", file, (float)index++ / Math.Max(1, total));
                    ProcessScene(file, replace, report);
                }
                if (replace && tmpFont != null && updateDefaultFont)
                {
                    currentPath = "TMP Settings";
                    var settings = TMP_Settings.instance;
                    if (settings != null && TMP_Settings.defaultFontAsset != tmpFont)
                    {
                        var serialized = new SerializedObject(settings);
                        serialized.FindProperty("m_defaultFontAsset").objectReferenceValue = tmpFont;
                        serialized.ApplyModifiedPropertiesWithoutUndo();
                        AssetDatabase.SaveAssetIfDirty(settings);
                        report.defaultUpdated = true;
                    }
                }
                failed = false;
                message = (replace ? "替换完成：" : "扫描结果：") + report;
                if (report.pendingSave > 0) message += $"\n{report.pendingSave} 份已打开内容尚未保存，请检查后手动保存。";
                if (report.defaultUpdated) message += "\nTMP 默认字体已同步更新。";
            }
            catch (Exception error)
            {
                failed = true;
                message = $"{currentPath}\n{error.Message}";
                if (replace) message += "\n已完成的替换：" + report;
            }
            finally
            {
                if (undoGroup >= 0) Undo.CollapseUndoOperations(undoGroup);
                if (active.IsValid() && active.isLoaded && SceneManager.GetActiveScene() != active) SceneManager.SetActiveScene(active);
                EditorUtility.ClearProgressBar();
            }
            Repaint();
        }

        private void ProcessPrefab(string path, bool replace, FontReplacementReport report)
        {
            var stage = PrefabStageUtility.GetCurrentPrefabStage();
            if (stage != null && stage.assetPath == path)
            {
                if (ProcessRoot(stage.prefabContentsRoot, replace, true, report) == 0) return;
                report.prefabs++;
                if (replace) { EditorSceneManager.MarkSceneDirty(stage.scene); report.pendingSave++; }
                return;
            }
            if (!replace)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab != null && ProcessRoot(prefab, false, false, report) > 0) report.prefabs++;
                return;
            }
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                if (ProcessRoot(root, true, false, report) == 0) return;
                PrefabUtility.SaveAsPrefabAsset(root, path, out bool success);
                if (!success) throw new IOException("无法保存预制体。请检查文件是否只读。");
                report.prefabs++;
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        private void ProcessScene(string path, bool replace, FontReplacementReport report)
        {
            var scene = SceneManager.GetSceneByPath(path);
            bool inHierarchy = scene.IsValid();
            bool opened = inHierarchy && scene.isLoaded;
            if (!opened) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                int count = 0;
                foreach (var root in scene.GetRootGameObjects()) count += ProcessRoot(root, replace, opened, report);
                if (count == 0) return;
                if (replace)
                {
                    EditorSceneManager.MarkSceneDirty(scene);
                    if (opened) report.pendingSave++;
                    else if (!EditorSceneManager.SaveScene(scene)) throw new IOException("无法保存场景；该场景已保留打开，请检查后手动保存。");
                }
                report.scenes++;
            }
            finally
            {
                if (!opened && (!replace || !scene.isDirty)) EditorSceneManager.CloseScene(scene, !inHierarchy);
            }
        }

        private int ProcessRoot(GameObject root, bool replace, bool undo, FontReplacementReport report)
        {
            int before = report.TextCount;
            foreach (var text in root.GetComponentsInChildren<TMP_Text>(true))
            {
                if (replace)
                {
                    if (tmpFont == null || (text.font == tmpFont && (tmpMaterial == null || text.fontSharedMaterial == tmpMaterial))) continue;
                    if (undo) Undo.RecordObject(text, "替换 TMP 字体");
                    text.font = tmpFont;
                    text.fontSharedMaterial = tmpMaterial != null ? tmpMaterial : tmpFont.material;
                    RecordChange(text);
                }
                report.tmp++;
            }
            foreach (var text in root.GetComponentsInChildren<Text>(true))
            {
                if (replace)
                {
                    if (legacyFont == null || text.font == legacyFont) continue;
                    if (undo) Undo.RecordObject(text, "替换 Text 字体");
                    text.font = legacyFont;
                    RecordChange(text);
                }
                report.legacy++;
            }
            foreach (var text in root.GetComponentsInChildren<TextMesh>(true))
            {
                if (replace)
                {
                    if (legacyFont == null || text.font == legacyFont) continue;
                    if (undo) Undo.RecordObject(text, "替换 TextMesh 字体");
                    text.font = legacyFont;
                    RecordChange(text);
                    var renderer = text.GetComponent<Renderer>();
                    if (renderer != null)
                    {
                        if (undo) Undo.RecordObject(renderer, "替换 TextMesh 字体材质");
                        renderer.sharedMaterial = legacyFont.material;
                        RecordChange(renderer);
                    }
                }
                report.legacy++;
            }
            return report.TextCount - before;
        }

        private static void RecordChange(Component component)
        {
            EditorUtility.SetDirty(component);
            if (PrefabUtility.IsPartOfPrefabInstance(component)) PrefabUtility.RecordPrefabInstancePropertyModifications(component);
        }
    }
}
