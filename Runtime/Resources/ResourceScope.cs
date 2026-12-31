using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace ShellGF.Runtime.Resources
{
    /// <summary>
    /// 一组具有相同使用期限的资源。加载结果自动登记，Dispose 时取消等待并统一归还句柄。
    /// 使用方取得的是资源本身，不需要逐个保存、释放句柄。所有 API 仅限 Unity 主线程。
    /// </summary>
    public sealed class ResourceScope : IDisposable
    {
        private readonly IResourceLoader resources;
        private readonly List<IDisposable> owned = new List<IDisposable>();
        private readonly CancellationTokenSource lifetime = new CancellationTokenSource();

        public bool IsDisposed { get; private set; }
        public int ActiveHandleCount => owned.Count;

        public ResourceScope(IResourceLoader resources)
        {
            this.resources = resources ?? throw new ArgumentNullException(nameof(resources));
        }

        public async UniTask<T> LoadAsync<T>(string address)
            where T : UnityEngine.Object
        {
            EnsureOpen();
            var handle = await resources.LoadHandleAsync<T>(address, lifetime.Token);
            return Keep(handle);
        }

        public async UniTask<GameObject> InstantiateAsync(string address, Transform parent = null)
        {
            EnsureOpen();
            var handle = await resources.InstantiateHandleAsync(address, parent, lifetime.Token);
            return Keep(handle);
        }

        private T Keep<T>(ResourceHandle<T> handle) where T : UnityEngine.Object
        {
            // 资源返回时集合可能刚好已关闭，晚到的结果也不能交给使用方。
            if (IsDisposed)
            {
                handle.Dispose();
                throw new OperationCanceledException();
            }
            owned.Add(handle);
            return handle.Value;
        }

        public void Dispose()
        {
            if (IsDisposed) return;
            IsDisposed = true;
            // 关闭界面时取消未完成加载，并归还已经取得的资源。
            try { lifetime.Cancel(); }
            finally
            {
                for (int i = owned.Count - 1; i >= 0; i--) owned[i].Dispose();
                owned.Clear();
                lifetime.Dispose();
            }
        }

        private void EnsureOpen()
        {
            if (IsDisposed) throw new ObjectDisposedException(nameof(ResourceScope), "资源集合已经关闭。");
        }

    }
}
