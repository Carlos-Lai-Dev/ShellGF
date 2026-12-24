using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using ShellGF.Runtime.Resources;
using ShellGF.Runtime.UI;
using ShellGF.Tests.Support;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.AddressableAssets.ResourceLocators;
using UnityEngine.EventSystems;
using UnityEngine.ResourceManagement;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.ResourceManagement.ResourceLocations;
using UnityEngine.ResourceManagement.ResourceProviders;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if DOTWEEN
using DG.Tweening;
#endif

namespace ShellGF.Tests.EditMode
{
    public sealed class UIModuleTests
    {
        private ResourceModule resources;
        private UIModule ui;
        private ResourceLocationMap locator;
        private UITestResourceProvider provider;
        private Scene preview;
        private GameObject holder;
        private EditorApplication.CallbackFunction pump;
        private Action<AsyncOperationHandle, Exception> previousExceptionHandler;
        private string prefix;
        private const UIId Panel = UIId.MainMenuPanel;
        private const UIId Other = UIId.SettingsWindow;
        private UIRoot testRoot;
        private UICatalog testCatalog;
        private readonly List<UICatalog> ownedCatalogs = new List<UICatalog>();
        private string panelKey, otherKey, delayedKey, invalidKey;
        private string Data => prefix + "/data";
        private string DelayedData => prefix + "/delayed-data";

        [SetUp]
        public async Task SetUp()
        {
            UITestPanel.Opened = null;
            UITestPanel.Closed = null;
            var update = typeof(ResourceManager).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic);
            var wait = typeof(ResourceManager).Assembly.GetType("UnityEngine.ResourceManagement.Util.DelayedActionManager", true)
                .GetMethod("Wait", BindingFlags.Static | BindingFlags.Public);
            pump = () =>
            {
                wait.Invoke(null, new object[] { 0.01f, 0.2f });
                update.Invoke(Addressables.ResourceManager, new object[] { 0.016f });
            };
            EditorApplication.update += pump;
            resources = new ResourceModule();
            await resources.InitializeAsync();
            previousExceptionHandler = ResourceManager.ExceptionHandler;
            ResourceManager.ExceptionHandler = (_, __) => { };
            preview = EditorSceneManager.NewPreviewScene();
            holder = EditorUtility.CreateGameObjectWithHideFlags("ShellGF UI Tests", HideFlags.HideAndDontSave, typeof(RectTransform));
            SceneManager.MoveGameObjectToScene(holder, preview);
            var prefab = EditorUtility.CreateGameObjectWithHideFlags("Test Panel", HideFlags.HideAndDontSave, typeof(RectTransform), typeof(UITestPanel));
            prefab.transform.SetParent(holder.transform, false);
            prefab.SetActive(false);
            var invalid = EditorUtility.CreateGameObjectWithHideFlags("Invalid Panel", HideFlags.HideAndDontSave, typeof(RectTransform));
            invalid.transform.SetParent(holder.transform, false);
            invalid.SetActive(false);
            prefix = "shellgf-ui-test/" + Guid.NewGuid().ToString("N");
            provider = new UITestResourceProvider(prefix, prefab, invalid);
            Addressables.ResourceManager.ResourceProviders.Add(provider);
            locator = new ResourceLocationMap(prefix, 6);
            panelKey = Guid.NewGuid().ToString("N");
            otherKey = Guid.NewGuid().ToString("N");
            delayedKey = Guid.NewGuid().ToString("N");
            invalidKey = Guid.NewGuid().ToString("N");
            AddLocation(panelKey, "panel", typeof(GameObject));
            AddLocation(otherKey, "other", typeof(GameObject));
            AddLocation(delayedKey, "delayed", typeof(GameObject));
            AddLocation(invalidKey, "invalid", typeof(GameObject));
            AddLocation(Data, "data", typeof(TextAsset));
            AddLocation(DelayedData, "delayed-data", typeof(TextAsset));
            Addressables.AddResourceLocator(locator);
            // 只改目录 SO 的临时副本，引用 GUID 指向测试 Provider，不修改项目配置。
            testRoot = UnityEngine.Object.Instantiate(LoadRootPrefab(), holder.transform, false);
            testRoot.gameObject.SetActive(false);
            var animationDefaults = new SerializedObject(testRoot);
            foreach (string field in new[] { "openingAnimation", "closingAnimation", "buttonAnimation" })
                animationDefaults.FindProperty(field).objectReferenceValue = null;
            animationDefaults.ApplyModifiedPropertiesWithoutUndo();
            testCatalog = CloneCatalog();
            ConfigureRegistration(testCatalog, Panel, panelKey);
            ConfigureRegistration(testCatalog, Other, otherKey);
            ui = new UIModule(resources, testRoot, testCatalog, holder.transform, LoadEventSystemPrefab("EventSystemLegacy"));
            await ui.InitializeAsync();
        }

        [TearDown]
        public async Task TearDown()
        {
            UITestPanel.Opened = null;
            UITestPanel.Closed = null;
            try
            {
                if (ui != null) await ui.ShutdownAsync();
                if (resources != null) await resources.ShutdownAsync();
                provider?.CompletePending();
                for (int i = 0; i < 3; i++) await Task.Yield();
            }
            finally
            {
                if (locator != null) Addressables.RemoveResourceLocator(locator);
                if (provider != null)
                {
                    Addressables.ResourceManager.ResourceProviders.Remove(provider);
                    UnityEngine.Object.DestroyImmediate(provider.Text);
                }
                foreach (var catalog in ownedCatalogs) UnityEngine.Object.DestroyImmediate(catalog);
                ownedCatalogs.Clear();
                if (holder != null) UnityEngine.Object.DestroyImmediate(holder);
                if (preview.IsValid()) EditorSceneManager.ClosePreviewScene(preview);
                ResourceManager.ExceptionHandler = previousExceptionHandler;
                if (pump != null) EditorApplication.update -= pump;
            }
        }

        [Test, Description("枚举按登记的 GUID 和层级加载；泛型与非泛型打开共享实例，关闭缓存后可复用并释放。")]
        public async Task RegisteredPanelSharesInstanceAcrossOpenOverloads()
        {
            await ui.ShutdownAsync();
            var key = Guid.NewGuid().ToString("N");
            AddLocation(key, "panel", typeof(GameObject));
            var configuredCatalog = CreateRegisteredCatalog(key);
            ui = new UIModule(resources, LoadRootPrefab(), configuredCatalog, holder.transform, LoadEventSystemPrefab("EventSystemLegacy"));
            await ui.InitializeAsync();

            var panel = await ui.OpenAsync(UIId.SettingsWindow);
            var typed = await ui.OpenAsync<UITestPanel>(UIId.SettingsWindow);
            Assert.AreSame(panel, typed);
            Assert.AreEqual("Popup", panel.transform.parent.name);
            Assert.AreEqual(1, resources.ActiveHandleCount);
            Assert.IsTrue(ui.TryGet<UITestPanel>(UIId.SettingsWindow, out var found));
            Assert.AreSame(panel, found);

            Assert.IsTrue(ui.Close(UIId.SettingsWindow));
            Assert.IsFalse(ui.TryGet<UITestPanel>(UIId.SettingsWindow, out _));
            Assert.AreSame(panel, await ui.OpenAsync(UIId.SettingsWindow));
            Assert.IsTrue(ui.Release(UIId.SettingsWindow));
            Assert.AreEqual(0, resources.ActiveHandleCount);
            Assert.AreEqual(0, ui.CachedPanelCount);
        }

