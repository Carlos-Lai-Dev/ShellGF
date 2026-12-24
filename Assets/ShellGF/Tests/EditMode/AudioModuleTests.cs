using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using NUnit.Framework;
using ShellGF.Runtime.Audio;
using ShellGF.Runtime.Resources;
using ShellGF.Runtime.Settings;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.AddressableAssets.ResourceLocators;
using UnityEngine.ResourceManagement;
using UnityEngine.ResourceManagement.ResourceLocations;
using UnityEngine.ResourceManagement.ResourceProviders;
using UnityEngine.SceneManagement;

namespace ShellGF.Tests.EditMode
{
    public sealed class AudioModuleTests
    {
        private string directory;
        private ResourceModule resources;
        private SettingsModule settings;
        private AudioModule audio;
        private AudioCatalog catalog;
        private AudioClip persistentClip;
        private AudioClip sceneClip;
        private ResourceLocationMap locator;
        private AudioTestResourceProvider provider;
        private Scene preview;
        private GameObject holder;
        private EditorApplication.CallbackFunction pump;

        [SetUp]
        public async Task SetUp()
        {
            var update = typeof(ResourceManager).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic);
            var wait = typeof(ResourceManager).Assembly.GetType("UnityEngine.ResourceManagement.Util.DelayedActionManager", true)
                .GetMethod("Wait", BindingFlags.Static | BindingFlags.Public);
            pump = () =>
            {
                wait.Invoke(null, new object[] { 0f, 0f });
                update.Invoke(Addressables.ResourceManager, new object[] { 0.016f });
            };
            EditorApplication.update += pump;

            directory = Path.Combine(Application.dataPath, "..", "Temp", "ShellGF.AudioTests", Guid.NewGuid().ToString("N"));
            settings = new SettingsModule(Path.Combine(directory, "settings.json"));
            await settings.InitializeAsync();
            resources = new ResourceModule();
            await resources.InitializeAsync();

            preview = EditorSceneManager.NewPreviewScene();
            holder = EditorUtility.CreateGameObjectWithHideFlags("Audio tests", HideFlags.HideAndDontSave);
            SceneManager.MoveGameObjectToScene(holder, preview);

            persistentClip = AudioClip.Create("PersistentTestClip", 4410, 1, 44100, false);
            sceneClip = AudioClip.Create("SceneTestClip", 4410, 1, 44100, false);

            string prefix = "audio-tests/" + Guid.NewGuid().ToString("N");
            string persistentKey = Guid.NewGuid().ToString("N");
            string sceneKey = Guid.NewGuid().ToString("N");
            provider = new AudioTestResourceProvider(prefix, persistentClip, sceneClip);
            Addressables.ResourceManager.ResourceProviders.Add(provider);
            locator = new ResourceLocationMap(prefix, 2);
            locator.Add(persistentKey, new ResourceLocationBase(persistentKey, "persistent", provider.ProviderId, typeof(AudioClip)));
            locator.Add(sceneKey, new ResourceLocationBase(sceneKey, "scene", provider.ProviderId, typeof(AudioClip)));
            Addressables.AddResourceLocator(locator);

            catalog = ScriptableObject.CreateInstance<AudioCatalog>();
            catalog.hideFlags = HideFlags.HideAndDontSave;
            var serialized = new SerializedObject(catalog);
            var entries = serialized.FindProperty("entries");
            entries.arraySize = 2;
            SetEntry(entries.GetArrayElementAtIndex(0), AudioId.ButtonClick, persistentKey, false, ResourceLifetime.Persistent);
            SetEntry(entries.GetArrayElementAtIndex(1), AudioId.GameMusic, sceneKey, false, ResourceLifetime.Scene);
            serialized.ApplyModifiedPropertiesWithoutUndo();

            var rootPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ShellGF/Prefabs/Audio/AudioRoot.prefab").GetComponent<AudioRoot>();
            audio = new AudioModule(resources, settings, rootPrefab, catalog, holder.transform);
            await audio.InitializeAsync();
        }

        [TearDown]
        public async Task TearDown()
        {
            try
            {
                if (audio != null) await audio.ShutdownAsync();
                if (resources != null) await resources.ShutdownAsync();
                if (settings != null) await settings.ShutdownAsync();
            }
            finally
            {
                if (locator != null) Addressables.RemoveResourceLocator(locator);
                if (provider != null) Addressables.ResourceManager.ResourceProviders.Remove(provider);
                if (pump != null) EditorApplication.update -= pump;
                if (catalog != null) UnityEngine.Object.DestroyImmediate(catalog);
                if (persistentClip != null) UnityEngine.Object.DestroyImmediate(persistentClip);
                if (sceneClip != null) UnityEngine.Object.DestroyImmediate(sceneClip);
                if (holder != null) UnityEngine.Object.DestroyImmediate(holder);
                if (preview.IsValid()) EditorSceneManager.ClosePreviewScene(preview);
                if (!string.IsNullOrEmpty(directory) && Directory.Exists(directory))
                    Directory.Delete(directory, true);
            }
        }

        [Test]
        public async Task PreloadSyncErrorSceneReleaseAndShutdownGuardWork()
        {
            Assert.AreEqual(2, audio.PooledSourceCount);
            Assert.Throws<InvalidOperationException>(() => audio.PlaySound(AudioId.ButtonClick));
            Assert.Throws<InvalidOperationException>(() => audio.PlayMusic(AudioId.GameMusic));

            await audio.PreloadAsync(AudioId.ButtonClick);
            await audio.PreloadAsync(AudioId.GameMusic);
            Assert.IsTrue(audio.IsPreloaded(AudioId.ButtonClick));
            Assert.IsTrue(audio.IsPreloaded(AudioId.GameMusic));

            await audio.ReleaseSceneResourcesAsync();
            Assert.IsTrue(audio.IsPreloaded(AudioId.ButtonClick));
            Assert.IsFalse(audio.IsPreloaded(AudioId.GameMusic));

            await audio.ShutdownAsync();
            Assert.IsFalse(audio.IsInitialized);
            Assert.Throws<InvalidOperationException>(() => audio.InitializeAsync().GetAwaiter().GetResult());
        }

        private static void SetEntry(SerializedProperty entry, AudioId id, string key, bool preload, ResourceLifetime lifetime)
        {
            entry.FindPropertyRelative("id").intValue = (int)id;
            entry.FindPropertyRelative("clip.m_AssetGUID").stringValue = key;
            entry.FindPropertyRelative("preload").boolValue = preload;
            entry.FindPropertyRelative("lifetime").intValue = (int)lifetime;
        }

        private sealed class AudioTestResourceProvider : ResourceProviderBase
        {
            private readonly string id;
            private readonly AudioClip persistent;
            private readonly AudioClip scene;
            public override string ProviderId => id;

            public AudioTestResourceProvider(string id, AudioClip persistent, AudioClip scene)
            {
                this.id = id;
                this.persistent = persistent;
                this.scene = scene;
            }

            public override Type GetDefaultType(IResourceLocation location) => typeof(AudioClip);

            public override void Provide(ProvideHandle handle)
            {
                handle.Complete(handle.Location.InternalId == "persistent" ? persistent : scene, true, null);
            }
        }
    }
}
