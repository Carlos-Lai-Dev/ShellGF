using System;
using UnityEngine;

namespace ShellGF.Runtime.Resources
{
    /// <summary>
    /// 一次资源加载或实例化的所有权。用完后 Dispose，也可由 ResourceModule 关闭时兜底释放。
    /// Dispose 只释放一次；释放后禁止再访问 Value。不要对 Value 直接调用 Addressables.Release 或 Destroy。
    /// </summary>
    public sealed class ResourceHandle<T> : IDisposable where T : UnityEngine.Object
    {
        private T value;
        private Action release;

        public bool IsReleased => release == null;

        public T Value
        {
            get
            {
                if (IsReleased) throw new ObjectDisposedException(nameof(ResourceHandle<T>), "资源句柄已经释放。");
                return value;
            }
        }

        public ResourceHandle(T value, Action release)
        {
            this.value = value;
            this.release = release ?? throw new ArgumentNullException(nameof(release));
        }

        /// <summary>在 Unity 主线程释放当前所有权；重复调用不会再次减少引用计数。</summary>
        public void Dispose()
        {
            if (IsReleased) return;
            var action = release;
            release = null;
            value = null;
            action();
        }
    }
}