        [TestCase(UILayer.Panel, "Panel")]
        [TestCase(UILayer.Window, "Window")]
        [TestCase(UILayer.Popup, "Popup")]
        [Description("按目录配置进入对应层级，只登记一个实例引用。")]
        public async Task OpensPanelOnRequestedLayer(UILayer layer, string nodeName)
        {
            ConfigureRegistration(testCatalog, Panel, panelKey, layer);
            var panel = await ui.OpenAsync<UITestPanel>(Panel);
            Assert.IsTrue(panel.IsOpen);
            Assert.AreEqual(1, panel.OpenCount);
            Assert.AreEqual(nodeName, panel.transform.parent.name);
            Assert.AreEqual(1, ui.PanelCount);
            Assert.AreEqual(0, ui.PendingOpenCount);
            Assert.AreEqual(1, resources.ActiveHandleCount);
            Assert.IsNotNull(ui.Canvas.GetComponent<GraphicRaycaster>());
            Assert.IsTrue(ui.TryGet<UITestPanel>(Panel, out var found));
            Assert.AreSame(panel, found);
        }

        [Test, Description("同地址并发打开共享一次加载与实例，打开通知只执行一次。")]
        public async Task DuplicateOpenSharesPendingRequest()
        {
            ConfigureRegistration(testCatalog, Panel, delayedKey);
            var first = ui.OpenAsync<UITestPanel>(Panel);
            var second = ui.OpenAsync<UITestPanel>(Panel);
            await WaitFor(() => provider.PendingCount == 1);
            Assert.IsFalse(ui.TryGet<UITestPanel>(Panel, out _));
            provider.CompletePending();
            var a = await first;
            var b = await second;
            Assert.AreSame(a, b);
            Assert.AreSame(a, await ui.OpenAsync<UITestPanel>(Panel));
            Assert.AreEqual(1, a.OpenCount);
            Assert.AreEqual(1, resources.ActiveHandleCount);
        }

        [Test, Description("重复打开置于同层最前，Panel、Window、Popup 按节点顺序分层。")]
        public async Task MaintainsLayerAndSiblingOrdering()
        {
            var first = await ui.OpenAsync<UITestPanel>(Panel);
            var second = await ui.OpenAsync<UITestPanel>(Other);
            Assert.Greater(second.transform.GetSiblingIndex(), first.transform.GetSiblingIndex());
            await ui.OpenAsync<UITestPanel>(Panel);
            Assert.Greater(first.transform.GetSiblingIndex(), second.transform.GetSiblingIndex());
            Assert.Less(ui.Canvas.transform.Find("Panel").GetSiblingIndex(), ui.Canvas.transform.Find("Window").GetSiblingIndex());
            Assert.Less(ui.Canvas.transform.Find("Window").GetSiblingIndex(), ui.Canvas.transform.Find("Popup").GetSiblingIndex());
            ui.Release(Other);
            ConfigureRegistration(testCatalog, Other, otherKey, UILayer.Popup);
            var popup = await ui.OpenAsync<UITestPanel>(Other);
            Assert.Greater(popup.transform.parent.GetSiblingIndex(), first.transform.parent.GetSiblingIndex());
        }

        [Test, Description("泛型和非泛型共用实例；请求错误组件类型会报错，但不重复加载或破坏已有界面。")]
        public async Task TypedOpenOnlyCastsTheSharedPanel()
        {
            var panel = await ui.OpenAsync<UITestPanel>(Panel);
            Assert.AreSame(panel, await ui.OpenAsync<UIPanel>(Panel));
            Assert.AreSame(panel, await ui.OpenAsync(Panel));
            await Expect<InvalidCastException>(async () => { await ui.OpenAsync<UIDifferentTestPanel>(Panel); });
            Assert.IsTrue(ui.TryGet<UITestPanel>(Panel, out var current));
            Assert.AreSame(panel, current);
            Assert.AreEqual(1, resources.ActiveHandleCount);
            Assert.Throws<ArgumentException>(() => ui.OpenAsync(UIId.None));
            Assert.Throws<ArgumentException>(() => ui.OpenAsync((UIId)int.MaxValue));
            // 关闭、释放和查询没有对应记录的界面是正常分支，不需要抛异常。
            Assert.IsFalse(ui.Close(UIId.None));
            Assert.IsFalse(ui.Release((UIId)int.MaxValue));
            Assert.IsFalse(ui.TryGet<UITestPanel>(UIId.None, out _));
        }

        [Test, Description("层级只从登记表读取；无效层级在初始化时被拒绝。")]
        public async Task RejectsInvalidRegisteredLayer()
        {
            await ui.ShutdownAsync();
            ConfigureRegistration(testCatalog, Panel, panelKey, (UILayer)5);
            ui = new UIModule(resources, testRoot, testCatalog, holder.transform, LoadEventSystemPrefab("EventSystemLegacy"));
            Assert.Throws<InvalidOperationException>(() => ui.InitializeAsync());
            Assert.IsFalse(ui.IsInitialized);
            Assert.IsNull(ui.Canvas);
        }

        [Test, Description("普通关闭只隐藏 CanvasGroup，保留激活状态与资源，重新打开复用同一实例。")]
        public async Task PanelCloseCachesInstanceAndReopenDoesNotToggleActivation()
        {
            var panel = await ui.OpenAsync<UITestPanel>(Panel);
            var scope = panel.Resources;
            var asset = await scope.LoadAsync<TextAsset>(Data);
            Assert.AreEqual("UI resource test", asset.text);
            Assert.AreEqual(2, scope.ActiveHandleCount);
            int enabled = panel.EnableCount;
            int disabled = panel.DisableCount;
            panel.RequestClose();
            Assert.IsTrue(panel != null);
            Assert.IsFalse(panel.IsOpen);
            Assert.IsTrue(panel.gameObject.activeInHierarchy);
            Assert.AreEqual(0f, panel.Visibility.alpha);
            Assert.IsFalse(panel.Visibility.interactable);
            Assert.IsFalse(panel.Visibility.blocksRaycasts);
            Assert.IsFalse(scope.IsDisposed);
            Assert.AreEqual(2, resources.ActiveHandleCount);
            Assert.AreEqual(0, provider.PanelReleases);
            Assert.IsFalse(ui.TryGet<UITestPanel>(Panel, out _));
            Assert.IsFalse(ui.Close(Panel));
            Assert.AreEqual(0, ui.PanelCount);
            Assert.AreEqual(1, ui.CachedPanelCount);
            var reopened = await ui.OpenAsync<UITestPanel>(Panel);
            Assert.AreSame(panel, reopened);
            Assert.AreEqual(1f, panel.Visibility.alpha);
            Assert.IsTrue(panel.Visibility.interactable);
            Assert.IsTrue(panel.Visibility.blocksRaycasts);
            Assert.AreEqual(2, panel.OpenCount);
            Assert.AreEqual(1, panel.CloseCount);
            Assert.AreEqual(enabled, panel.EnableCount);
            Assert.AreEqual(disabled, panel.DisableCount);
            Assert.AreEqual(2, scope.ActiveHandleCount);
            Assert.AreEqual(0, ui.CachedPanelCount);
        }

