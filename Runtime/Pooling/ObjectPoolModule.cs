using System;
using System.Collections.Generic;
using System.Linq;
using Cysharp.Threading.Tasks;
using ShellGF.Runtime.Core;
using ShellGF.Runtime.Resources;
using UnityEngine;

namespace ShellGF.Runtime.Pooling
{
    /// <summary>
    /// 按枚举复用预制体实例；每个池持有一份预制体句柄，全部实例销毁后才释放资源。
    /// 仅限 Unity 主线程；正常使用通过 Return 归还，不直接 Destroy 池对象。
    /// </summary>
    public sealed class ObjectPoolModule : IFrameworkModule
    {
        private readonly IResourceLoader resources;
        private readonly PoolRoot rootPrefab;
        private readonly PoolCatalog catalog;
        private readonly Transform parent;
        private readonly Dictionary<PoolKey, ObjectPool> pools = new Dictionary<PoolKey, ObjectPool>();
        private readonly Dictionary<GameObject, PoolInstance> instances = new Dictionary<GameObject, PoolInstance>();
        private PoolRoot root;
        private int sceneVersion;
        private int spawnedCount;
        private AsyncLazy sceneRelease;
        private AsyncLazy shutdown;

        public bool IsInitialized { get; private set; }
        public int PoolCount => pools.Count;
        public int SpawnedCount => spawnedCount;
        public int IdleCount
        {
            get
            {
                int total = 0;
                foreach (var pool in pools.Values) total += pool.Idle.Count;
                return total;
            }
        }
        private bool CanSpawn => IsInitialized && sceneRelease == null && shutdown == null;

        public ObjectPoolModule(IResourceLoader resources, PoolRoot rootPrefab, PoolCatalog catalog, Transform parent = null)
        {
            this.resources = resources ?? throw new ArgumentNullException(nameof(resources));
            this.rootPrefab = rootPrefab;
            this.catalog = catalog;
            this.parent = parent;
        }

        public async UniTask InitializeAsync()
        {
            if (shutdown != null) throw new InvalidOperationException("对象池模块已关闭，请创建新的实例。");
            if (IsInitialized) return;
            root = UnityEngine.Object.Instantiate(rootPrefab, parent, false);
            root.name = rootPrefab.name;
            if (parent == null && Application.isPlaying) UnityEngine.Object.DontDestroyOnLoad(root.gameObject);
            var prewarmTasks = new List<UniTask>();
            foreach (var entry in catalog.Entries)
                if (entry.PrewarmCount > 0) prewarmTasks.Add(GetPool(entry.Id).Loading.Task);
            if (prewarmTasks.Count > 0) await UniTask.WhenAll(prewarmTasks);
            IsInitialized = true;
        }

        /// <summary>提前加载预制体，按 SO 数量准备闲置实例；重复请求共享加载和预热结果。</summary>
        public async UniTask PreloadAsync(PoolKey id)
        {
            if (!CanSpawn) return;
            var pool = GetPool(id);
            if (pool.Release == null) await pool.Loading.Task;
        }

        /// <summary>按需加载后取出；等待期间转场或池被释放时返回 null，不在新场景补出旧对象。</summary>
        public async UniTask<GameObject> SpawnAsync(PoolKey id, Transform parent = null)
        {
            if (!CanSpawn) return null;
            int version = sceneVersion;
            bool hasParent = parent != null;
            var pool = GetPool(id);
            if (pool.Release != null) return null;
            await pool.Loading.Task;
            if (!CanSpawn || version != sceneVersion || pool.Release != null || hasParent && parent == null) return null;
            return Spawn(pool, parent);
        }

        /// <summary>从已准备好的池立即取出；无闲置对象时同步实例化已加载的预制体。</summary>
        public GameObject Spawn(PoolKey id, Transform parent = null)
        {
            if (!CanSpawn) return null;
            if (!pools.TryGetValue(id, out var pool) || pool.Prefab == null)
                throw new InvalidOperationException($"对象池 {id} 尚未准备，请先 PreloadAsync 或使用 SpawnAsync。");
            return pool.Release == null ? Spawn(pool, parent) : null;
        }

