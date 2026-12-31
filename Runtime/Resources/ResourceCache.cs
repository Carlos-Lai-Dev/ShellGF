using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ShellGF.Runtime.Resources
{
    /// <summary>同一生命周期中的自动资源缓存；加载共享结果，实例化分别登记到资源集合。</summary>
    internal sealed class ResourceCache : IDisposable
    {
        private readonly ResourceScope scope;
        private readonly Dictionary<(string Address, Type Type), AsyncLazy<Object>> assets =
            new Dictionary<(string Address, Type Type), AsyncLazy<Object>>();

        internal ResourceCache(IResourceLoader resources) => scope = new ResourceScope(resources);

        internal async UniTask<T> LoadAsync<T>(string address) where T : Object
        {
            var key = (address, typeof(T));
            if (!assets.TryGetValue(key, out var request))
            {
                request = new AsyncLazy<Object>(() => LoadAssetAsync<T>(address));
                assets.Add(key, request);
            }
            return (T)await request.Task;
        }

        private async UniTask<Object> LoadAssetAsync<T>(string address) where T : Object
        {
            bool loaded = false;
            try
            {
                var asset = await scope.LoadAsync<T>(address);
                loaded = true;
                return asset;
            }
            finally
            {
                // 失败请求不作为缓存保留，下次调用可以重新加载。
                if (!loaded) assets.Remove((address, typeof(T)));
            }
        }

        internal UniTask<GameObject> InstantiateAsync(string address, Transform parent)
            => scope.InstantiateAsync(address, parent);

        public void Dispose()
        {
            assets.Clear();
            scope.Dispose();
        }
    }
}
