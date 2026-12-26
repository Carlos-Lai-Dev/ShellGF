using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;

namespace ShellGF.Runtime.Core
{
    /// <summary>
    /// 管理一次框架会话；先注册被依赖的模块，再注册使用这些模块的服务。
    /// 仅限 Unity 主线程调用。关闭或启动失败后，需要新建 Host 才能重新启动。
    /// 模块的生命周期回调不能反过来等待所属 Host 的启动或关闭，避免循环等待。
    /// </summary>
    public sealed class FrameworkHost
    {
        private readonly List<IFrameworkModule> modules = new List<IFrameworkModule>();
        private readonly List<IFrameworkUpdateModule> updateModules = new List<IFrameworkUpdateModule>();
        // 启动后不再注册模块，因此活动模块始终是注册列表中的前 N 个。
        private int activeModuleCount;
        private AsyncLazy startup;
        private AsyncLazy shutdown;

        public FrameworkState State { get; private set; } = FrameworkState.Created;
        public int ModuleCount => modules.Count;
        public int ActiveModuleCount => activeModuleCount;

        public void Register(IFrameworkModule module)
        {
            if (module == null) throw new ArgumentNullException(nameof(module));
            if (State != FrameworkState.Created)
                throw new InvalidOperationException("模块必须在框架启动前注册。");

            foreach (var existing in modules)
            {
                if (ReferenceEquals(existing, module))
                    throw new InvalidOperationException("同一个模块实例不能重复注册。");
            }

            modules.Add(module);
            if (module is IFrameworkUpdateModule updatable) updateModules.Add(updatable);
        }

        /// <summary>
        /// 启动中或运行中重复调用时，共享首次启动的结果。
        /// 启动不提供取消参数；启动和其他模块操作结束后再关闭框架。
        /// </summary>
        public UniTask StartAsync()
        {
            if (State == FrameworkState.Starting || State == FrameworkState.Running)
                return startup.Task;
            if (State != FrameworkState.Created)
                throw new InvalidOperationException("当前 Host 无法重新启动，请创建新的 FrameworkHost。");

            State = FrameworkState.Starting;
            startup = new AsyncLazy(RunStartupAsync);
            return startup.Task;
        }

        private async UniTask RunStartupAsync()
        {
            foreach (var module in modules)
            {
                if (State != FrameworkState.Starting) return;
                // 初始化失败后，显式关闭仍会清理这个模块已创建的资源。
                activeModuleCount++;
                await module.InitializeAsync();
                if (State != FrameworkState.Starting) return;
            }
            if (State == FrameworkState.Starting) State = FrameworkState.Running;
        }

        /// <summary>由 Mono 入口每帧调用；所有模块初始化完成后，按注册顺序分发。</summary>
        public void Update(float deltaTime, float unscaledDeltaTime)
        {
            foreach (var module in updateModules)
            {
                // 更新回调可能发起正常关闭，本帧剩余模块不再更新。
                if (State != FrameworkState.Running) break;
                module.OnUpdate(deltaTime, unscaledDeltaTime);
            }
        }
        
        /// <summary>
        /// 按注册的相反顺序清理模块；调用前需结束启动和其他模块操作。
        /// 重复调用共享同一个结果；模块错误直接交给调用方。
        /// </summary>
        public UniTask ShutdownAsync()
        {
            if (shutdown != null) return shutdown.Task;

            State = FrameworkState.Stopping;
            shutdown = new AsyncLazy(RunShutdownAsync);
            return shutdown.Task;
        }

        private async UniTask RunShutdownAsync()
        {
            List<Exception> errors = null;
            try
            {
                while (activeModuleCount > 0)
                {
                    var module = modules[--activeModuleCount];
                    try
                    {
                        await module.ShutdownAsync();
                    }
                    catch (Exception error)
                    {
                        errors ??= new List<Exception>();
                        errors.Add(error);
                    }
                }
            }
            finally
            {
                State = FrameworkState.Stopped;
            }
            if (errors != null)
            {
                if (errors.Count == 1) throw errors[0];
                throw new AggregateException("框架关闭期间有多个模块发生异常。", errors);
            }
        }
    }
}
