using System;
using System.Collections.Generic;
using System.IO;
using ShellGF.Runtime.Audio;
using ShellGF.Runtime.Scenes;
using ShellGF.Runtime.UI;
using TMPro;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.AddressableAssets.Settings.GroupSchemas;
using UnityEngine;

namespace ShellGF.Editor.Samples
{
    /// <summary>
    /// 导入 StarterGame 示例后的一键初始化工具：
    /// 自动登记示例 UI/音频的 Addressables 资源，同步 SceneCatalog 路径并将示例场景加入 Build Settings。
    /// </summary>
    public static class StarterSampleSetup
    {
        private const string MenuPath = "ShellGF/工具/初始化 StarterGame 示例";
        private const string AddressableGroupName = "ShellGF Starter";
        private const string SampleFolderMarker = "StarterGame";

        [MenuItem(MenuPath, false, 200)]
        public static void Setup()
        {
            if (!TryLocateSampleRoot(out string sampleRoot))
            {
                string message =
                    "未在 Assets 中找到 StarterGame 示例目录。\n\n" +
                    "请先在 Window → Package Manager → ShellGF Core → Samples 中点击 Import 导入 StarterGame，然后再执行本工具。";
                if (Application.isBatchMode)
                    Debug.LogError($"[ShellGF] {message}");
                else
                    EditorUtility.DisplayDialog("ShellGF StarterGame 初始化", message, "确定");
                return;
            }

            string summary = SetupAtRoot(sampleRoot);
            Debug.Log($"[ShellGF] {summary}");
            if (!Application.isBatchMode)
                EditorUtility.DisplayDialog("ShellGF StarterGame 初始化完成", summary, "确定");
        }

        public static string SetupAtRoot(string sampleRoot)
        {
            if (string.IsNullOrEmpty(sampleRoot))
                throw new ArgumentException("示例目录路径不能为空。", nameof(sampleRoot));

            sampleRoot = sampleRoot.Replace('\\', '/').TrimEnd('/');

            int addressableCount = RegisterSampleAddressables(sampleRoot);
            int sceneCount = ConfigureSampleScenes(sampleRoot);
            int fontFixedCount = AssignDefaultTmpFontIfMissing(sampleRoot);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            return $"已完成 StarterGame 示例初始化（目录：{sampleRoot}）：\n" +
                   $"- 已登记 Addressables 资源：{addressableCount} 项（分组：{AddressableGroupName}）\n" +
                   $"- 已同步 SceneCatalog 与 Build Settings 场景：{sceneCount} 个\n" +
                   $"- 已为缺失字体的示例文本补齐工程默认 TMP 字体：{fontFixedCount} 处\n\n" +
                   $"现在可以直接打开 {sampleRoot}/Game/Scenes/MenuScene.unity 运行体验。";
        }

        private static bool TryLocateSampleRoot(out string sampleRoot)
        {
            sampleRoot = null;
            string[] catalogGuids = AssetDatabase.FindAssets("t:SceneCatalog", new[] { "Assets" });
            foreach (string guid in catalogGuids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid).Replace('\\', '/');
                int markerIndex = path.IndexOf(SampleFolderMarker, StringComparison.OrdinalIgnoreCase);
                if (markerIndex < 0) continue;

                string candidate = path.Substring(0, markerIndex + SampleFolderMarker.Length);
                if (AssetDatabase.IsValidFolder(candidate))
                {
                    sampleRoot = candidate;
                    return true;
                }
            }

            return false;
        }

        private static int RegisterSampleAddressables(string sampleRoot)
        {
            AddressableAssetSettings settings = AddressableAssetSettingsDefaultObject.GetSettings(true);
            if (settings == null)
                throw new InvalidOperationException("无法获取或创建 AddressableAssetSettings。");

            AddressableAssetGroup group = settings.FindGroup(AddressableGroupName);
            if (group == null)
            {
                group = settings.CreateGroup(
                    AddressableGroupName,
                    false,
                    false,
                    true,
                    null,
                    typeof(BundledAssetGroupSchema),
                    typeof(ContentUpdateGroupSchema));
            }

            var assetGuids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            CollectAssetReferenceGuids<UICatalog>(sampleRoot, "entries", "prefab", assetGuids);
            CollectAssetReferenceGuids<AudioCatalog>(sampleRoot, "entries", "clip", assetGuids);

            int registered = 0;
            foreach (string guid in assetGuids)
            {
                string assetPath = AssetDatabase.GUIDToAssetPath(guid);
                if (string.IsNullOrEmpty(assetPath)) continue;

                AddressableAssetEntry entry = settings.CreateOrMoveEntry(guid, group, false, false);
                if (entry != null)
                {
                    entry.address = Path.GetFileNameWithoutExtension(assetPath);
                    registered++;
                }
            }

            EditorUtility.SetDirty(group);
            EditorUtility.SetDirty(settings);
            return registered;
        }

