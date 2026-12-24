using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using ShellGF.Game.Bootstrap;
using ShellGF.Game.UI;
using ShellGF.Runtime.Localization;
using ShellGF.Runtime.Resources;
using ShellGF.Runtime.Settings;
using ShellGF.Runtime.UI;
using TMPro;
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
using Object = UnityEngine.Object;

namespace ShellGF.Tests.EditMode
{
    public sealed class PromptModuleTests
    {
        private ResourceModule resources;
        private UIModule ui;
        private PromptModule prompts;
        private SettingsModule settings;
        private LocalizationModule localization;
        private GameApplication previousGame;
        private GameApplication game;
        private Scene preview;
        private GameObject holder;
        private UICatalog catalog;
        private ResourceLocationMap locator;
        private PromptTestResourceProvider provider;
        private string settingsDirectory;
        private EditorApplication.CallbackFunction pump;

        [SetUp]
        public async Task SetUp()
        {
            var update = typeof(ResourceManager).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic);
            var delayed = typeof(ResourceManager).Assembly.GetType("UnityEngine.ResourceManagement.Util.DelayedActionManager", true)
                .GetMethod("Wait", BindingFlags.Static | BindingFlags.Public);
            pump = () => { delayed.Invoke(null, new object[] { 0.01f, 0.2f }); update.Invoke(Addressables.ResourceManager, new object[] { 0.016f }); };
            EditorApplication.update += pump;
            resources = new ResourceModule();
            await resources.InitializeAsync();
            preview = EditorSceneManager.NewPreviewScene();
            holder = EditorUtility.CreateGameObjectWithHideFlags("Prompt tests", HideFlags.HideAndDontSave, typeof(RectTransform));
            SceneManager.MoveGameObjectToScene(holder, preview);
            var actor = EditorUtility.CreateGameObjectWithHideFlags("Inactive game context", HideFlags.HideAndDontSave);
            actor.SetActive(false);
            SceneManager.MoveGameObjectToScene(actor, preview);
            actor.transform.SetParent(holder.transform, false);
            game = actor.AddComponent<GameApplication>();
            previousGame = GameApplication.Instance;
            SetGameProperty("Instance", game);
            settingsDirectory = System.IO.Path.Combine(Application.dataPath, "..", "Temp", "ShellGF.PromptTests", Guid.NewGuid().ToString("N"));
            settings = new SettingsModule(System.IO.Path.Combine(settingsDirectory, "settings.json"));
            await settings.InitializeAsync();
            localization = new LocalizationModule(AssetDatabase.LoadAssetAtPath<LocalizationCatalog>("Assets/ShellGF/Configs/LocalizationCatalog.asset"), settings);
            await localization.InitializeAsync();
            SetGameProperty("Settings", settings);
            SetGameProperty("Localization", localization);