        [TestCase(false), TestCase(true), Description("显式释放可清理可见或隐藏界面，实例与附加资源一起归还，重复释放安全。")]
        public async Task ExplicitReleaseDestroysVisibleOrCachedPanel(bool hidden)
        {
            var panel = await ui.OpenAsync<UITestPanel>(Panel);
            var scope = panel.Resources;
            await scope.LoadAsync<TextAsset>(Data);
            if (hidden) ui.Close(Panel);
            Assert.IsTrue(ui.Release(Panel));
            Assert.IsTrue(panel == null);
            Assert.IsTrue(scope.IsDisposed);
            Assert.AreEqual(0, resources.ActiveHandleCount);
            Assert.AreEqual(1, provider.PanelReleases);
            Assert.AreEqual(1, provider.DataReleases);
            Assert.AreEqual(0, ui.CachedPanelCount);
            Assert.AreEqual(0, ui.PanelCount);
            Assert.IsFalse(ui.Release(Panel));
        }

        [Test, Description("关闭全部保留隐藏缓存，释放全部才清空所有资源。")]
        public async Task CloseAllCachesAndReleaseAllReclaimsEveryPanel()
        {
            var first = await ui.OpenAsync<UITestPanel>(Panel);
            var second = await ui.OpenAsync<UITestPanel>(Other);
            ui.Close(Panel);
            ui.CloseAll();
            ui.CloseAll();
            Assert.AreEqual(0, ui.PanelCount);
            Assert.AreEqual(2, ui.CachedPanelCount);
            Assert.AreEqual(1, first.CloseCount);
            Assert.AreEqual(1, second.CloseCount);
            Assert.AreEqual(2, resources.ActiveHandleCount);
            ui.ReleaseAll();
            ui.ReleaseAll();
            Assert.AreEqual(0, ui.CachedPanelCount);
            Assert.AreEqual(0, resources.ActiveHandleCount);
        }

        [Test, Description("转场准备只通知一次；黑幕显示后释放场景界面、关闭常驻窗口并清空导航，常驻实例与资源仍可复用。")]
        public async Task ScenePreparationNotifiesOnceAndPreservesPersistentCache()
        {
            ConfigureRegistration(testCatalog, Panel, panelKey, UILayer.Window, ResourceLifetime.Scene);
            ConfigureRegistration(testCatalog, Other, otherKey, UILayer.Window, ResourceLifetime.Persistent);
            var scenePanel = await ui.OpenAsync<UITestPanel>(Panel);
            var persistentPanel = await ui.OpenAsync<UITestPanel>(Other);
            var sceneScope = scenePanel.Resources;
            var persistentScope = persistentPanel.Resources;
            await sceneScope.LoadAsync<TextAsset>(Data);
            await persistentScope.LoadAsync<TextAsset>(Data);
            int notifications = 0;
            ui.ClosingAll += () => notifications++;
            var root = new SerializedObject(ui.Canvas.GetComponent<UIRoot>());
            root.FindProperty("fadeOutAnimation").objectReferenceValue = null;
            root.ApplyModifiedPropertiesWithoutUndo();

            var preparation = ui.PrepareForSceneChangeAsync().AsTask();
            Assert.AreEqual(1, notifications);
            Assert.IsFalse(sceneScope.IsDisposed, "清理应等待黑幕实际显示后的下一帧。");
            await WaitFor(() =>
            {
                EditorApplication.QueuePlayerLoopUpdate();
                return preparation.IsCompleted;
            });
            await preparation;

            Assert.AreEqual(1, notifications);
            Assert.IsTrue(scenePanel == null);
            Assert.IsTrue(sceneScope.IsDisposed);
            Assert.IsFalse(persistentScope.IsDisposed);
            Assert.AreEqual(1, persistentPanel.CloseCount);
            Assert.AreEqual(0, ui.PanelCount);
            Assert.AreEqual(1, ui.CachedPanelCount);
            Assert.AreEqual(0, ui.WindowCount);
            Assert.AreEqual(UIId.None, ui.CurrentWindow);
            Assert.AreEqual(2, resources.ActiveHandleCount);
            Assert.AreSame(persistentPanel, await ui.OpenAsync<UITestPanel>(Other));
        }

        [Test, Description("隐藏期间附加资源加载可以完成，重新显示时仍由原资源集合持有。")]
        public async Task HiddenPanelRetainsPendingAdditionalResource()
        {
            var panel = await ui.OpenAsync<UITestPanel>(Panel);
            var request = panel.Resources.LoadAsync<TextAsset>(DelayedData);
            await WaitFor(() => provider.PendingCount > 0);
            panel.RequestClose();
            Assert.IsFalse(panel.Resources.IsDisposed);
            provider.CompletePending();
            Assert.AreEqual("UI resource test", (await request).text);
            Assert.AreSame(panel, await ui.OpenAsync<UITestPanel>(Panel));
            Assert.AreEqual(2, panel.Resources.ActiveHandleCount);
            ui.ReleaseAll();
            Assert.AreEqual(0, resources.ActiveHandleCount);
        }

        [Test, Description("缓存界面的重新打开回调直接报告错误，资源由显式释放归还。")]
        public async Task ReopeningCallbackFailurePropagatesWithoutRecovery()
        {
            var panel = await ui.OpenAsync<UITestPanel>(Panel);
            ui.Close(Panel);
            UITestPanel.Opened = _ => throw new InvalidOperationException("预期重新打开失败");
            await Expect<InvalidOperationException>(async () => { await ui.OpenAsync<UITestPanel>(Panel); });
            Assert.IsTrue(panel != null);
            Assert.AreEqual(1, resources.ActiveHandleCount);
            ui.Release(Panel);
            Assert.AreEqual(0, resources.ActiveHandleCount);
        }

        [Test, Description("隐藏通知中不能重新打开自身，避免重入导致显示状态与操作结果矛盾。")]
        public async Task HideCallbackRejectsReopeningSamePanel()
        {
            await ui.OpenAsync<UITestPanel>(Panel);
            UITestPanel.Closed = _ => Assert.Throws<InvalidOperationException>(() => ui.OpenAsync<UITestPanel>(Panel));
            ui.Close(Panel);
            Assert.AreEqual(1, ui.CachedPanelCount);
        }

        [Test, Description("模块退出同时清理可见界面与隐藏缓存。")]
        public async Task ShutdownReleasesHiddenAndVisiblePanels()
        {
            var first = await ui.OpenAsync<UITestPanel>(Panel);
            var scope = first.Resources;
            await ui.OpenAsync<UITestPanel>(Other);
            ui.Close(Panel);
            await ui.ShutdownAsync();
            Assert.IsTrue(scope.IsDisposed);
            Assert.IsTrue(first == null);
            Assert.AreEqual(0, ui.CachedPanelCount);
            Assert.AreEqual(0, resources.ActiveHandleCount);
        }

