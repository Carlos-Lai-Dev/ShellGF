using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using ShellGF.Runtime.Core;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.SceneManagement;

namespace ShellGF.Runtime.Resources
{
    /// <summary>
    /// 基于 Addressables 的资源模块，仅限 Unity 主线程调用。
    /// 普通加载直接返回资源并自动缓存，随所属场景卸载或模块关闭释放。
    /// 句柄入口供其他模块维护独立所有权；取消只停止本次等待，底层加载可能继续。
    /// </summary>
    public sealed class ResourceModule : IFrameworkModule, IResourceLoader
    {
        private readonly LinkedList<IDisposable> owned = new LinkedList<IDisposable>();
        private readonly Dictionary<int, ResourceCache> sceneResources = new Dictionary<int, ResourceCache>();
        private ResourceCache persistentResources;
        private AsyncLazy initialization;
        private bool stopped;

        public bool IsInitialized { get; private set; }
        public int ActiveHandleCount => owned.Count;
        /// <summary>模块尚在等待的请求数；取消后底层操作可能仍在完成。</summary>
        public int PendingOperationCount { get; private set; }

        /// <summary>初始化 Addressables；重复调用共享首次结果。</summary>
        public UniTask InitializeAsync()
        {
            if (stopped) throw new InvalidOperationException("资源模块已关闭，请创建新的实例。");
            if (initialization != null) return initialization.Task;
            initialization = new AsyncLazy(InitializeCoreAsync);
            return initialization.Task;
        }

        private async UniTask InitializeCoreAsync()
        {
            PendingOperationCount++;
            var handle = default(AsyncOperationHandle<UnityEngine.AddressableAssets.ResourceLocators.IResourceLocator>);
            try
            {
                handle = Addressables.InitializeAsync(false);
                await handle.Task;
                if (handle.Status != AsyncOperationStatus.Succeeded)
                    throw handle.OperationException ?? new InvalidOperationException("Addressables 初始化失败。");
            }
            finally
            {
                if (handle.IsValid()) Addressables.Release(handle);
                PendingOperationCount--;
            }

            if (stopped) return;
            IsInitialized = true;
            SceneManager.sceneUnloaded += OnSceneUnloaded;
        }

        /// <summary>
        /// 自动加载并返回资源；同地址、类型和生命周期共享缓存及并发请求。
        /// 默认归属请求发起时的活动场景，场景卸载后释放；常驻资源保留到模块关闭。
        /// </summary>
        public UniTask<T> LoadAsync<T>(string address, ResourceLifetime lifetime = ResourceLifetime.Scene)
            where T : UnityEngine.Object
        {
            EnsureReady(address);
            return GetCache(lifetime).LoadAsync<T>(address);
        }

        /// <summary>从 Inspector 配置的资源引用加载，业务不需要保存或释放句柄。</summary>
        public UniTask<T> LoadAsync<T>(AssetReference reference, ResourceLifetime lifetime = ResourceLifetime.Scene)
            where T : UnityEngine.Object
        {
            if (reference == null) throw new ArgumentNullException(nameof(reference));
            return LoadAsync<T>(reference.RuntimeKey?.ToString(), lifetime);
        }

        /// <summary>
        /// 创建独立实例并自动管理释放；默认随请求发起时的活动场景释放。
        /// 常驻实例作为根对象跨场景保留，不指定父节点，模块关闭时统一销毁。
        /// </summary>
        public async UniTask<GameObject> InstantiateAsync(string address, Transform parent = null,
            ResourceLifetime lifetime = ResourceLifetime.Scene)
        {
            EnsureReady(address);
            if (lifetime == ResourceLifetime.Persistent && parent != null)
                throw new ArgumentException("常驻实例不指定父节点，由资源模块将根对象跨场景保留。", nameof(parent));
            var instance = await GetCache(lifetime).InstantiateAsync(address, parent);
            if (lifetime == ResourceLifetime.Persistent && Application.isPlaying)
                UnityEngine.Object.DontDestroyOnLoad(instance);
            return instance;
        }

        /// <summary>从预制体引用创建自动管理的实例。</summary>
        public UniTask<GameObject> InstantiateAsync(AssetReferenceGameObject reference, Transform parent = null,
            ResourceLifetime lifetime = ResourceLifetime.Scene)
        {
            if (reference == null) throw new ArgumentNullException(nameof(reference));
            return InstantiateAsync(reference.RuntimeKey?.ToString(), parent, lifetime);
        }

