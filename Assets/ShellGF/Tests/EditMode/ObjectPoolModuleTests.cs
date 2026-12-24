using System;
using System.Reflection;
using System.Threading.Tasks;
using NUnit.Framework;
using ShellGF.Runtime.Pooling;
using ShellGF.Runtime.Resources;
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
    public sealed class ObjectPoolModuleTests
    {
        private const PoolId ScenePool = (PoolId)1;
        private const PoolId PersistentPool = (PoolId)2;
        private ResourceModule resources;
        private ObjectPoolModule poolModule;
        private PoolCatalog catalog;
        private GameObject prefab;
        private ResourceLocationMap locator;
        private PoolTestResourceProvider provider;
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

            resources = new ResourceModule();
            await resources.InitializeAsync();

            preview = EditorSceneManager.NewPreviewScene();
            holder = EditorUtility.CreateGameObjectWithHideFlags("Pool tests", HideFlags.HideAndDontSave);
            SceneManager.MoveGameObjectToScene(holder, preview);

            prefab = EditorUtility.CreateGameObjectWithHideFlags("PoolTestPrefab", HideFlags.HideAndDontSave);
            SceneManager.MoveGameObjectToScene(prefab, preview);
            prefab.SetActive(false);
            prefab.transform.localPosition = new Vector3(1f, 2f, 3f);
            prefab.transform.localScale = new Vector3(2f, 2f, 2f);
            prefab.AddComponent<PoolTestCallback>();

            string prefix = "pool-tests/" + Guid.NewGuid().ToString("N");
            string sceneKey = Guid.NewGuid().ToString("N");
            string persistentKey = Guid.NewGuid().ToString("N");
            provider = new PoolTestResourceProvider(prefix, prefab);
            Addressables.ResourceManager.ResourceProviders.Add(provider);
            locator = new ResourceLocationMap(prefix, 2);
            locator.Add(sceneKey, new ResourceLocationBase(sceneKey, "scene", provider.ProviderId, typeof(GameObject)));
            locator.Add(persistentKey, new ResourceLocationBase(persistentKey, "persistent", provider.ProviderId, typeof(GameObject)));
            Addressables.AddResourceLocator(locator);

            catalog = ScriptableObject.CreateInstance<PoolCatalog>();
            catalog.hideFlags = HideFlags.HideAndDontSave;
            var serialized = new SerializedObject(catalog);
            var entries = serialized.FindProperty("entries");
            entries.arraySize = 2;
            SetEntry(entries.GetArrayElementAtIndex(0), ScenePool, sceneKey, prewarm: 1, maxIdle: 1, ResourceLifetime.Scene);
            SetEntry(entries.GetArrayElementAtIndex(1), PersistentPool, persistentKey, prewarm: 0, maxIdle: 2, ResourceLifetime.Persistent);
            serialized.ApplyModifiedPropertiesWithoutUndo();

            var rootPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ShellGF/Prefabs/Pooling/PoolRoot.prefab").GetComponent<PoolRoot>();
            poolModule = new ObjectPoolModule(resources, rootPrefab, catalog, holder.transform);
            await poolModule.InitializeAsync();
        }

        [TearDown]
        public async Task TearDown()
        {
            try
            {
                if (poolModule != null) await poolModule.ShutdownAsync();
                if (resources != null) await resources.ShutdownAsync();
            }
            finally
            {
                if (locator != null) Addressables.RemoveResourceLocator(locator);
                if (provider != null) Addressables.ResourceManager.ResourceProviders.Remove(provider);
                if (pump != null) EditorApplication.update -= pump;
                if (catalog != null) UnityEngine.Object.DestroyImmediate(catalog);
                if (prefab != null) UnityEngine.Object.DestroyImmediate(prefab);
                if (holder != null) UnityEngine.Object.DestroyImmediate(holder);
                if (preview.IsValid()) EditorSceneManager.ClosePreviewScene(preview);
            }
        }

        [Test]
        public async Task SpawnReturnPoseResetCallbacksAndSceneReleaseWork()
        {
            Assert.AreEqual(1, poolModule.IdleCount);
            Assert.Throws<InvalidOperationException>(() => poolModule.Spawn(PersistentPool));

            var first = poolModule.Spawn(ScenePool);
            var callback = first.GetComponent<PoolTestCallback>();
            Assert.AreEqual(1, callback.SpawnedCount);
            Assert.AreEqual(new Vector3(1f, 2f, 3f), first.transform.localPosition);
            first.transform.localPosition = Vector3.zero;
            first.transform.localScale = Vector3.one;

            Assert.IsTrue(poolModule.Return(first));
            Assert.IsFalse(poolModule.Return(first));
            Assert.AreEqual(1, callback.ReturnedCount);
            Assert.AreEqual(1, poolModule.IdleCount);

            var reused = poolModule.Spawn(ScenePool);
            Assert.AreSame(first, reused);
            Assert.AreEqual(2, callback.SpawnedCount);
            Assert.AreEqual(new Vector3(1f, 2f, 3f), reused.transform.localPosition);
            Assert.AreEqual(new Vector3(2f, 2f, 2f), reused.transform.localScale);

            var persistent = await poolModule.SpawnAsync(PersistentPool);
            Assert.IsNotNull(persistent);
            Assert.AreEqual(2, poolModule.SpawnedCount);

            await poolModule.ReleaseSceneResourcesAsync();
            // 随场景池被释放，常驻池在用对象被回收进闲置缓存。
            Assert.AreEqual(1, poolModule.PoolCount);
            Assert.AreEqual(0, poolModule.SpawnedCount);
            Assert.AreEqual(1, poolModule.IdleCount);
        }

        private static void SetEntry(SerializedProperty entry, PoolId id, string key, int prewarm, int maxIdle, ResourceLifetime lifetime)
        {
            entry.FindPropertyRelative("id").intValue = (int)id;
            entry.FindPropertyRelative("prefab.m_AssetGUID").stringValue = key;
            entry.FindPropertyRelative("prewarmCount").intValue = prewarm;
            entry.FindPropertyRelative("maxIdleCount").intValue = maxIdle;
            entry.FindPropertyRelative("lifetime").intValue = (int)lifetime;
        }

        private sealed class PoolTestCallback : MonoBehaviour, IPoolable
        {
            public int SpawnedCount { get; private set; }
            public int ReturnedCount { get; private set; }
            public void OnSpawned() => SpawnedCount++;
            public void OnReturned() => ReturnedCount++;
        }

        private sealed class PoolTestResourceProvider : ResourceProviderBase
        {
            private readonly string id;
            private readonly GameObject prefab;
            public override string ProviderId => id;

            public PoolTestResourceProvider(string id, GameObject prefab)
            {
                this.id = id;
                this.prefab = prefab;
            }

            public override Type GetDefaultType(IResourceLocation location) => typeof(GameObject);
            public override void Provide(ProvideHandle handle) => handle.Complete(prefab, true, null);
        }
    }
}