        [Test, Description("批量隐藏通知内退出模块时，也必须释放隐藏缓存，不能被批量操作重入保护跳过。")]
        public async Task ShutdownFromHideCallbackStillReleasesAllOwnership()
        {
            await ui.OpenAsync<UITestPanel>(Panel);
            await ui.OpenAsync<UITestPanel>(Other);
            Task shutdown = null;
            UITestPanel.Closed = _ => { shutdown = ui.ShutdownAsync().AsTask(); };
            ui.CloseAll();
            Assert.IsNotNull(shutdown);
            await shutdown;
            Assert.AreEqual(0, ui.CachedPanelCount);
            Assert.AreEqual(0, resources.ActiveHandleCount);
            Assert.IsTrue(ui.Canvas == null);
        }

        [Test, Description("显示时刷新业务，关闭通知时界面仍可见且禁止操作。")]
        public async Task BusinessCallbacksRunInUsableLifecycleOrder()
        {
            var panel = await ui.OpenAsync<UITestPanel>(Panel);
            ui.Close(Panel);
            var calls = new List<string>();
            UITestPanel.Opened = current =>
            {
                Assert.IsTrue(current.IsOpen);
                Assert.AreEqual(1f, current.Visibility.alpha);
                Assert.IsFalse(current.Visibility.interactable);
                calls.Add("content");
            };
            UITestPanel.Closed = current =>
            {
                Assert.IsTrue(current.IsClosing);
                Assert.IsFalse(current.IsOpen);
                Assert.AreEqual(1f, current.Visibility.alpha);
                Assert.IsFalse(current.Visibility.interactable);
                Assert.IsTrue(current.Visibility.blocksRaycasts);
                calls.Add("stop content");
            };
            await ui.OpenAsync<UITestPanel>(Panel);
            ui.Close(Panel);
            CollectionAssert.AreEqual(new[] { "content", "stop content" }, calls);
            Assert.IsFalse(panel.IsClosing);
            Assert.AreEqual(0f, panel.Visibility.alpha);
        }

        [Test, Description("等待退场动画时保持可见并阻挡背景点击，完成回调才真正隐藏，重复完成安全。")]
        public async Task CloseAnimationWaitsForCompletionBeforeHiding()
        {
            var panel = await ui.OpenAsync<UITestPanel>(Panel);
            EnableCloseAnimation(panel);
            int closing=0;
            UITestPanel.Closed = _ => closing++;
            Assert.IsTrue(ui.Close(Panel));
            Assert.IsFalse(ui.Close(Panel));
            Assert.IsTrue(panel.IsClosing);
            Assert.AreEqual(1f, panel.Visibility.alpha);
            Assert.AreEqual(1, ui.PanelCount);
            Assert.AreEqual(0, ui.CachedPanelCount);
            Assert.IsFalse(ui.TryGet<UITestPanel>(Panel, out _));
            Assert.AreEqual(1, resources.ActiveHandleCount);
            FinishClosing(panel);
            FinishClosing(panel);
            Assert.AreEqual(1, closing);
            Assert.IsFalse(panel.IsClosing);
            Assert.AreEqual(0f, panel.Visibility.alpha);
            Assert.IsFalse(panel.Visibility.blocksRaycasts);
            Assert.AreEqual(1, ui.CachedPanelCount);
        }

        [Test, Description("退场期间的多个打开请求等待完成后复用同一实例，打开事件仅触发一次。")]
        public async Task ReopenDuringExitWaitsWithoutOverlappingAnimations()
        {
            var panel = await ui.OpenAsync<UITestPanel>(Panel);
            EnableCloseAnimation(panel);
            ui.Close(Panel);
            var first = ui.OpenAsync<UITestPanel>(Panel);
            var second = ui.OpenAsync<UITestPanel>(Panel);
            Assert.AreEqual(UniTaskStatus.Pending, first.Status);
            Assert.AreEqual(1, panel.OpenCount);
            FinishClosing(panel);
            Assert.AreSame(panel, await first);
            Assert.AreSame(panel, await second);
            Assert.AreEqual(2, panel.OpenCount);
            Assert.IsTrue(panel.IsOpen);
            // 旧的重复完成信号不能再次隐藏新显示的窗口。
            FinishClosing(panel);
            Assert.IsTrue(panel.IsOpen);
            Assert.AreEqual(1f, panel.Visibility.alpha);
        }

        [Test, Description("强制释放跳过退场动画、取消等待中的重新打开，并归还资源。")]
        public async Task ReleaseDuringExitCancelsQueuedReopen()
        {
            var panel = await ui.OpenAsync<UITestPanel>(Panel);
            EnableCloseAnimation(panel);
            ui.Close(Panel);
            var reopen = ui.OpenAsync<UITestPanel>(Panel);
            ui.ReleaseAll();
            await Expect<OperationCanceledException>(async () => { await reopen; });
            Assert.IsTrue(panel == null);
            Assert.AreEqual(0, resources.ActiveHandleCount);
            Assert.AreEqual(0, ui.PanelCount);
        }

        [Test, Description("零时长退场 Tween 的同步完成通知会立即隐藏界面，不需要业务事件报告完成。")]
        public async Task AnimationCanCompleteSynchronously()
        {
            var panel = await ui.OpenAsync<UITestPanel>(Panel);
            ConfigureAnimation(panel, false, 0f);
            ui.Close(Panel);
            FinishClosing(panel);
            Assert.IsFalse(panel.IsClosing);
            Assert.AreEqual(1, ui.CachedPanelCount);
            Assert.AreSame(panel, await ui.OpenAsync<UITestPanel>(Panel));
        }

        [Test, Description("CanvasGroup 在入场与退场期间禁用当前面板的标准按钮，入场完成后才恢复交互。")]
        public async Task AnimationLocksPointerInputUntilOpeningCompletes()
        {
            var panel = await ui.OpenAsync<UITestPanel>(Panel);
            ui.Close(Panel);
            EnableOpenAnimation(panel);
            EnableCloseAnimation(panel);
            var buttonObject = new GameObject("Animation Test Button", typeof(RectTransform), typeof(Button));
            buttonObject.transform.SetParent(panel.transform, false);
            var button = buttonObject.GetComponent<Button>();
            int clicks=0;
            button.onClick.AddListener(() => clicks++);
            Action click = () => ExecuteEvents.Execute(buttonObject,
                new PointerEventData(ui.InputEventSystem) { button=PointerEventData.InputButton.Left }, ExecuteEvents.pointerClickHandler);
            await ui.OpenAsync<UITestPanel>(Panel);
            Assert.IsTrue(panel.IsOpening);
            Assert.IsFalse(panel.Visibility.interactable);
            Assert.IsTrue(panel.Visibility.blocksRaycasts);
            click();
            Assert.AreEqual(0, clicks);
            FinishOpening(panel);
            FinishOpening(panel);
            Assert.IsFalse(panel.IsOpening);
            Assert.IsTrue(panel.Visibility.interactable);
            click();
            Assert.AreEqual(1, clicks);
            ui.Close(Panel);
            click();
            Assert.AreEqual(1, clicks);
            FinishClosing(panel);
            click();
            Assert.AreEqual(1, clicks);
        }

