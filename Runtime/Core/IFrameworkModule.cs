using Cysharp.Threading.Tasks;

namespace ShellGF.Runtime.Core
{
    /// <summary>由一个 FrameworkHost 持有的模块，生命周期方法均在 Unity 主线程调用。</summary>
    public interface IFrameworkModule
    {
        /// <summary>初始化模块；初始化和业务操作结束后再调用关闭。</summary>
        UniTask InitializeAsync();

        /// <summary>
        /// 释放模块持有的资源，包括初始化失败前已经创建的部分资源。
        /// 部分初始化后调用也必须安全，且清理应在合理时间内结束。
        /// </summary>
        UniTask ShutdownAsync();
    }
}