        private GameObject Spawn(ObjectPool pool, Transform parent)
        {
            PoolInstance item = null;
            while (pool.Idle.Count > 0)
            {
                item = pool.Idle.Pop();
                if (item.Object != null) break;
                DestroyInstance(item);
                item = null;
            }
            if (item == null) item = CreateInstance(pool);
            var target = item.Object.transform;
            var template = pool.Prefab.Value.transform;
            var desiredParent = parent != null ? parent : root.transform;
            if (target.parent != desiredParent) target.SetParent(desiredParent, false);
            target.localPosition = template.localPosition;
            target.localRotation = template.localRotation;
            target.localScale = template.localScale;
            item.Spawned = true;
            spawnedCount++;
            if (!item.Object.activeSelf) item.Object.SetActive(true);
            var callbacks = item.Callbacks;
            for (int i = 0; i < callbacks.Length; i++)
                if (callbacks[i] is MonoBehaviour behaviour && behaviour != null) callbacks[i].OnSpawned();
            return item.Object;
        }

        /// <summary>归还本模块取出的对象；重复归还或其他来源对象返回 false，超出闲置上限时销毁。</summary>
        public bool Return(GameObject instance)
        {
            if (ReferenceEquals(instance, null) || !instances.TryGetValue(instance, out var item) || !item.Spawned) return false;
            item.Spawned = false;
            spawnedCount--;
            try
            {
                var callbacks = item.Callbacks;
                for (int i = 0; i < callbacks.Length; i++)
                    if (callbacks[i] is MonoBehaviour behaviour && behaviour != null) callbacks[i].OnReturned();
            }
            finally
            {
                if (item.Object != null && item.Object.activeSelf) item.Object.SetActive(false);
                if (item.Object == null || item.Pool.Release != null || item.Pool.Idle.Count >= item.Pool.Entry.MaxIdleCount)
                    DestroyInstance(item);
                else
                {
                    if (item.Object.transform.parent != root.IdleRoot)
                        item.Object.transform.SetParent(root.IdleRoot, false);
                    item.Pool.Idle.Push(item);
                }
            }
            return true;
        }

        private ObjectPool GetPool(PoolKey id)
        {
            if (pools.TryGetValue(id, out var pool)) return pool;
            pool = new ObjectPool(catalog.GetEntry(id));
            pool.Loading = new AsyncLazy(() => LoadPoolAsync(pool));
            pools.Add(id, pool);
            return pool;
        }

        private async UniTask LoadPoolAsync(ObjectPool pool)
        {
            try
            {
                pool.Prefab = await resources.LoadHandleAsync<GameObject>(pool.Entry.Key);
                if (pool.Release != null) return;
                for (int i = 0; i < pool.Entry.PrewarmCount; i++) pool.Idle.Push(CreateInstance(pool));
            }
            finally
            {
                // 未取得句柄的失败请求不留在缓存，下次可重新准备此池。
                if (pool.Prefab == null && pools.TryGetValue(pool.Entry.Id, out var current) && ReferenceEquals(current, pool))
                    pools.Remove(pool.Entry.Id);
            }
        }

        private PoolInstance CreateInstance(ObjectPool pool)
        {
            // 闲置父节点在预制体中未激活，先完成记录，再由 Spawn 激活。
            var instance = UnityEngine.Object.Instantiate(pool.Prefab.Value, root.IdleRoot, false);
            instance.SetActive(false);
            var item = new PoolInstance(instance, pool);
            pool.Instances.Add(item);
            instances.Add(instance, item);
            return item;
        }

        private void DestroyInstance(PoolInstance item)
        {
            if (!item.Pool.Instances.Remove(item)) return;
            if (item.Spawned)
            {
                item.Spawned = false;
                spawnedCount--;
            }
            instances.Remove(item.Object);
            if (item.Object != null && item.Object.activeSelf) item.Object.SetActive(false);
            DestroyObject(item.Object);
        }