        [Test, Description("代码在入场途中关闭会排队，入场完成后才触发退场，不让两段动画重叠。")]
        public async Task ProgrammaticCloseWaitsForEntranceBeforePlayingExit()
        {
            var panel = await ui.OpenAsync<UITestPanel>(Panel);
            ui.Close(Panel);
            EnableOpenAnimation(panel);
            EnableCloseAnimation(panel);
            int exits=0;
            UITestPanel.Closed = current =>
            {
                Assert.IsFalse(current.IsOpening);
                Assert.IsFalse(current.Visibility.interactable);
                exits++;
            };
            await ui.OpenAsync<UITestPanel>(Panel);
            Assert.IsTrue(ui.Close(Panel));
            Assert.IsFalse(ui.Close(Panel));
            Assert.IsTrue(panel.IsOpening);
            Assert.IsFalse(panel.IsClosing);
            Assert.AreEqual(0, exits);
            FinishOpening(panel);
            Assert.IsTrue(panel.IsClosing);
            Assert.AreEqual(1, exits);
            FinishClosing(panel);
            Assert.AreEqual(1, ui.CachedPanelCount);
        }

        [Test, Description("零时长入场 Tween 的同步完成通知会恢复交互，不需要业务事件报告完成。")]
        public async Task EntranceCanCompleteSynchronously()
        {
            var panel = await ui.OpenAsync<UITestPanel>(Panel);
            ui.Close(Panel);
            ConfigureAnimation(panel, true, 0f);
            await ui.OpenAsync<UITestPanel>(Panel);
            FinishOpening(panel);
            Assert.IsFalse(panel.IsOpening);
            Assert.IsTrue(panel.Visibility.interactable);
        }

        [Test, Description("入场期间强制释放取消动画和排队关闭，只执行一次业务清理。")]
        public async Task ReleaseDuringEntranceDropsQueuedClose()
        {
            var panel = await ui.OpenAsync<UITestPanel>(Panel);
            ui.Close(Panel);
            EnableOpenAnimation(panel);
            int closed = 0;
            UITestPanel.Closed = _ => closed++;
            await ui.OpenAsync<UITestPanel>(Panel);
            ui.Close(Panel);
            ui.ReleaseAll();
            Assert.IsTrue(panel == null);
            Assert.AreEqual(1, closed);
            Assert.AreEqual(0, resources.ActiveHandleCount);
        }

        [Test, Description("没有动画组件时立即显示和关闭，不会锁住功能。")]
        public async Task EmptyAnimationBindingsNeverBlockUI()
        {
            var panel = await ui.OpenAsync<UITestPanel>(Panel);
            ui.Close(Panel);
            int notifications = 0;
            UITestPanel.Opened = _ => notifications++;
            UITestPanel.Closed = _ => notifications++;
            await ui.OpenAsync<UITestPanel>(Panel);
            Assert.IsFalse(panel.HasOpeningAnimation);
            Assert.IsFalse(panel.IsOpening);
            Assert.IsTrue(panel.Visibility.interactable);
            ui.Close(Panel);
            Assert.IsFalse(panel.HasClosingAnimation);
            Assert.IsFalse(panel.IsClosing);
            Assert.AreEqual(0f, panel.Visibility.alpha);
            Assert.AreEqual(1, ui.CachedPanelCount);
            Assert.AreEqual(2, notifications);
        }

        [Test, Description("未配置动画时不应用入场透明度，重复显示和关闭不重复执行业务通知。")]
        public async Task BusinessCallbacksWithoutAnimationsDoNotLockUI()
        {
            var panel = await ui.OpenAsync<UITestPanel>(Panel);
            ui.Close(Panel);
            var serialized = new SerializedObject(panel.GetComponentInParent<UIRoot>());
            serialized.FindProperty("openingAlpha").floatValue = 0f;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            int opened = 0, closed = 0;
            UITestPanel.Opened = _ =>
            {
                opened++;
                Assert.IsTrue(panel.IsOpen);
                Assert.IsFalse(panel.Visibility.interactable);
                Assert.AreEqual(1f, panel.Visibility.alpha);
            };
            UITestPanel.Closed = _ =>
            {
                closed++;
                Assert.IsTrue(panel.IsClosing);
                Assert.IsFalse(panel.Visibility.interactable);
                Assert.AreEqual(1f, panel.Visibility.alpha);
            };
            for (int i = 1; i <= 2; i++)
            {
                await ui.OpenAsync<UITestPanel>(Panel);
                await ui.OpenAsync<UITestPanel>(Panel);
                Assert.AreEqual(i, opened);
                Assert.IsFalse(panel.HasOpeningAnimation);
                Assert.IsFalse(panel.IsOpening);
                Assert.IsTrue(panel.Visibility.interactable);
                Assert.AreEqual(1f, panel.Visibility.alpha);
                Assert.IsTrue(ui.Close(Panel));
                Assert.IsFalse(ui.Close(Panel));
                Assert.AreEqual(i, closed);
                Assert.IsFalse(panel.HasClosingAnimation);
                Assert.IsFalse(panel.IsClosing);
                Assert.AreEqual(0f, panel.Visibility.alpha);
            }
        }

#if DOTWEEN
        [Test, Description("只引用动画组件、不配置持久完成事件，也能自动解锁入场并完成退场隐藏。")]
        public async Task AutomaticAnimationCompletesWithoutManualEvents()
        {
            await PrepareAnimatedPanelAsync();
            var panel = await ui.OpenAsync<UITestPanel>(UIId.SettingsWindow);
            Assert.IsNotNull(panel.OpeningAnimation);
            var completion = (UnityEngine.Events.UnityEvent)panel.OpeningAnimation.GetType().GetField("onComplete").GetValue(panel.OpeningAnimation);
            Assert.IsTrue(completion == null || completion.GetPersistentEventCount() == 0);
            Assert.IsTrue(panel.IsOpening);
            Assert.IsFalse(panel.Visibility.interactable);
            AnimationTween(panel).Complete(true);
            Assert.IsFalse(panel.IsOpening);
            Assert.IsTrue(panel.Visibility.interactable);
            Assert.AreEqual(1f, panel.Visibility.alpha);
            ui.Close(UIId.SettingsWindow);
            Assert.IsTrue(panel.IsClosing);
            AnimationTween(panel).Complete(true);
            Assert.IsFalse(panel.IsClosing);
            Assert.AreEqual(0f, panel.Visibility.alpha);
            Assert.AreEqual(1, ui.CachedPanelCount);
        }

        [Test, Description("自动接收完成通知同时保留用户自己的动画完成回调，重复打开不累积监听。")]
        public async Task AutomaticAnimationPreservesUserCompletionListeners()
        {
            await PrepareAnimatedPanelAsync();
            var panel = await ui.OpenAsync<UITestPanel>(UIId.SettingsWindow);
            AnimationTween(panel).Complete(true);
            ui.Close(UIId.SettingsWindow);
            AnimationTween(panel).Complete(true);
            int calls=0;
            var callback = new UnityEngine.Events.UnityEvent();
            callback.AddListener(() => calls++);
            var type = panel.OpeningAnimation.GetType();
            type.GetField("hasOnComplete").SetValue(panel.OpeningAnimation, true);
            type.GetField("onComplete").SetValue(panel.OpeningAnimation, callback);
            for (int i=0; i<2; i++)
            {
                await ui.OpenAsync<UITestPanel>(UIId.SettingsWindow);
                AnimationTween(panel).Complete(true);
                Assert.IsFalse(panel.IsOpening);
                ui.Close(UIId.SettingsWindow);
                AnimationTween(panel).Complete(true);
            }
            Assert.AreEqual(2, calls);
        }

