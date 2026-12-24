using System;
using Cysharp.Threading.Tasks;
using ShellGF.Runtime.Bootstrap;
using ShellGF.Runtime.Core;

namespace ShellGF.Tests.Support
{
    /// <summary>测试入口完整启动流程，不创建业务 UI 或读取游戏资产。</summary>
    public sealed class BootstrapTestEntry : GameBootstrap
    {
        public IFrameworkModule Module;
        public Func<UniTask> PrepareGame;
        public int PreparationCount { get; private set; }

        protected override void Awake() { }
        public void InitializeEntry() => base.Awake();
        protected override void ConfigureModules(FrameworkHost host) => host.Register(Module);

        protected override UniTask OnStartedAsync()
        {
            PreparationCount++;
            return PrepareGame();
        }
    }
}