        /// <summary>清空一个池，包含已取出的对象；等待加载及实例销毁后归还预制体句柄。</summary>
        public UniTask ReleaseAsync(PoolKey id)
        {
            if (!pools.TryGetValue(id, out var pool)) return UniTask.CompletedTask;
            if (pool.Release == null) pool.Release = new AsyncLazy(() => ReleasePoolAsync(pool));
            return pool.Release.Task;
        }

        private async UniTask ReleasePoolAsync(ObjectPool pool)
        {
            try { await pool.Loading.Task; }
            finally
            {
                bool hadInstances = pool.Instances.Count > 0;
                foreach (var item in pool.Instances.ToArray()) DestroyInstance(item);
                pool.Idle.Clear();
                // Destroy 在帧末执行；所有克隆真正销毁后才归还它们依赖的预制体资源。
                if (hadInstances && Application.isPlaying) await UniTask.NextFrame();
                pool.Prefab?.Dispose();
                if (pools.TryGetValue(pool.Entry.Id, out var current) && ReferenceEquals(current, pool)) pools.Remove(pool.Entry.Id);
            }
        }

        /// <summary>转场时归还常驻池的在用对象，并彻底释放随场景池；重复请求共享清理。</summary>
        public UniTask ReleaseSceneResourcesAsync()
        {
            if (sceneRelease != null) return sceneRelease.Task;
            if (!IsInitialized) return UniTask.CompletedTask;
            sceneRelease = new AsyncLazy(ReleaseSceneResourcesCoreAsync);
            return sceneRelease.Task;
        }

        private async UniTask ReleaseSceneResourcesCoreAsync()
        {
            sceneVersion++;
            try
            {
                var snapshot = pools.Values.ToArray();
                // 先移走常驻池对象，避免它们仍挂在随后要销毁的场景池对象下。
                foreach (var pool in snapshot)
                    if (pool.Entry.Lifetime == ResourceLifetime.Persistent)
                        foreach (var item in pool.Instances.ToArray())
                            if (item.Spawned) Return(item.Object);
                await UniTask.WhenAll(snapshot.Where(pool => pool.Entry.Lifetime == ResourceLifetime.Scene)
                    .Select(pool => ReleaseAsync(pool.Entry.Id)));
            }
            finally { sceneRelease = null; }
        }

        public UniTask ShutdownAsync()
        {
            if (shutdown == null) shutdown = new AsyncLazy(ShutdownCoreAsync);
            return shutdown.Task;
        }

        private async UniTask ShutdownCoreAsync()
        {
            IsInitialized = false;
            try
            {
                await UniTask.WhenAll(pools.Keys.ToArray().Select(ReleaseAsync));
            }
            finally
            {
                DestroyObject(root != null ? root.gameObject : null);
                root = null;
            }
        }

        private static void DestroyObject(UnityEngine.Object value)
        {
            if (value == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(value);
            else UnityEngine.Object.DestroyImmediate(value);
        }

        private sealed class ObjectPool
        {
            public readonly PoolEntry Entry;
            public readonly Stack<PoolInstance> Idle = new Stack<PoolInstance>();
            public readonly HashSet<PoolInstance> Instances = new HashSet<PoolInstance>();
            public AsyncLazy Loading;
            public AsyncLazy Release;
            public ResourceHandle<GameObject> Prefab;

            public ObjectPool(PoolEntry entry) => Entry = entry;
        }

        private sealed class PoolInstance
        {
            public readonly GameObject Object;
            public readonly ObjectPool Pool;
            public readonly IPoolable[] Callbacks;
            public bool Spawned;

            public PoolInstance(GameObject instance, ObjectPool pool)
            {
                Object = instance;
                Pool = pool;
                Callbacks = instance.GetComponentsInChildren<IPoolable>(true);
            }
        }
    }
}
