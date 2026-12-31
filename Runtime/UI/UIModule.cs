using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using ShellGF.Runtime.Core;
using ShellGF.Runtime.Resources;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

namespace ShellGF.Runtime.UI
{
    /// <summary>
    /// 通过 UICatalog 登记的枚举管理固定单实例界面；实际加载和释放交给 ResourceModule。
    /// 每个界面持有一个 ResourceScope；关闭通过 CanvasGroup 隐藏并缓存，Release 或模块关闭时统一释放。
    /// 同一枚举重复打开共享首个请求；加载期间关闭由资源集合取消。所有 API 限 Unity 主线程。
    /// </summary>
    public sealed class UIModule : IFrameworkModule
    {
        private readonly IResourceLoader resources;
        private readonly UIRoot rootPrefab;
        private readonly UICatalog catalog;
        private readonly Transform parent;
        private readonly EventSystem eventSystemPrefab;
        private readonly Dictionary<UIKey, UIRuntimeEntry> entries = new Dictionary<UIKey, UIRuntimeEntry>();
        private readonly List<UIRuntimeEntry> windowStack = new List<UIRuntimeEntry>();
        private int windowVersion;
        private UIRoot root;
        private bool stopped;
        private bool closingAll;
        private bool eventSystemRefreshPending;
        private int pending;
        private int inputLockCount;
        private bool baseInputEnabled = true;

        public bool IsInitialized { get; private set; }
        /// <summary>批量关闭或释放前通知关联功能结束当前场景中的请求。</summary>
        public event Action ClosingAll;
        /// <summary>正在加载、可见或正在播放退场动画的界面总数，不包含隐藏缓存。</summary>
        public int PanelCount => CountPanels(false);
        /// <summary>已加载但通过 CanvasGroup 隐藏的界面数。</summary>
        public int CachedPanelCount => CountPanels(true);
        public int PendingOpenCount => pending;
        public int WindowCount => windowStack.Count;
        public UIKey CurrentWindow => windowStack.Count > 0 ? windowStack[windowStack.Count - 1].Config.Id : UIKey.None;
        public Canvas Canvas => root != null ? root.Canvas : null;
        /// <summary>控制整个 UI 根节点的控件交互；场景遮罩负责阻挡射线，支持引用计数锁防止并发覆盖。</summary>
        public bool InputEnabled
        {
            get => root != null && root.InputGroup != null && root.InputGroup.interactable;
            set
            {
                if (!IsInitialized) throw new InvalidOperationException("UI 模块尚未初始化或已经关闭。");
                baseInputEnabled = value;
                ApplyInputEnabled();
            }
        }
        /// <summary>当前生效的引用计数输入锁层数。</summary>
        public int InputLockCount => inputLockCount;

        /// <summary>压入一层 UI 输入锁（与 PopInputLock 成对使用，避免并发过渡互相覆盖 InputEnabled）。</summary>
        public void PushInputLock()
        {
            if (!IsInitialized) throw new InvalidOperationException("UI 模块尚未初始化或已经关闭。");
            inputLockCount++;
            ApplyInputEnabled();
        }

        /// <summary>弹出一层 UI 输入锁；模块已关闭时安全忽略，防止异步 finally 抛异常。</summary>
        public void PopInputLock()
        {
            if (inputLockCount > 0) inputLockCount--;
            if (!IsInitialized) return;
            ApplyInputEnabled();
        }