            var root = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ShellGF/Prefabs/UI/UIRoot.prefab"), holder.transform, false);
            root.SetActive(false);
            var rootFields = new SerializedObject(root.GetComponent<UIRoot>());
            foreach (var field in new[] { "openingAnimation", "closingAnimation", "buttonAnimation" }) rootFields.FindProperty(field).objectReferenceValue = null;
            rootFields.ApplyModifiedPropertiesWithoutUndo();
            var tip = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ShellGF/Prefabs/UI/TipPopup.prefab"), holder.transform, false);
            var tipFields = new SerializedObject(tip.GetComponent<TipPopup>());
            tipFields.FindProperty("duration").floatValue = 0.1f;
            tipFields.ApplyModifiedPropertiesWithoutUndo();
            string prefix = "prompt-tests/" + Guid.NewGuid().ToString("N");
            provider = new PromptTestResourceProvider(prefix, tip, AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ShellGF/Prefabs/UI/ConfirmationPopup.prefab"));
            Addressables.ResourceManager.ResourceProviders.Add(provider);
            locator = new ResourceLocationMap(prefix, 2);
            catalog = Object.Instantiate(AssetDatabase.LoadAssetAtPath<UICatalog>("Assets/ShellGF/Configs/UICatalog.asset"));
            var catalogFields = new SerializedObject(catalog);
            var entries = catalogFields.FindProperty("entries");
            entries.arraySize = 2;
            var ids = new[] { UIId.TipPopup, UIId.ConfirmationPopup };
            for (int index = 0; index < ids.Length; index++)
            {
                string key = Guid.NewGuid().ToString("N");
                var entry = entries.GetArrayElementAtIndex(index);
                entry.FindPropertyRelative("id").intValue = (int)ids[index];
                entry.FindPropertyRelative("prefab.m_AssetGUID").stringValue = key;
                entry.FindPropertyRelative("layer").intValue = (int)UILayer.Popup;
                entry.FindPropertyRelative("lifetime").intValue = 0;
                locator.Add(key, new ResourceLocationBase(key, index == 0 ? "tip" : "confirmation", provider.ProviderId, typeof(GameObject)));
            }
            catalogFields.ApplyModifiedPropertiesWithoutUndo();
            Addressables.AddResourceLocator(locator);
            var events = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ShellGF/Prefabs/UI/Input/EventSystemInputSystem.prefab").GetComponent<EventSystem>();
            ui = new UIModule(resources, root.GetComponent<UIRoot>(), catalog, holder.transform, events);
            await ui.InitializeAsync();
            prompts = new PromptModule(ui);
            await prompts.InitializeAsync();
            SetGameProperty("UI", ui);
            SetGameProperty("Prompts", prompts);
        }

        [TearDown]
        public async Task TearDown()
        {
            try
            {
                provider?.CompletePending();
                if (prompts != null) await prompts.ShutdownAsync();
                if (ui != null) await ui.ShutdownAsync();
                if (localization != null) await localization.ShutdownAsync();
                if (settings != null) await settings.ShutdownAsync();
                if (resources != null) await resources.ShutdownAsync();
            }
            finally
            {
                if (locator != null) Addressables.RemoveResourceLocator(locator);
                if (provider != null) Addressables.ResourceManager.ResourceProviders.Remove(provider);
                if (pump != null) EditorApplication.update -= pump;
                if (catalog != null) Object.DestroyImmediate(catalog);
                if (preview.IsValid()) EditorSceneManager.ClosePreviewScene(preview);
                if (!string.IsNullOrEmpty(settingsDirectory) && System.IO.Directory.Exists(settingsDirectory))
                    System.IO.Directory.Delete(settingsDirectory, true);
                SetGameProperty("Instance", previousGame);
            }
        }

        [Test]
        public async Task ConfirmationRequestsAreFifoAndReturnIndependentChoices()
        {
            var first = prompts.ConfirmAsync("NoticeQuit");
            var second = prompts.ConfirmAsync("NoticeReturnMenu");
            await WaitFor(() => IsConfirmation("NoticeQuit"));
            Respond(true);
            Assert.IsTrue(await first);
            await WaitFor(() => IsConfirmation("NoticeReturnMenu"));
            Respond(false);
            Assert.IsFalse(await second);
        }

        [Test]
        public async Task CancelContinuationCanQueueAnotherConfirmationWithoutReopeningInsideCloseNotification()
        {
            async Task<bool> ChooseAgain()
            {
                if (await prompts.ConfirmAsync("NoticeQuit")) return false;
                return await prompts.ConfirmAsync("NoticeReturnMenu");
            }
            var choice = ChooseAgain();
            await WaitFor(() => IsConfirmation("NoticeQuit"));
            ui.Close(UIId.ConfirmationPopup);
            await WaitFor(() => IsConfirmation("NoticeReturnMenu"));
            Respond(true);
            Assert.IsTrue(await choice);
        }

