using System;
using Cysharp.Threading.Tasks;
using ShellGF.Runtime.Core;
using UnityEngine;

namespace ShellGF.Runtime.Bootstrap
{
    /// <summary>启动入口：按子节点顺序登记 Mono 模块组件，统一初始化、更新和关闭。</summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("ShellGF/Game Bootstrap")]
    public class GameBootstrap : MonoBehaviour
    {
        private static GameBootstrap owner;
        private AsyncLazy startup;

        [SerializeField, Tooltip("进入运行模式后自动初始化已注册的模块。")]
        private bool startAutomatically = true;
        [SerializeField, Tooltip("切换场景时保留启动物体；启用时必须挂在根物体上。")]
        private bool persistAcrossScenes = true;

        public FrameworkHost Host { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            owner = null;
        }

        protected virtual void Awake()
        {
            if (owner != null && owner != this)
            {
                Debug.LogWarning("[ShellGF] 已存在框架启动入口，将禁用并销毁当前重复的启动物体。", this);
                gameObject.SetActive(false);
                Destroy(gameObject);
                return;
            }

            if (persistAcrossScenes && transform.parent != null)
            {
                Debug.LogError("[ShellGF] 启用跨场景保留时，GameBootstrap 必须挂在根物体上。", this);
                enabled = false;
                return;
            }

            owner = this;
            Host = new FrameworkHost();
            ConfigureModules(Host);
            if (persistAcrossScenes) DontDestroyOnLoad(gameObject);
        }

        protected virtual void Start()
        {
            if (startAutomatically && Host != null)
                StartFrameworkAsync().Forget();
        }

        protected virtual void Update() => Host?.Update(Time.deltaTime, Time.unscaledDeltaTime);
        
        /// <summary>重复调用共享完整启动结果，模块就绪后的游戏准备也只执行一次。</summary>
        public UniTask StartFrameworkAsync()
        {
            if (Host == null) throw new InvalidOperationException("框架宿主尚未初始化。");
            var modulesReady = Host.StartAsync();
            if (startup == null) startup = new AsyncLazy(() => CompleteStartupAsync(modulesReady));
            return startup.Task;
        }

        private async UniTask CompleteStartupAsync(UniTask modulesReady)
        {
            await modulesReady;
            await OnStartedAsync();
            Debug.Log("[ShellGF] 框架已就绪，已注册模块数：" + Host.ModuleCount.ToString() + "。", this);
        }
        
        protected virtual void ConfigureModules(FrameworkHost host)
        {
            foreach (var component in GetComponentsInChildren<FrameworkModuleComponent>())
                if (component.enabled) component.Register(host);
        }

        /// <summary>模块就绪后由游戏入口准备初始场景与界面。</summary>
        protected virtual UniTask OnStartedAsync() => UniTask.CompletedTask;

        protected virtual void OnDestroy()
        {
            if (owner != this) return;
            owner = null;
            // Unity 不会等待异步 OnDestroy；正常退出流程应主动等待关闭方法完成。
            ShutdownFrameworkAsync().Forget();
        }

        /// <summary>正常结束当前会话或退出游戏前，应等待此方法完成清理。</summary>
        public UniTask ShutdownFrameworkAsync()
        {
            return Host == null ? UniTask.CompletedTask : Host.ShutdownAsync();
        }
        
    }
}