        [Test, Description("入场过程中释放会取消并回收框架拥有的 Tween，不会在稍后重新解锁或显示。")]
        public async Task ReleaseCancelsAutomaticTweenOwnership()
        {
            await PrepareAnimatedPanelAsync();
            var panel = await ui.OpenAsync<UITestPanel>(UIId.SettingsWindow);
            var tween = AnimationTween(panel);
            ui.ReleaseAll();
            Assert.IsTrue(panel == null);
            Assert.IsFalse(tween.active);
            Assert.AreEqual(0, resources.ActiveHandleCount);
        }

        [Test, Description("动画被外部停止时自动结束对应阶段，保持 UI 可交互或已隐藏，不遗留交互锁。")]
        public async Task KilledAutomaticAnimationDoesNotLeaveUILocked()
        {
            await PrepareAnimatedPanelAsync();
            var panel = await ui.OpenAsync<UITestPanel>(UIId.SettingsWindow);
            var opening = AnimationTween(panel);
            opening.Goto(opening.Duration(true)*0.5f, false);
            DOTween.Kill(opening.id, false);
            Assert.IsFalse(panel.IsOpening);
            Assert.IsTrue(panel.Visibility.interactable);
            Assert.AreEqual(1f, panel.Visibility.alpha);
            ui.Close(UIId.SettingsWindow);
            var closing = AnimationTween(panel);
            DOTween.Kill(closing.id, false);
            Assert.IsFalse(panel.IsClosing);
            Assert.AreEqual(0f, panel.Visibility.alpha);
        }

        [Test, Description("两个面板共用 UIRoot 打开模板时拥有独立 Tween，释放一个不影响另一个。")]
        public async Task SharedOpeningTemplateKeepsPanelTweensIndependent()
        {
            await PrepareAnimatedPanelAsync();
            var first = await ui.OpenAsync<UITestPanel>(Other);
            var firstTween = AnimationTween(first);
            var second = await ui.OpenAsync<UITestPanel>(Panel);
            var secondTween = AnimationTween(second);
            Assert.AreSame(first.OpeningAnimation, second.OpeningAnimation);
            Assert.AreNotSame(firstTween, secondTween);
            Assert.AreEqual(first.gameObject, firstTween.target);
            Assert.AreEqual(second.gameObject, secondTween.target);
            Assert.IsTrue(firstTween.active);
            ui.Release(Other);
            Assert.IsFalse(firstTween.active);
            Assert.IsTrue(secondTween.active);
            secondTween.Complete(true);
            Assert.IsFalse(second.IsOpening);
            Assert.IsTrue(second.Visibility.interactable);
        }

        private static Tween AnimationTween(UIPanel panel) => DOTween.TweensByTarget(panel.gameObject, false)?.Find(tween => tween.active);
#endif

        [Test, Description("加载期间关闭会取消打开，晚到的实例不会重新出现在场景中。")]
        public async Task CloseWhileLoadingCancelsAndReclaimsLateResult()
        {
            ConfigureRegistration(testCatalog, Panel, delayedKey);
            var request = ui.OpenAsync<UITestPanel>(Panel);
            await WaitFor(() => provider.PendingCount == 1);
            Assert.IsTrue(ui.Close(Panel));
            await Expect<OperationCanceledException>(async () => { await request; });
            Assert.AreEqual(0, ui.PendingOpenCount);
            Assert.AreEqual(0, ui.PanelCount);
            provider.CompletePending();
            await WaitFor(() => provider.PanelReleases == 1);
            Assert.AreEqual(0, resources.ActiveHandleCount);
            Assert.AreEqual(0, ui.Canvas.transform.Find("Panel").childCount);
        }

        [Test, Description("登记的资源缺失或预制体缺少 UIPanel 时回退，不遗留实例或加载记录。")]
        public async Task FailedOpenRollsBack()
        {
            ConfigureRegistration(testCatalog, Panel, Guid.NewGuid().ToString("N"));
            await Expect<InvalidKeyException>(async () => { await ui.OpenAsync<UITestPanel>(Panel); });
            ConfigureRegistration(testCatalog, Panel, invalidKey);
            await Expect<InvalidOperationException>(async () => { await ui.OpenAsync<UITestPanel>(Panel); });
            Assert.AreEqual(0, ui.PanelCount);
            Assert.AreEqual(0, ui.PendingOpenCount);
            Assert.AreEqual(0, resources.ActiveHandleCount);
        }

        [Test, Description("打开回调异常时仍执行关闭回调并归还界面资源。")]
        public async Task OpeningCallbackFailureRollsBack()
        {
            int closed = 0;
            UITestPanel.Opened = _ => throw new InvalidOperationException("预期的打开失败");
            UITestPanel.Closed = _ => closed++;
            await Expect<InvalidOperationException>(async () => { await ui.OpenAsync<UITestPanel>(Panel); });
            Assert.AreEqual(1, closed);
            Assert.AreEqual(0, resources.ActiveHandleCount);
            Assert.AreEqual(0, ui.PanelCount);
        }

        [Test, Description("批量关闭回调错误直接返回，不聚合或继续处理其他界面。")]
        public async Task ClosingCallbackErrorPropagatesWithoutAggregation()
        {
            await ui.OpenAsync<UITestPanel>(Panel);
            await ui.OpenAsync<UITestPanel>(Other);
            int closed = 0;
            UITestPanel.Closed = _ => { closed++; throw new InvalidOperationException("预期的关闭失败"); };
            Assert.Throws<InvalidOperationException>(() => ui.CloseAll());
            Assert.AreEqual(1, closed);
            UITestPanel.Closed = null;
            ui.ReleaseAll();
            Assert.AreEqual(0, resources.ActiveHandleCount);
        }

        [Test, Description("批量关闭期间不允许关闭回调再创建界面，防止清理过程中新增所有权。")]
        public async Task CloseAllRejectsReentrantOpen()
        {
            await ui.OpenAsync<UITestPanel>(Panel);
            UITestPanel.Closed = _ => Assert.Throws<InvalidOperationException>(() => ui.OpenAsync<UITestPanel>(Other));
            ui.CloseAll();
            Assert.AreEqual(0, ui.PanelCount);
        }

        [Test, Description("打开回调中请求立即关闭是安全的，打开任务以取消结束，不会复活窗口。")]
        public async Task CanCloseFromOpenedCallback()
        {
            UITestPanel.Opened = panel => panel.RequestClose();
            await Expect<OperationCanceledException>(async () => { await ui.OpenAsync<UITestPanel>(Panel); });
            Assert.AreEqual(0, ui.PanelCount);
            Assert.AreEqual(0, resources.ActiveHandleCount);
        }