        [TestCase(false), TestCase(true)]
        public async Task BatchCleanupCancelsCurrentAndQueuedCallbacks(bool sceneChange)
        {
            bool called = false;
            prompts.Confirm("NoticeQuit", () => called = true);
            var queued = prompts.ConfirmAsync("NoticeReturnMenu");
            await WaitFor(() => IsConfirmation("NoticeQuit"));
            Task preparation = null;
            if (sceneChange)
            {
                var root = new SerializedObject(ui.Canvas.GetComponent<UIRoot>());
                root.FindProperty("fadeOutAnimation").objectReferenceValue = null;
                root.ApplyModifiedPropertiesWithoutUndo();
                ui.InputEnabled = false;
                preparation = ui.PrepareForSceneChangeAsync().AsTask();
            }
            else ui.CloseAll();
            Assert.IsFalse(await queued);
            await WaitFor(() => !ui.TryGet<ConfirmationPopup>(UIId.ConfirmationPopup, out _));
            Assert.IsFalse(called);
            if (preparation != null)
            {
                await WaitFor(() =>
                {
                    EditorApplication.QueuePlayerLoopUpdate();
                    return preparation.IsCompleted;
                });
                await preparation;
                Assert.IsFalse(called);
            }
        }

        [TestCase(ResourceLifetime.Scene, false)]
        [TestCase(ResourceLifetime.Persistent, false)]
        [TestCase(ResourceLifetime.Scene, true)]
        [TestCase(ResourceLifetime.Persistent, true)]
        [Description("清空提示或批量关闭保留已加载缓存；转场清理按 Lifetime 释放，常驻确认框可复用且不会交付旧结果。")]
        public async Task ClearingPreservesCacheAndSceneCleanupRespectsLifetime(ResourceLifetime lifetime, bool closeAll)
        {
            var catalogFields = new SerializedObject(catalog);
            var entries = catalogFields.FindProperty("entries");
            for (int i = 0; i < entries.arraySize; i++)
            {
                var entry = entries.GetArrayElementAtIndex(i);
                if (entry.FindPropertyRelative("id").intValue == (int)UIId.ConfirmationPopup)
                    entry.FindPropertyRelative("lifetime").intValue = (int)lifetime;
            }
            catalogFields.ApplyModifiedPropertiesWithoutUndo();
            var first = prompts.ConfirmAsync("NoticeQuit");
            await WaitFor(() => IsConfirmation("NoticeQuit"));
            Assert.IsTrue(ui.TryGet<ConfirmationPopup>(UIId.ConfirmationPopup, out var original));
            int handles = resources.ActiveHandleCount;
            if (closeAll) ui.CloseAll();
            else prompts.Clear();
            Assert.IsFalse(await first);
            Assert.IsFalse(ui.TryGet<ConfirmationPopup>(UIId.ConfirmationPopup, out _));
            Assert.AreEqual(1, ui.CachedPanelCount);
            Assert.AreEqual(handles, resources.ActiveHandleCount);

            ui.ReleaseSceneResources();
            bool persistent = lifetime == ResourceLifetime.Persistent;
            Assert.AreEqual(persistent ? 1 : 0, ui.CachedPanelCount);
            Assert.AreEqual(persistent ? handles : 0, resources.ActiveHandleCount);
            var second = prompts.ConfirmAsync("NoticeReturnMenu");
            await WaitFor(() => IsConfirmation("NoticeReturnMenu"));
            Assert.IsTrue(ui.TryGet<ConfirmationPopup>(UIId.ConfirmationPopup, out var reopened));
            if (persistent) Assert.AreSame(original, reopened);
            else Assert.AreNotSame(original, reopened);
            Respond(true);
            Assert.IsTrue(await second);
            ui.ReleaseAll();
            Assert.AreEqual(0, resources.ActiveHandleCount);
        }

        [Test]
        public async Task NewRequestAfterClearDoesNotReceiveOldDialogResult()
        {
            var old = prompts.ConfirmAsync("NoticeQuit");
            await WaitFor(() => IsConfirmation("NoticeQuit"));
            prompts.Clear();
            var next = prompts.ConfirmAsync("NoticeRestart");
            Assert.IsFalse(await old);
            await WaitFor(() => IsConfirmation("NoticeRestart"));
            Respond(true);
            Assert.IsTrue(await next);
        }