        private static void CollectAssetReferenceGuids<TCatalog>(
            string sampleRoot,
            string entriesField,
            string referenceField,
            HashSet<string> results) where TCatalog : UnityEngine.Object
        {
            string[] catalogGuids = AssetDatabase.FindAssets($"t:{typeof(TCatalog).Name}", new[] { sampleRoot });
            foreach (string catalogGuid in catalogGuids)
            {
                string catalogPath = AssetDatabase.GUIDToAssetPath(catalogGuid);
                var catalog = AssetDatabase.LoadAssetAtPath<TCatalog>(catalogPath);
                if (catalog == null) continue;

                var serialized = new SerializedObject(catalog);
                SerializedProperty entries = serialized.FindProperty(entriesField);
                if (entries == null || !entries.isArray) continue;

                for (int i = 0; i < entries.arraySize; i++)
                {
                    SerializedProperty element = entries.GetArrayElementAtIndex(i);
                    SerializedProperty refProp = element.FindPropertyRelative(referenceField);
                    SerializedProperty guidProp = refProp?.FindPropertyRelative("m_AssetGUID");
                    string assetGuid = guidProp?.stringValue;
                    if (!string.IsNullOrEmpty(assetGuid))
                        results.Add(assetGuid);
                }
            }
        }

        private static int ConfigureSampleScenes(string sampleRoot)
        {
            string menuScenePath = $"{sampleRoot}/Game/Scenes/MenuScene.unity";
            string gameScenePath = $"{sampleRoot}/Game/Scenes/GameScene.unity";

            var sampleScenes = new List<string>();
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(menuScenePath) != null)
                sampleScenes.Add(menuScenePath);
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(gameScenePath) != null)
                sampleScenes.Add(gameScenePath);

            // Sync SceneCatalog paths to imported sample scenes
            string[] catalogGuids = AssetDatabase.FindAssets("t:SceneCatalog", new[] { sampleRoot });
            foreach (string catalogGuid in catalogGuids)
            {
                string catalogPath = AssetDatabase.GUIDToAssetPath(catalogGuid);
                var catalog = AssetDatabase.LoadAssetAtPath<SceneCatalog>(catalogPath);
                if (catalog == null) continue;

                var serialized = new SerializedObject(catalog);
                SerializedProperty entries = serialized.FindProperty("entries");
                if (entries != null && entries.isArray)
                {
                    for (int i = 0; i < entries.arraySize; i++)
                    {
                        SerializedProperty element = entries.GetArrayElementAtIndex(i);
                        string id = element.FindPropertyRelative("id")?.FindPropertyRelative("value")?.stringValue;
                        SerializedProperty pathProp = element.FindPropertyRelative("scene")?.FindPropertyRelative("path");
                        if (pathProp == null) continue;

                        if (string.Equals(id, "MenuScene", StringComparison.Ordinal) && sampleScenes.Contains(menuScenePath))
                            pathProp.stringValue = menuScenePath;
                        else if (string.Equals(id, "GameScene", StringComparison.Ordinal) && sampleScenes.Contains(gameScenePath))
                            pathProp.stringValue = gameScenePath;
                    }

                    serialized.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(catalog);
                }
            }

            // Ensure MenuScene & GameScene are enabled in EditorBuildSettings (MenuScene first)
            var buildScenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            foreach (string scenePath in sampleScenes)
            {
                buildScenes.RemoveAll(s => string.Equals(s.path, scenePath, StringComparison.OrdinalIgnoreCase));
            }

            int insertIndex = 0;
            foreach (string scenePath in sampleScenes)
            {
                buildScenes.Insert(insertIndex++, new EditorBuildSettingsScene(scenePath, true));
            }

            EditorBuildSettings.scenes = buildScenes.ToArray();
            return sampleScenes.Count;
        }

        private static int AssignDefaultTmpFontIfMissing(string sampleRoot)
        {
            TMP_FontAsset defaultFont = TMP_Settings.defaultFontAsset;
            if (defaultFont == null) return 0;

            int updated = 0;
            string[] prefabGuids = AssetDatabase.FindAssets("t:Prefab", new[] { sampleRoot });
            foreach (string guid in prefabGuids)
            {
                string prefabPath = AssetDatabase.GUIDToAssetPath(guid);
                GameObject contents = PrefabUtility.LoadPrefabContents(prefabPath);
                try
                {
                    bool dirty = false;
                    foreach (TMP_Text text in contents.GetComponentsInChildren<TMP_Text>(true))
                    {
                        if (text.font != null) continue;
                        text.font = defaultFont;
                        text.fontSharedMaterial = defaultFont.material;
                        dirty = true;
                        updated++;
                    }

                    if (dirty)
                        PrefabUtility.SaveAsPrefabAsset(contents, prefabPath);
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(contents);
                }
            }

            return updated;
        }
    }
}
