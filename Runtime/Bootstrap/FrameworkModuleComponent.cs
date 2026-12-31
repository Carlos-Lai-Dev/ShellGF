using ShellGF.Runtime.Core;
using UnityEngine;

namespace ShellGF.Runtime.Bootstrap
{
    /// <summary>模块的 Mono 配置入口；由启动入口登记，不自行执行 Unity 生命周期。</summary>
    [DisallowMultipleComponent]
    public abstract class FrameworkModuleComponent : MonoBehaviour
    {
        internal void Register(FrameworkHost host) => host.Register(CreateModule());

        protected abstract IFrameworkModule CreateModule();
    }
}
