using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace ShellGF.Runtime.Resources
{
    /// <summary>模块底层资源句柄加载抽象：隔离 Addressables 具体实现，便于独立测试或按需替换加载后端。</summary>
    public interface IResourceLoader
    {
        bool IsInitialized { get; }

        UniTask<ResourceHandle<T>> LoadHandleAsync<T>(string address, CancellationToken cancellationToken = default)
            where T : UnityEngine.Object;

        UniTask<ResourceHandle<GameObject>> InstantiateHandleAsync(string address, Transform parent = null,
            CancellationToken cancellationToken = default);
    }
}