        private void ApplyInputEnabled()
        {
            if (root == null || root.InputGroup == null) return;
            bool enabled = baseInputEnabled && inputLockCount == 0;
            root.InputGroup.interactable = enabled;
            if (!enabled && EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        }
        public EventSystem InputEventSystem { get; private set; }
        public bool OwnsEventSystem { get; private set; }

        /// <param name="rootPrefab">UI 根预制体，提供画布与层级节点。</param>
        /// <param name="eventSystemPrefab">场景没有可用 EventSystem 时实例化的预制体；输入组件由预制体配置。</param>
        public UIModule(IResourceLoader resources, UIRoot rootPrefab, UICatalog catalog, Transform parent = null, EventSystem eventSystemPrefab = null)
        {
            this.resources = resources ?? throw new ArgumentNullException(nameof(resources));
            this.rootPrefab = rootPrefab;
            this.catalog = catalog;
            this.parent = parent;
            this.eventSystemPrefab = eventSystemPrefab;
        }

        /// <summary>可在入口 Awake 提前创建基础画布与黑幕，遮住启动加载过程。</summary>
        public void CreateRoot()
        {
            if (root != null) return;
            root = UnityEngine.Object.Instantiate(rootPrefab, parent, false);
            root.name = rootPrefab.name;
            if (parent == null && Application.isPlaying) UnityEngine.Object.DontDestroyOnLoad(root.gameObject);
            root.gameObject.SetActive(true);
        }

        public UniTask FadeOutAsync() => root.FadeOutAsync();
        public UniTask FadeInAsync() => root.FadeInAsync();
        /// <summary>加载失败等流程中立即解除黑幕，避免继续阻挡输入。</summary>
        public void ClearFade()
        {
            if (root != null) root.ClearFade();
        }

        public UniTask InitializeAsync()
        {
            if (stopped) throw new InvalidOperationException("UI 模块已关闭，请创建新的实例。");
            if (IsInitialized) return UniTask.CompletedTask;
            if (!resources.IsInitialized) throw new InvalidOperationException("请先初始化资源模块，再初始化 UI 模块。");
            CreateRoot();
            RefreshEventSystem();
            IsInitialized = true;
            SceneManager.sceneLoaded += OnSceneLoaded;
            SceneManager.sceneUnloaded += OnSceneUnloaded;
            return UniTask.CompletedTask;
        }

        private static EventSystem FindEventSystem(EventSystem excluded = null)
        {
            if (EventSystem.current != null && EventSystem.current != excluded && EventSystem.current.isActiveAndEnabled) return EventSystem.current;
            foreach (var events in UnityEngine.Object.FindObjectsOfType<EventSystem>())
                if (events != excluded && events.isActiveAndEnabled) return events;
            return null;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode) => ScheduleEventSystemRefresh();
        private void OnSceneUnloaded(Scene scene) => ScheduleEventSystemRefresh();

        private void ScheduleEventSystemRefresh()
        {
            if (!IsInitialized || eventSystemRefreshPending) return;
            eventSystemRefreshPending = true;
            RefreshEventSystemAfterSceneChangeAsync().Forget();
        }

        private async UniTask RefreshEventSystemAfterSceneChangeAsync()
        {
            // 合并同次切换的卸载/加载通知，等新场景的 EventSystem 启用后再决定是否补建。
            await UniTask.Yield();
            if (IsInitialized && root != null) RefreshEventSystem();
            eventSystemRefreshPending = false;
        }

        private void RefreshEventSystem()
        {
            // 优先使用场景提供的输入系统；新场景有自己的实例时，只回收模块创建的备用实例。
            var existing = FindEventSystem(OwnsEventSystem ? InputEventSystem : null);
            if (existing != null)
            {
                var owned = OwnsEventSystem ? InputEventSystem : null;
                InputEventSystem = existing;
                OwnsEventSystem = false;
                if (owned != null)
                {
                    owned.gameObject.SetActive(false);
                    DestroyObject(owned.gameObject);
                }
                return;
            }
            if (OwnsEventSystem && InputEventSystem != null && InputEventSystem.isActiveAndEnabled) return;
            if (OwnsEventSystem && InputEventSystem != null) DestroyObject(InputEventSystem.gameObject);
            if (eventSystemPrefab == null)
            {
                InputEventSystem = null;
                OwnsEventSystem = false;
                return;
            }
            InputEventSystem = UnityEngine.Object.Instantiate(eventSystemPrefab, root.transform, false);
            OwnsEventSystem = true;
            InputEventSystem.gameObject.SetActive(true);
        }

        /// <summary>供普通按钮回调直接调用；无需等待时由模块内部接管异步任务。</summary>
        public void Open(UIKey id) => OpenAsync(id).Forget();

        /// <summary>按标识打开固定界面；预制体引用和层级统一取自 UICatalog。</summary>
        public UniTask<UIPanel> OpenAsync(UIKey id)
        {
            EnsureReady();
            if (entries.TryGetValue(id, out var existing))
            {
                if (existing.NotifyingClose) throw new InvalidOperationException("不能在当前界面的关闭通知中重新打开它。");
                if (existing.Loading) return existing.Opening.Task;
                if (existing.Panel != null && existing.Panel.IsClosing)
                    return ReopenAfterCloseAsync(existing);
                return UniTask.FromResult(ShowPanel(existing));
            }
            var config = catalog.GetEntry(id);
            var entry = new UIRuntimeEntry(config, new ResourceScope(resources));
            entries.Add(id, entry);
            pending++;
            entry.Opening = new AsyncLazy<UIPanel>(() => OpenCoreAsync(entry));
            return entry.Opening.Task;
        }

        /// <summary>泛型只负责取得具体面板组件；加载、缓存和重新打开均走上面的统一流程。</summary>
        public UniTask<T> OpenAsync<T>(UIKey id) where T : UIPanel
            => CastAsync<T>(OpenAsync(id));

        private UIPanel ShowPanel(UIRuntimeEntry entry)
        {
            var panel = entry.Panel;
            if (panel == null) throw new InvalidOperationException("界面实例被外部销毁，请通过 Release 释放界面。");
            if (entry.Config.Layer == UILayer.Window) ActivateWindow(entry);
            panel.transform.SetAsLastSibling();
            if (panel.IsOpening && panel.CloseRequested) panel.CancelPendingClose();
            if (!panel.IsOpen) panel.NotifyOpened();
            if (entry.Releasing || !panel.IsOpen) throw new OperationCanceledException();
            return panel;
        }

        private void ActivateWindow(UIRuntimeEntry entry)
        {
            int index = windowStack.IndexOf(entry);
            if (index >= 0 && index == windowStack.Count - 1) return;
            windowVersion++;
            if (index >= 0)
            {
                // 重开栈中的旧窗口时收起它上面的窗口，不重复压入同一实例。
                for (int i = windowStack.Count - 1; i > index; i--) HideEntry(windowStack[i], restoreWindow: false);
                windowStack.RemoveRange(index + 1, windowStack.Count - index - 1);
            }
            else
            {
                if (windowStack.Count > 0) HideEntry(windowStack[windowStack.Count - 1], restoreWindow: false);
                windowStack.Add(entry);
            }
        }

        private void RemoveWindow(UIRuntimeEntry entry)
        {
            int index = windowStack.IndexOf(entry);
            if (index < 0) return;
            bool wasTop = index == windowStack.Count - 1;
            windowStack.RemoveAt(index);
            int version = ++windowVersion;
            if (closingAll) return;
            // 玩家关闭父窗口时，尚未显示的子窗口也不再交付。
            foreach (var pendingWindow in new List<UIRuntimeEntry>(entries.Values))
                if (pendingWindow.Loading && pendingWindow.Config.Layer == UILayer.Window) ReleaseEntry(pendingWindow);
            if (wasTop && windowStack.Count > 0) RestoreWindowAsync(entry, version).Forget();
        }

        private async UniTask RestoreWindowAsync(UIRuntimeEntry closed, int version)
        {
            // 包含入场中排队的关闭请求；仅在窗口真正隐藏或释放后恢复上一层。
            await UniTask.WaitUntil(() => !IsInitialized || closingAll || version != windowVersion || closed.Panel == null ||
                !closed.Panel.IsOpen && !closed.Panel.IsClosing);
            if (!IsInitialized || closingAll || version != windowVersion || windowStack.Count == 0) return;
            await OpenAsync(windowStack[windowStack.Count - 1].Config.Id);
        }

        private async UniTask<UIPanel> ReopenAfterCloseAsync(UIRuntimeEntry entry)
        {
            await entry.Panel.WaitForCloseAsync();
            if (!IsInitialized || closingAll || entry.Releasing ||
                !entries.TryGetValue(entry.Config.Id, out var current) || !ReferenceEquals(current, entry))
                throw new OperationCanceledException();
            return await OpenAsync(entry.Config.Id);
        }

        private async UniTask<UIPanel> OpenCoreAsync(UIRuntimeEntry entry)
        {
            try
            {
                // 复用预制体中的非激活加载节点，绑定上下文后再移到正式层并激活。
                var instance = await entry.Scope.InstantiateAsync(entry.Config.Key, root.LoadingRoot);
                if (entry.Releasing) throw new OperationCanceledException();
                var panel = instance.GetComponent<UIPanel>();
                if (panel == null)
                    throw new InvalidOperationException($"界面 {entry.Config.Id} 的根物体必须有 UIPanel 派生组件。");
                instance.SetActive(false);
                entry.Panel = panel;
                panel.Bind(entry.Scope, root, restore => HideEntry(entry, restore));
                var layer = entry.Config.Layer switch
                {
                    UILayer.Window => root.WindowLayer,
                    UILayer.Popup => root.PopupLayer,
                    _ => root.PanelLayer
                };
                instance.transform.SetParent(layer, false);
                ShowPanel(entry);
                entry.Loading = false;
                return panel;
            }
            finally
            {
                // 加载中关闭或未交付的界面都由自己的资源集合归还。
                try { if (entry.Loading) ReleaseEntry(entry); }
                finally { pending--; }
            }
        }

        /// <summary>隐藏已打开的界面；加载中则取消并释放。没有对应记录时返回 false。</summary>
        public bool Close(UIKey id)
        {
            if (!entries.TryGetValue(id, out var entry) || (!entry.Loading &&
                (entry.Panel == null || !entry.Panel.IsOpen && !windowStack.Contains(entry) || entry.Panel.CloseRequested))) return false;
            HideEntry(entry);
            return true;
        }

        /// <summary>释放界面及其资源。没有对应记录时返回 false。</summary>
        public bool Release(UIKey id)
        {
            if (!entries.TryGetValue(id, out var entry)) return false;
            ReleaseEntry(entry);
            return true;
        }

        /// <summary>查询当前可见界面；没有记录、正在关闭或类型不符时返回 false。</summary>
        public bool TryGet<T>(UIKey id, out T panel) where T : UIPanel
        {
            panel = entries.TryGetValue(id, out var entry) && !entry.Releasing && entry.Panel != null && entry.Panel.IsOpen
                ? entry.Panel as T : null;
            return panel != null;
        }

        /// <summary>隐藏全部已加载界面，取消仍在加载的界面；保留隐藏缓存。</summary>
        public void CloseAll() => CloseAllCore(false);

        /// <summary>释放全部界面和隐藏缓存，取消仍在加载的请求。</summary>
        public void ReleaseAll() => CloseAllCore(true);

        /// <summary>释放随场景缓存的界面，包括隐藏缓存和未完成的加载；保留常驻项。</summary>
        public void ReleaseSceneResources() => CloseAllCore(release: true, sceneOnly: true);

        /// <summary>先取消提示，再淡出；黑幕显示后统一关闭常驻界面、释放场景界面并清空导航。</summary>
        public async UniTask PrepareForSceneChangeAsync()
        {
            bool wasClosingAll = closingAll;
            closingAll = true;
            windowVersion++;
            try
            {
                if (!wasClosingAll) ClosingAll?.Invoke();
                await FadeOutAsync();
                // 等黑幕实际显示后再集中清理，避免释放开销停在旧画面上。
                await UniTask.NextFrame();
                CloseAllCore(release: true, sceneOnly: true, closePersistent: true);
            }
            finally { closingAll = wasClosingAll; }
        }

        private void CloseAllCore(bool release, bool sceneOnly = false, bool closePersistent = false)
        {
            if (closingAll && !release) return;
            bool wasClosingAll = closingAll;
            closingAll = true;
            if (!sceneOnly || closePersistent) { windowStack.Clear(); windowVersion++; }
            try
            {
                if (!wasClosingAll) ClosingAll?.Invoke();
                var snapshot = new List<UIRuntimeEntry>(entries.Values);
                for (int i = snapshot.Count - 1; i >= 0; i--)
                {
                    if (sceneOnly && snapshot[i].Config.Lifetime != ResourceLifetime.Scene)
                    {
                        if (closePersistent) HideEntry(snapshot[i]);
                        continue;
                    }
                    if (release) ReleaseEntry(snapshot[i]);
                    else HideEntry(snapshot[i]);
                }
            }
            finally { closingAll = wasClosingAll; }
        }

        private void HideEntry(UIRuntimeEntry entry, bool restoreWindow = true)
        {
            if (entry.Releasing || entry.NotifyingClose) return;
            // 尚未完成第一次打开时没有可复用的完成状态，取消它并清理晚到的资源。
            if (entry.Loading || entry.Panel == null) { ReleaseEntry(entry); return; }
            entry.NotifyingClose = true;
            try { entry.Panel.NotifyClosed(restoreWindow); }
            finally { entry.NotifyingClose = false; }
            if (restoreWindow) RemoveWindow(entry);
        }

        private void ReleaseEntry(UIRuntimeEntry entry)
        {
            if (entry.Releasing) return;
            entry.Releasing = true;
            if (entries.TryGetValue(entry.Config.Id, out var current) && ReferenceEquals(current, entry)) entries.Remove(entry.Config.Id);
            try { if (entry.Panel != null) entry.Panel.NotifyReleased(); }
            finally { entry.Scope.Dispose(); }
            RemoveWindow(entry);
        }

        public UniTask ShutdownAsync()
        {
            if (stopped) return UniTask.CompletedTask;
            stopped = true;
            IsInitialized = false;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneUnloaded -= OnSceneUnloaded;
            ReleaseAll();
            ClosingAll = null;
            inputLockCount = 0;
            baseInputEnabled = true;
            if (root != null) DestroyObject(root.gameObject);
            root = null;
            InputEventSystem = null;
            OwnsEventSystem = false;
            return UniTask.CompletedTask;
        }

        private static async UniTask<T> CastAsync<T>(UniTask<UIPanel> task) where T : UIPanel => (T)await task;

        private int CountPanels(bool cached)
        {
            int count = 0;
            foreach (var entry in entries.Values)
            {
                bool hidden = !entry.Loading && entry.Panel != null && !entry.Panel.IsOpen && !entry.Panel.IsClosing;
                if (hidden == cached) count++;
            }
            return count;
        }

        private void EnsureReady()
        {
            if (!IsInitialized || closingAll) throw new InvalidOperationException("UI 模块尚未就绪或正在关闭。");
            if (InputEventSystem == null || !InputEventSystem.isActiveAndEnabled) RefreshEventSystem();
        }


        private static void DestroyObject(UnityEngine.Object value)
        {
            if (value == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(value);
            else UnityEngine.Object.DestroyImmediate(value);
        }

        private sealed class UIRuntimeEntry
        {
            public readonly UIEntry Config;
            public readonly ResourceScope Scope;
            public AsyncLazy<UIPanel> Opening;
            public UIPanel Panel;
            public bool Releasing;
            public bool Loading = true;
            public bool NotifyingClose;

            public UIRuntimeEntry(UIEntry config, ResourceScope scope)
            {
                Config = config;
                Scope = scope;
            }
        }
    }
}
