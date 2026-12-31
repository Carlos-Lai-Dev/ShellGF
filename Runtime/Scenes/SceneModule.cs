using System;
using Cysharp.Threading.Tasks;
using ShellGF.Runtime.Core;
using ShellGF.Runtime.Resources;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ShellGF.Runtime.Scenes
{
    /// <summary>
    /// 直接用 Single 加载目标场景。同目标重复请求共享结果，不同目标并发请求被拒绝。
    /// 已提交的切换等待完成后再调用 Shutdown，不提供取消参数。
    /// </summary>
    public sealed class SceneModule : IFrameworkModule
    {
        private readonly IResourceLoader resources;
        private readonly SceneCatalog catalog;
        private ResourceScope currentResources;
        private AsyncLazy switching;
        private bool stopped;

        public bool IsInitialized { get; private set; }
        public bool IsSwitching => switching != null;
        public float Progress { get; private set; }
        public string TargetPath { get; private set; }
        public string CurrentScenePath => SceneManager.GetActiveScene().path;
        public SceneKey CurrentScene
        {
            get
            {
                foreach (var scene in catalog.Entries)
                    if (scene.Path == CurrentScenePath) return scene.Id;
                return SceneKey.None;
            }
        }
        /// <summary>当前场景的资源集合。提交切换时建立新集合，旧场景卸载完成后释放旧集合。</summary>
        public ResourceScope CurrentResources
        {
            get => currentResources;
        }

        public SceneModule(IResourceLoader resources, SceneCatalog catalog)
        {
            this.resources = resources ?? throw new ArgumentNullException(nameof(resources));
            this.catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        }

        public UniTask InitializeAsync()
        {
            if (stopped) throw new InvalidOperationException("场景模块已关闭，请创建新的实例。");
            if (IsInitialized) return UniTask.CompletedTask;
            currentResources = new ResourceScope(resources);
            IsInitialized = true;
            return UniTask.CompletedTask;
        }

        /// <summary>直接加载目标并卸载旧场景，保留 DontDestroyOnLoad 对象。</summary>
        public UniTask SwitchAsync(SceneKey target)
        {
            EnsureInitialized();
            var path = catalog.GetPath(target);
            if (!Application.CanStreamedLevelBeLoaded(path))
                throw new ArgumentException($"场景未加入或未启用于 Build Settings：{path}", nameof(target));
            if (switching != null)
            {
                if (TargetPath != path) throw new InvalidOperationException("已有场景正在切换，请等待当前请求完成。");
                return switching.Task;
            }
            if (CurrentScenePath == path) return UniTask.CompletedTask;
            TargetPath = path;
            Progress = 0f;
            var request = new AsyncLazy(() => SwitchCoreAsync(path));
            switching = request;
            return request.Task;
        }

        private async UniTask SwitchCoreAsync(string path)
        {
            ResourceScope previousResources = null;
            try
            {
                var operation = SceneManager.LoadSceneAsync(path, LoadSceneMode.Single);
                if (operation == null) throw new InvalidOperationException($"无法启动场景加载：{path}");
                previousResources = currentResources;
                currentResources = new ResourceScope(resources);
                while (!operation.isDone)
                {
                    Progress = Mathf.Min(0.99f, operation.progress / 0.9f);
                    await UniTask.Yield();
                }
                Progress = 1f;
            }
            finally
            {
                TargetPath = null;
                switching = null;
                // 原场景的对象不再使用资源后，才归还旧集合持有的句柄。
                previousResources?.Dispose();
            }
        }

        public UniTask ShutdownAsync()
        {
            stopped = true;
            IsInitialized = false;
            currentResources?.Dispose();
            currentResources = null;
            return UniTask.CompletedTask;
        }

        private void EnsureInitialized()
        {
            if (!IsInitialized) throw new InvalidOperationException("场景模块尚未初始化或已经关闭。");
        }
    }
}