        [Test, Description("加载中关闭后立即重开同地址，旧请求不能移除或关闭新请求的界面。")]
        public async Task ReopenDoesNotGetRemovedByOldRequest()
        {
            ConfigureRegistration(testCatalog, Panel, delayedKey);
            var old = ui.OpenAsync<UITestPanel>(Panel);
            await WaitFor(() => provider.PendingCount > 0);
            ui.Close(Panel);
            var next = ui.OpenAsync<UITestPanel>(Panel);
            provider.CompletePending();
            await Expect<OperationCanceledException>(async () => { await old; });
            var panel = await next;
            Assert.IsTrue(panel.IsOpen);
            Assert.IsTrue(ui.TryGet<UITestPanel>(Panel, out var current));
            Assert.AreSame(panel, current);
            Assert.AreEqual(1, ui.PanelCount);
            Assert.AreEqual(1, resources.ActiveHandleCount);
        }

        [Test, Description("UI 关闭只归还界面资源，不影响外部使用方，资源模块仍可继续使用。")]
        public async Task ShutdownPreservesExternalResources()
        {
            var external = await resources.LoadHandleAsync<TextAsset>(Data);
            var panel = await ui.OpenAsync<UITestPanel>(Panel);
            await panel.Resources.LoadAsync<TextAsset>(Data);
            await ui.ShutdownAsync();
            await ui.ShutdownAsync();
            Assert.IsFalse(ui.IsInitialized);
            Assert.IsTrue(resources.IsInitialized);
            Assert.AreEqual("UI resource test", external.Value.text);
            Assert.AreEqual(0, provider.DataReleases);
            Assert.AreEqual(1, resources.ActiveHandleCount);
            external.Dispose();
            Assert.AreEqual(1, provider.DataReleases);
            Assert.Throws<InvalidOperationException>(() => ui.InitializeAsync());
            Assert.Throws<InvalidOperationException>(() => ui.OpenAsync<UITestPanel>(Panel));
        }

        [Test, Description("UI 初始化要求资源模块就绪；未初始化就关闭可安全重复执行。")]
        public async Task EnforcesDependencyAndStartupBoundaries()
        {
            var unopened = new ResourceModule();
            var dependent = new UIModule(unopened, LoadRootPrefab(), testCatalog, holder.transform);
            Assert.Throws<InvalidOperationException>(() => dependent.InitializeAsync());
            await dependent.ShutdownAsync();
            await dependent.ShutdownAsync();
            await unopened.ShutdownAsync();
            Assert.AreEqual(0, dependent.PanelCount);
        }

        [Test, Description("根据旧输入预制体创建事件系统，关闭 UI 时销毁实例并保留预制体资产。")]
        public async Task OwnsAndDestroysConfiguredEventSystemInstance()
        {
            Assert.IsTrue(ui.OwnsEventSystem);
            var instance = ui.InputEventSystem;
            Assert.IsNotNull(instance.GetComponent<StandaloneInputModule>());
            await ui.ShutdownAsync();
            Assert.IsTrue(instance == null);
            Assert.IsNotNull(LoadEventSystemPrefab("EventSystemLegacy"));
        }

        [Test, Description("新输入预制体只包含 InputSystemUIInputModule，动作资产及指针动作引用已持久化配置。")]
        public async Task CanUseInputSystemEventSystemPrefab()
        {
            await ui.ShutdownAsync();
            ui = new UIModule(resources, LoadRootPrefab(), testCatalog, holder.transform, LoadEventSystemPrefab("EventSystemInputSystem"));
            await ui.InitializeAsync();
            var modules = ui.InputEventSystem.GetComponents<BaseInputModule>();
            Assert.AreEqual(1, modules.Length);
            Assert.AreEqual("UnityEngine.InputSystem.UI.InputSystemUIInputModule", modules[0].GetType().FullName);
            Assert.IsNull(ui.InputEventSystem.GetComponent<StandaloneInputModule>());
            var actions = modules[0].GetType().GetProperty("actionsAsset").GetValue(modules[0]) as UnityEngine.Object;
            var point = modules[0].GetType().GetProperty("point").GetValue(modules[0]) as UnityEngine.Object;
            Assert.IsNotNull(actions);
            Assert.IsNotNull(point);
            StringAssert.Contains("UIInputActions.inputactions", AssetDatabase.GetAssetPath(actions));
            StringAssert.Contains("UIInputActions.inputactions", AssetDatabase.GetAssetPath(point));
        }

