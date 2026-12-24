using System;
using System.Reflection;
using NUnit.Framework;
using ShellGF.Editor.Catalogs;
using ShellGF.Runtime.Audio;
using ShellGF.Runtime.Pooling;
using ShellGF.Runtime.Scenes;
using ShellGF.Runtime.Settings;
using ShellGF.Runtime.UI;
using UnityEditor;
using UnityEngine;

namespace ShellGF.Tests.EditMode
{
    public sealed class ResourceCatalogInspectorTests
    {
        [TestCase(typeof(AudioCatalog))]
        [TestCase(typeof(UICatalog))]
        [TestCase(typeof(PoolCatalog))]
        [TestCase(typeof(SceneCatalog))]
        public void DuplicateIdsProduceErrorsAndClearAfterCorrection(Type catalogType)
        {
            Check(catalogType, inspector =>
            {
                var entries = inspector.serializedObject.FindProperty("entries");
                entries.arraySize = 2;
                entries.GetArrayElementAtIndex(0).FindPropertyRelative("id").intValue = 1;
                entries.GetArrayElementAtIndex(1).FindPropertyRelative("id").intValue = 1;
                inspector.serializedObject.ApplyModifiedPropertiesWithoutUndo();
                StringAssert.Contains("重复", Messages(inspector)[0]);
                entries.GetArrayElementAtIndex(1).FindPropertyRelative("id").intValue = 2;
                inspector.serializedObject.ApplyModifiedPropertiesWithoutUndo();
                Assert.IsEmpty(Messages(inspector)[0]);
            });
        }

        [TestCase(typeof(AudioCatalog), "clip.m_AssetGUID")]
        [TestCase(typeof(SceneCatalog), "scene.path")]
        public void NoneWithResourceWarnsWithoutChangingMapping(Type catalogType, string resourcePath)
        {
            Check(catalogType, inspector =>
            {
                var entries = inspector.serializedObject.FindProperty("entries");
                entries.arraySize = 1;
                var entry = entries.GetArrayElementAtIndex(0);
                entry.FindPropertyRelative("id").intValue = 0;
                entry.FindPropertyRelative(resourcePath).stringValue = "test-resource";
                inspector.serializedObject.ApplyModifiedPropertiesWithoutUndo();
                var messages = Messages(inspector);
                Assert.IsEmpty(messages[0]);
                StringAssert.Contains("None", messages[1]);
                Assert.AreEqual(0, entry.FindPropertyRelative("id").intValue);
                entry.FindPropertyRelative(resourcePath).stringValue = string.Empty;
                inspector.serializedObject.ApplyModifiedPropertiesWithoutUndo();
                Assert.IsEmpty(Messages(inspector)[1]);
            });
        }

        [Test]
        public void DisplayDefaultResolutionIsValidButCannotBeMappedTwice()
        {
            Check(typeof(DisplayCatalog), inspector =>
            {
                var entries = inspector.serializedObject.FindProperty("resolutions");
                entries.arraySize = 2;
                for (int i = 0; i < entries.arraySize; i++)
                {
                    var entry = entries.GetArrayElementAtIndex(i);
                    entry.FindPropertyRelative("id").intValue = i;
                    entry.FindPropertyRelative("size").vector2IntValue = new Vector2Int(1920, 1080);
                }
                inspector.serializedObject.ApplyModifiedPropertiesWithoutUndo();
                var messages = Messages(inspector);
                Assert.IsEmpty(messages[0]);
                Assert.IsEmpty(messages[1]);

                entries.GetArrayElementAtIndex(1).FindPropertyRelative("id").intValue = 0;
                inspector.serializedObject.ApplyModifiedPropertiesWithoutUndo();
                StringAssert.Contains("重复", Messages(inspector)[0]);

                entries.GetArrayElementAtIndex(1).FindPropertyRelative("id").intValue = 1;
                inspector.serializedObject.ApplyModifiedPropertiesWithoutUndo();
                Assert.IsEmpty(Messages(inspector)[0]);
            });
        }

        [TestCase(0, 1080)]
        [TestCase(1920, 0)]
        [TestCase(-1, 1080)]
        public void DisplayResolutionRequiresPositiveWidthAndHeight(int width, int height)
        {
            Check(typeof(DisplayCatalog), inspector =>
            {
                var entries = inspector.serializedObject.FindProperty("resolutions");
                entries.arraySize = 1;
                var entry = entries.GetArrayElementAtIndex(0);
                entry.FindPropertyRelative("id").intValue = 0;
                entry.FindPropertyRelative("size").vector2IntValue = new Vector2Int(width, height);
                inspector.serializedObject.ApplyModifiedPropertiesWithoutUndo();
                StringAssert.Contains("宽高必须大于 0", Messages(inspector)[0]);

                entry.FindPropertyRelative("size").vector2IntValue = new Vector2Int(1920, 1080);
                inspector.serializedObject.ApplyModifiedPropertiesWithoutUndo();
                Assert.IsEmpty(Messages(inspector)[0]);
            });
        }

        private static string[] Messages(ResourceCatalogInspector inspector)
        {
            object[] arguments = { null, null };
            typeof(ResourceCatalogInspector).GetMethod("ValidateMappings", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(inspector, arguments);
            return new[] { (string)arguments[0], (string)arguments[1] };
        }

        private static void Check(Type catalogType, Action<ResourceCatalogInspector> check)
        {
            string folder = "Assets/ShellGFCatalogTest_" + Guid.NewGuid().ToString("N");
            AssetDatabase.CreateFolder("Assets", System.IO.Path.GetFileName(folder));
            ResourceCatalogInspector inspector = null;
            string guid = null;
            try
            {
                var catalog = ScriptableObject.CreateInstance(catalogType);
                string path = folder + "/Catalog.asset";
                AssetDatabase.CreateAsset(catalog, path);
                guid = AssetDatabase.AssetPathToGUID(path);
                inspector = (ResourceCatalogInspector)UnityEditor.Editor.CreateEditor(catalog);
                check(inspector);
            }
            finally
            {
                if (inspector != null) UnityEngine.Object.DestroyImmediate(inspector);
                if (guid != null) SessionState.EraseString("ShellGF.CatalogInspector.State." + guid);
                AssetDatabase.DeleteAsset(folder);
            }
        }
    }
}