        private ResourceCache GetCache(ResourceLifetime lifetime)
        {
            if (lifetime == ResourceLifetime.Persistent)
                return persistentResources ??= new ResourceCache(this);
            if (lifetime != ResourceLifetime.Scene) throw new ArgumentOutOfRangeException(nameof(lifetime));
            int scene = SceneManager.GetActiveScene().handle;
            if (!sceneResources.TryGetValue(scene, out var cache))
            {
                cache = new ResourceCache(this);
                sceneResources.Add(scene, cache);
            }
            return cache;
        }

        private void OnSceneUnloaded(Scene scene)
        {
            if (!sceneResources.TryGetValue(scene.handle, out var cache)) return;
            sceneResources.Remove(scene.handle);
            cache.Dispose();
        }

        /// <summary>
        /// 模块底层入口：返回独立资源句柄，由所属模块的缓存或 ResourceScope 负责归还。
        /// 同地址多次加载返回各自独立的句柄；底层资源共享由 Addressables 管理。
        /// </summary>
        public UniTask<ResourceHandle<T>> LoadHandleAsync<T>(string address, CancellationToken cancellationToken = default)
            where T : UnityEngine.Object
        {
            return LoadCoreAsync<T>(address, () => Addressables.LoadAssetAsync<T>(address),
                handle => Addressables.Release(handle), cancellationToken);
        }

        /// <summary>
        /// 加载预制体并创建实例；Dispose 返回的句柄会销毁实例并释放其资源引用。
        /// parent 为空时创建在当前场景，非空时使用父物体的局部坐标空间。
        /// </summary>
        public UniTask<ResourceHandle<GameObject>> InstantiateHandleAsync(string address, Transform parent = null,
            CancellationToken cancellationToken = default)
        {
            // 按句柄释放实例，不依赖 GameObject 到操作句柄的全局映射。
            return LoadCoreAsync<GameObject>(address, () => Addressables.InstantiateAsync(address, parent, false, false),
                handle => Addressables.ReleaseInstance(handle), cancellationToken);
        }

        /// <summary>两种资源入口只提供开始和释放操作；等待、交付所有权、失败回收共用这一条流程。</summary>
        private async UniTask<ResourceHandle<T>> LoadCoreAsync<T>(string address,
            Func<AsyncOperationHandle<T>> start, Action<AsyncOperationHandle<T>> release,
            CancellationToken cancellationToken) where T : UnityEngine.Object
        {
            EnsureReady(address);
            cancellationToken.ThrowIfCancellationRequested();
            PendingOperationCount++;
            var handle = default(AsyncOperationHandle<T>);
            bool transferred = false;
            try
            {
                handle = start();
                try
                {
                    await handle.Task.AsUniTask().AttachExternalCancellation(cancellationToken);
                }
                finally
                {
                    // 取消回调可能来自其他线程，Addressables 资源仍在主线程归还。
                    await UniTask.SwitchToMainThread();
                }
                cancellationToken.ThrowIfCancellationRequested();
                if (stopped) throw new ObjectDisposedException(nameof(ResourceModule), "资源模块已关闭。");
                if (handle.Status != AsyncOperationStatus.Succeeded)
                    throw handle.OperationException ?? new InvalidOperationException("Addressables 资源操作失败。");
                var result = Track(handle.Result, () => { if (handle.IsValid()) release(handle); });
                transferred = true;
                return result;
            }
            finally
            {
                // 成功交付的资源由句柄负责释放；失败或使用方取消时由当前请求回收。
                try { if (!transferred && handle.IsValid()) release(handle); }
                finally { PendingOperationCount--; }
            }
        }

        /// <summary>加载结束后调用，释放已有句柄；重复关闭安全，模块实例不再复用。</summary>
        public UniTask ShutdownAsync()
        {
            if (stopped) return UniTask.CompletedTask;
            stopped = true;
            IsInitialized = false;
            SceneManager.sceneUnloaded -= OnSceneUnloaded;
            foreach (var cache in sceneResources.Values) cache.Dispose();
            sceneResources.Clear();
            persistentResources?.Dispose();
            persistentResources = null;
            while (owned.Last != null) owned.Last.Value.Dispose();
            return UniTask.CompletedTask;
        }

        private ResourceHandle<T> Track<T>(T value, Action release) where T : UnityEngine.Object
        {
            LinkedListNode<IDisposable> node = null;
            var result = new ResourceHandle<T>(value, () =>
            {
                owned.Remove(node);
                release();
            });
            node = owned.AddLast(result);
            return result;
        }

        private void EnsureReady(string address)
        {
            if (!IsInitialized) throw new InvalidOperationException("资源模块尚未初始化或已经关闭。");
            if (string.IsNullOrWhiteSpace(address)) throw new ArgumentException("资源地址不能为空。", nameof(address));
        }

    }
}