        [Test, Description("场景中已有启用的事件系统时复用它，UI 关闭不会销毁外部事件系统。")]
        public async Task ReusesExternalEventSystemWithoutTakingOwnership()
        {
            await ui.ShutdownAsync();
            var external = new GameObject("External Events", typeof(EventSystem), typeof(StandaloneInputModule));
            external.transform.SetParent(holder.transform, false);
            var events = external.GetComponent<EventSystem>();
            // 预览场景不由正常 PlayerLoop 触发 EventSystem 注册，显式模拟这对生命周期通知。
            typeof(EventSystem).GetMethod("OnEnable", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(events, null);
            try
            {
                ui = new UIModule(resources, LoadRootPrefab(), testCatalog, holder.transform);
                await ui.InitializeAsync();
                Assert.AreSame(events, ui.InputEventSystem);
                Assert.IsFalse(ui.OwnsEventSystem);
                await ui.ShutdownAsync();
                Assert.IsTrue(external != null);
            }
            finally { typeof(EventSystem).GetMethod("OnDisable", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(events, null); }
        }

        [Test, Description("输入预制体配置错误直接报告，显式关闭可清理已创建的根节点。")]
        public async Task MissingEventSystemPrefabReportsOriginalError()
        {
            await ui.ShutdownAsync();
            ui = new UIModule(resources, LoadRootPrefab(), testCatalog, holder.transform);
            int childCount = holder.transform.childCount;
            Assert.Throws<ArgumentException>(() => ui.InitializeAsync());
            Assert.IsFalse(ui.IsInitialized);
            Assert.IsNotNull(ui.Canvas);
            await ui.ShutdownAsync();
            Assert.IsNull(ui.Canvas);
            Assert.AreEqual(childCount, holder.transform.childCount);
        }

        [Test, Description("资源集合自动持有多个加载结果，统一关闭时逐个归还引用。")]
        public async Task ScopeOwnsAndReleasesResourcesTogether()
        {
            var scope = new ResourceScope(resources);
            var first = await scope.LoadAsync<TextAsset>(Data);
            var second = await scope.LoadAsync<TextAsset>(Data);
            Assert.AreSame(first, second);
            Assert.AreEqual(2, scope.ActiveHandleCount);
            scope.Dispose();
            scope.Dispose();
            Assert.AreEqual(1, provider.DataReleases);
            Assert.AreEqual(0, resources.ActiveHandleCount);
            await Expect<ObjectDisposedException>(async () => { await scope.LoadAsync<TextAsset>(Data); });
        }

        [Test, Description("资源集合关闭会取消附加资源加载，并清理晚到的结果。")]
        public async Task ScopeDisposalCancelsPendingAsset()
        {
            var scope = new ResourceScope(resources);
            var request = scope.LoadAsync<TextAsset>(DelayedData);
            await WaitFor(() => provider.PendingCount > 0);
            scope.Dispose();
            await Expect<OperationCanceledException>(async () => { await request; });
            provider.CompletePending();
            await WaitFor(() => provider.DataReleases == 1);
            Assert.AreEqual(0, resources.ActiveHandleCount);
        }

        private void AddLocation(string address, string internalId, Type type)
        {
            locator.Add(address, new ResourceLocationBase(address, internalId, provider.ProviderId, type));
        }

        private static void EnableCloseAnimation(UIPanel panel) => ConfigureAnimation(panel, false);
        private static void EnableOpenAnimation(UIPanel panel) => ConfigureAnimation(panel, true);

        private static void ConfigureAnimation(UIPanel panel, bool opening, float duration = 60f)
        {
#if DOTWEEN
            Type animationType = null;
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                animationType = assembly.GetType("DG.Tweening.DOTweenAnimation");
                if (animationType != null) break;
            }
            Assert.IsNotNull(animationType);
            var owner = new GameObject(opening ? "Opening Animation" : "Closing Animation");
            owner.SetActive(false);
            owner.transform.SetParent(panel.GetComponentInParent<UIRoot>().transform, false);
            var animation = owner.AddComponent(animationType);
            var data = new SerializedObject(animation);
            data.FindProperty("autoGenerate").boolValue = false;
            data.FindProperty("autoPlay").boolValue = false;
            data.FindProperty("isActive").boolValue = true;
            data.FindProperty("isValid").boolValue = true;
            data.FindProperty("targetIsSelf").boolValue = false;
            data.FindProperty("targetGO").objectReferenceValue = owner;
            data.FindProperty("target").objectReferenceValue = owner.AddComponent<CanvasGroup>();
            data.FindProperty("duration").floatValue = duration;
            data.FindProperty("endValueFloat").floatValue = opening ? 1f : 0f;
            foreach (var field in new[] { "animationType", "targetType", "forcedTargetType" })
            {
                var property = data.FindProperty(field);
                property.enumValueIndex = Array.IndexOf(property.enumNames, field == "animationType" ? "Fade" : "CanvasGroup");
            }
            data.ApplyModifiedPropertiesWithoutUndo();
            var serialized = new SerializedObject(panel.GetComponentInParent<UIRoot>());
            serialized.FindProperty(opening ? "openingAnimation" : "closingAnimation").objectReferenceValue = animation;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            owner.SetActive(true);
#else
            Assert.Ignore("此动画生命周期用例需要启用 DOTween。");
#endif
        }

        private static void FinishOpening(UIPanel panel) { if (panel.IsOpening) FinishAnimation(panel); }
        private static void FinishClosing(UIPanel panel) { if (panel.IsClosing) FinishAnimation(panel); }

        private static void FinishAnimation(UIPanel panel)
        {
#if DOTWEEN
            if (panel == null) return;
            var tween = AnimationTween(panel);
            if (tween != null && tween.active) tween.Complete(true);
#endif
        }

        private async Task PrepareAnimatedPanelAsync()
        {
            var panel = await ui.OpenAsync<UITestPanel>(Other);
            ui.Close(Other);
            EnableOpenAnimation(panel);
            EnableCloseAnimation(panel);
            var serialized = new SerializedObject(panel.GetComponentInParent<UIRoot>());
            serialized.FindProperty("openingAlpha").floatValue = 0f;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private sealed class UIDifferentTestPanel : UIPanel { }

        private static void ConfigureRegistration(UICatalog root, UIId id, string key, UILayer layer = UILayer.Panel,
            ResourceLifetime? lifetime = null)
        {
            var serialized = new SerializedObject(root);
            var panels = serialized.FindProperty("entries");
            for (int i = 0; i < panels.arraySize; i++)
            {
                var panel = panels.GetArrayElementAtIndex(i);
                if (panel.FindPropertyRelative("id").intValue != (int)id) continue;
                panel.FindPropertyRelative("prefab.m_AssetGUID").stringValue = key;
                panel.FindPropertyRelative("layer").intValue = (int)layer;
                if (lifetime.HasValue) panel.FindPropertyRelative("lifetime").intValue = (int)lifetime.Value;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                return;
            }
            Assert.Fail("测试配置缺少 UI 登记：" + id);
        }

        private UICatalog CloneCatalog()
        {
            var catalog = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<UICatalog>("Assets/ShellGF/Configs/UICatalog.asset"));
            catalog.hideFlags = HideFlags.HideAndDontSave;
            ownedCatalogs.Add(catalog);
            return catalog;
        }

        private UICatalog CreateRegisteredCatalog(string key)
        {
            var catalog = CloneCatalog();
            var serialized = new SerializedObject(catalog);
            var entries = serialized.FindProperty("entries");
            entries.arraySize = 1;
            var entry = entries.GetArrayElementAtIndex(0);
            entry.FindPropertyRelative("id").intValue = (int)Other;
            entry.FindPropertyRelative("prefab.m_AssetGUID").stringValue = key;
            entry.FindPropertyRelative("layer").intValue = (int)UILayer.Popup;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return catalog;
        }

        private static UIRoot LoadRootPrefab()
        {
            return AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ShellGF/Prefabs/UI/UIRoot.prefab").GetComponent<UIRoot>();
        }

        private static EventSystem LoadEventSystemPrefab(string name)
        {
            return AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ShellGF/Prefabs/UI/Input/" + name + ".prefab").GetComponent<EventSystem>();
        }

        private static async Task Expect<T>(Func<Task> action) where T : Exception
        {
            try { await action(); }
            catch (T) { return; }
            Assert.Fail("预期异常：" + typeof(T).Name);
        }

        private static async Task WaitFor(Func<bool> condition)
        {
            var deadline = DateTime.UtcNow.AddSeconds(5);
            while (!condition())
            {
                Assert.Less(DateTime.UtcNow, deadline, "等待 UI 操作超时。");
                await Task.Yield();
            }
        }

        private sealed class UITestResourceProvider : ResourceProviderBase
        {
            private readonly string id;
            private readonly GameObject panel;
            private readonly GameObject invalid;
            private readonly List<ProvideHandle> pending = new List<ProvideHandle>();
            public readonly TextAsset Text = new TextAsset("UI resource test");
            public int PanelReleases { get; private set; }
            public int DataReleases { get; private set; }
            public int PendingCount => pending.Count;
            public override string ProviderId => id;

            public UITestResourceProvider(string id, GameObject panel, GameObject invalid)
            {
                this.id = id;
                this.panel = panel;
                this.invalid = invalid;
            }
            public override Type GetDefaultType(IResourceLocation location) => location.ResourceType;
            public override void Provide(ProvideHandle handle)
            {
                if (handle.Location.InternalId.StartsWith("delayed")) pending.Add(handle);
                else Complete(handle);
            }
            public void CompletePending()
            {
                var copy = pending.ToArray();
                pending.Clear();
                foreach (var handle in copy) Complete(handle);
            }
            private void Complete(ProvideHandle handle)
            {
                if (handle.Type == typeof(TextAsset)) handle.Complete(Text, true, null);
                else handle.Complete(handle.Location.InternalId == "invalid" ? invalid : panel, true, null);
            }
            public override void Release(IResourceLocation location, object asset)
            {
                if (asset is TextAsset) DataReleases++;
                else PanelReleases++;
            }
        }
    }
}
