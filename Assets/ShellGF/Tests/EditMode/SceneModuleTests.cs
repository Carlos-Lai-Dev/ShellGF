using System;
using NUnit.Framework;
using ShellGF.Runtime.Resources;
using ShellGF.Runtime.Scenes;
using UnityEditor;
using UnityEngine;

namespace ShellGF.Tests.EditMode
{
    public sealed class SceneModuleTests
    {
        private ResourceModule resources;
        private SceneCatalog catalog;
        private SceneModule scenes;

        [SetUp]
        public void SetUp()
        {
            resources = new ResourceModule();
            catalog = ScriptableObject.CreateInstance<SceneCatalog>();
            catalog.hideFlags = HideFlags.HideAndDontSave;
            scenes = new SceneModule(resources, catalog);
        }

        [TearDown]
        public void TearDown()
        {
            try
            {
                scenes?.ShutdownAsync().GetAwaiter().GetResult();
                resources?.ShutdownAsync().GetAwaiter().GetResult();
            }
            finally
            {
                if (catalog != null) UnityEngine.Object.DestroyImmediate(catalog);
            }
        }

        [Test]
        public void ConstructorRejectsNullDependencies()
        {
            Assert.Throws<ArgumentNullException>(() => new SceneModule(null, catalog));
            Assert.Throws<ArgumentNullException>(() => new SceneModule(resources, null));
        }

        [Test]
        public void LifecycleGuardsInitializeSwitchAndShutdown()
        {
            Assert.Throws<InvalidOperationException>(() => scenes.SwitchAsync(SceneId.MenuScene));

            scenes.InitializeAsync().GetAwaiter().GetResult();
            Assert.IsTrue(scenes.IsInitialized);
            Assert.IsNotNull(scenes.CurrentResources);
            Assert.IsFalse(scenes.CurrentResources.IsDisposed);

            var scope = scenes.CurrentResources;
            scenes.ShutdownAsync().GetAwaiter().GetResult();
            Assert.IsFalse(scenes.IsInitialized);
            Assert.IsTrue(scope.IsDisposed);
            Assert.IsNull(scenes.CurrentResources);

            Assert.Throws<InvalidOperationException>(() => scenes.InitializeAsync());
            Assert.Throws<InvalidOperationException>(() => scenes.SwitchAsync(SceneId.MenuScene));
        }

        [Test]
        public void SwitchRejectsUnregisteredAndUnavailableScene()
        {
            scenes.InitializeAsync().GetAwaiter().GetResult();
            Assert.Throws<ArgumentOutOfRangeException>(() => scenes.SwitchAsync(SceneId.MenuScene));

            var serialized = new SerializedObject(catalog);
            var entries = serialized.FindProperty("entries");
            entries.arraySize = 1;
            var entry = entries.GetArrayElementAtIndex(0);
            entry.FindPropertyRelative("id").intValue = (int)SceneId.MenuScene;
            entry.FindPropertyRelative("scene.path").stringValue = "Assets/ShellGF/NonExistentTestScene.unity";
            serialized.ApplyModifiedPropertiesWithoutUndo();

            Assert.Throws<ArgumentException>(() => scenes.SwitchAsync(SceneId.MenuScene));
        }
    }
}