        [Test]
        public async Task TipsExpireWithoutCompletingVisibleConfirmation()
        {
            var confirmation = prompts.ConfirmAsync("NoticeQuit");
            prompts.ShowTip("NoticeSaved");
            await WaitFor(() => ui.TryGet<TipPopup>(UIId.TipPopup, out _) && IsConfirmation("NoticeQuit"));
            await WaitFor(() => !ui.TryGet<TipPopup>(UIId.TipPopup, out _));
            Assert.IsTrue(IsConfirmation("NoticeQuit"));
            Respond(false);
            Assert.IsFalse(await confirmation);
        }

        [Test]
        public async Task ClearingAfterGameSingletonIsRemovedStillCancelsConfirmation()
        {
            var waiting = prompts.ConfirmAsync("NoticeQuit");
            await WaitFor(() => IsConfirmation("NoticeQuit"));
            SetGameProperty("Instance", null);
            try
            {
                Assert.DoesNotThrow(() => prompts.Clear());
                Assert.IsFalse(await waiting);
            }
            finally { SetGameProperty("Instance", game); }
        }

        [Test]
        public async Task ClearingPendingLoadPreventsLateDialogFromAppearing()
        {
            provider.DelayConfirmation = true;
            var waiting = prompts.ConfirmAsync("NoticeQuit");
            await WaitFor(() => provider.PendingCount > 0);
            prompts.Clear();
            provider.CompletePending();
            Assert.IsFalse(await waiting);
            await WaitFor(() => ui.PendingOpenCount == 0);
            Assert.IsFalse(ui.TryGet<ConfirmationPopup>(UIId.ConfirmationPopup, out _));
        }

        private bool IsConfirmation(string key)
        {
            if (!ui.TryGet<ConfirmationPopup>(UIId.ConfirmationPopup, out var panel)) return false;
            var message = (TMP_Text)new SerializedObject(panel).FindProperty("message").objectReferenceValue;
            return message.text == localization.Get(key);
        }

        private void Respond(bool accepted)
        {
            Assert.IsTrue(ui.TryGet<ConfirmationPopup>(UIId.ConfirmationPopup, out var panel));
            typeof(ConfirmationPopup).GetMethod(accepted ? "Accept" : "Cancel", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(panel, null);
        }

        private void SetGameProperty(string name, object value)
            => typeof(GameApplication).GetProperty(name).SetValue(name == "Instance" ? null : game, value);

        private static async Task WaitFor(Func<bool> predicate)
        {
            var deadline = DateTime.UtcNow.AddSeconds(5);
            while (!predicate())
            {
                Assert.Less(DateTime.UtcNow, deadline, "等待提示状态超时。");
                await Task.Yield();
            }
        }

        private sealed class PromptTestResourceProvider : ResourceProviderBase
        {
            private readonly string id;
            private readonly GameObject tip;
            private readonly GameObject confirmation;
            private readonly List<ProvideHandle> pending = new List<ProvideHandle>();
            public bool DelayConfirmation;
            public int PendingCount => pending.Count;
            public override string ProviderId => id;
            public PromptTestResourceProvider(string id, GameObject tip, GameObject confirmation)
            { this.id = id; this.tip = tip; this.confirmation = confirmation; }
            public override Type GetDefaultType(IResourceLocation location) => typeof(GameObject);
            public override void Provide(ProvideHandle handle)
            {
                if (DelayConfirmation && handle.Location.InternalId == "confirmation") pending.Add(handle);
                else Complete(handle);
            }
            public void CompletePending()
            {
                foreach (var handle in pending.ToArray()) Complete(handle);
                pending.Clear();
                DelayConfirmation = false;
            }
            private void Complete(ProvideHandle handle)
                => handle.Complete(handle.Location.InternalId == "tip" ? tip : confirmation, true, null);
            public override void Release(IResourceLocation location, object asset) { }
        }
    }
}
