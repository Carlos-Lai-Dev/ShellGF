using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using ShellGF.Runtime.Resources;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.AddressableAssets.ResourceLocators;
using UnityEngine.ResourceManagement;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.ResourceManagement.ResourceLocations;
using UnityEngine.ResourceManagement.ResourceProviders;
using UnityEngine.SceneManagement;

namespace ShellGF.Tests.EditMode
{
    public sealed class ResourceModuleTests
    {
        private ResourceModule module;
        private ResourceTestProvider provider;
        private ResourceLocationMap locator;
        private Action<AsyncOperationHandle, Exception> previousExceptionHandler;
        private string immediateAddress;
        private string delayedAddress;
        private string failedAddress;
        private string delayedPrefabAddress;
        private EditorApplication.CallbackFunction pump;

        [SetUp]
        public async Task SetUp()
        {
            // ResourceManager 的运行时更新由 PlayerLoop 驱动；EditMode 测试单独推进它。
            var update = typeof(ResourceManager).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic);
            var delayType = typeof(ResourceManager).Assembly.GetType("UnityEngine.ResourceManagement.Util.DelayedActionManager", true);
            var advanceDelays = delayType.GetMethod("Wait", BindingFlags.Static | BindingFlags.Public);
            pump = () =>
            {
                // AssetDatabaseProvider 的模拟延时使用游戏时间，编辑模式需单独推进。
                advanceDelays.Invoke(null, new object[] { 0.01f, 0.2f });
                update.Invoke(Addressables.ResourceManager, new object[] { 0.016f });
            };
            EditorApplication.update += pump;
            module = new ResourceModule();
            await module.InitializeAsync();
            string id = Guid.NewGuid().ToString("N");
            provider = new ResourceTestProvider(id);
            Addressables.ResourceManager.ResourceProviders.Add(provider);
            immediateAddress = "shellgf-test/" + id + "/immediate";
            delayedAddress = "shellgf-test/" + id + "/delayed";
            failedAddress = "shellgf-test/" + id + "/failed";
            delayedPrefabAddress = "shellgf-test/" + id + "/delayed-prefab";
            locator = new ResourceLocationMap("ShellGFTests-" + id, 4);
            locator.Add(immediateAddress, new ResourceLocationBase(immediateAddress, "immediate", provider.ProviderId, typeof(TextAsset)));
            locator.Add(delayedAddress, new ResourceLocationBase(delayedAddress, "delayed", provider.ProviderId, typeof(TextAsset)));
            locator.Add(failedAddress, new ResourceLocationBase(failedAddress, "failed", provider.ProviderId, typeof(TextAsset)));
            locator.Add(delayedPrefabAddress, new ResourceLocationBase(delayedPrefabAddress, "delayed-prefab", provider.ProviderId, typeof(GameObject)));
            Addressables.AddResourceLocator(locator);
            previousExceptionHandler = ResourceManager.ExceptionHandler;
            // 失败用例通过异常断言验证；不把预期失败作为 Console 错误输出。
            ResourceManager.ExceptionHandler = (_, __) => { };
        }

        [TearDown]
        public async Task TearDown()
        {
            try
            {
                if (module != null) await module.ShutdownAsync();
                provider?.CompletePending();
                for (int i = 0; i < 3; i++)
                {
                    await Task.Yield();
                }
                if (locator != null) Addressables.RemoveResourceLocator(locator);
                if (provider != null)
                {
                    Addressables.ResourceManager.ResourceProviders.Remove(provider);
                    UnityEngine.Object.DestroyImmediate(provider.Asset);
                }
            }
            finally
            {
                ResourceManager.ExceptionHandler = previousExceptionHandler;
                if (pump != null) EditorApplication.update -= pump;
            }
        }

        [Test, Description("普通加载直接返回资源，同一场景的同类型并发请求共享缓存和一次所有权。")]
        public async Task AutomaticLoadsShareSceneCacheAndPendingRequest()
        {
            var first = module.LoadAsync<TextAsset>(delayedAddress);
            var second = module.LoadAsync<TextAsset>(delayedAddress);
            await WaitFor(() => provider.HasPending);
            Assert.AreEqual(1, provider.Provides);
            provider.CompletePending();
            var asset = await first;
            Assert.AreSame(asset, await second);
            Assert.AreSame(asset, await module.LoadAsync<TextAsset>(delayedAddress));
            Assert.AreEqual("ShellGF resource test", asset.text);
            Assert.AreEqual(1, module.ActiveHandleCount);
            await module.ShutdownAsync();
            Assert.AreEqual(0, module.ActiveHandleCount);
            Assert.AreEqual(1, provider.Releases);
        }

        [Test, Description("场景卸载通知只释放自动登记的场景缓存，保留常驻缓存和模块独立持有的句柄。")]
        public async Task SceneUnloadPreservesPersistentCacheAndExplicitOwner()
        {
            await module.LoadAsync<TextAsset>(immediateAddress);
            var persistent = await module.LoadAsync<TextAsset>(immediateAddress, ResourceLifetime.Persistent);
            var independent = await module.LoadHandleAsync<TextAsset>(immediateAddress);
            Assert.AreEqual(3, module.ActiveHandleCount);
            NotifySceneUnloaded();
            Assert.AreEqual(2, module.ActiveHandleCount);
            Assert.IsFalse(independent.IsReleased);
            Assert.AreSame(persistent, await module.LoadAsync<TextAsset>(immediateAddress, ResourceLifetime.Persistent));
            Assert.AreEqual(2, module.ActiveHandleCount);
            independent.Dispose();
            Assert.AreEqual(0, provider.Releases);
            await module.LoadAsync<TextAsset>(immediateAddress);
            Assert.AreEqual(2, module.ActiveHandleCount);
            await module.ShutdownAsync();
            Assert.AreEqual(0, module.ActiveHandleCount);
            Assert.AreEqual(1, provider.Releases);
        }

        [Test, Description("场景卸载取消尚未完成的自动加载，晚到的底层结果仍被释放。")]
        public async Task SceneUnloadCancelsPendingAutomaticLoad()
        {
            var request = module.LoadAsync<TextAsset>(delayedAddress);
            await WaitFor(() => provider.HasPending);
            NotifySceneUnloaded();
            await ExpectException<OperationCanceledException>(async () => { await request; });
            Assert.AreEqual(0, module.PendingOperationCount);
            Assert.AreEqual(0, module.ActiveHandleCount);
            provider.CompletePending();
            await WaitFor(() => provider.Releases == 1);
            var next = await module.LoadAsync<TextAsset>(immediateAddress);
            Assert.AreEqual("ShellGF resource test", next.text);
            Assert.AreEqual(1, module.ActiveHandleCount);
        }

        [Test, Description("自动缓存不保留失败请求，下次加载同一地址会重新发起请求。")]
        public async Task FailedAutomaticLoadCanBeRequestedAgain()
        {
            await ExpectException<InvalidOperationException>(async () => { await module.LoadAsync<TextAsset>(failedAddress); });
            await ExpectException<InvalidOperationException>(async () => { await module.LoadAsync<TextAsset>(failedAddress); });
            Assert.AreEqual(2, provider.Provides);
            Assert.AreEqual(2, provider.Releases);
            Assert.AreEqual(0, module.ActiveHandleCount);
        }

        [Test, Description("资源引用入口直接返回预制体；独立实例分别随场景清理或模块关闭自动销毁。")]
        public async Task AutomaticInstancesFollowSceneAndPersistentLifetimes()
        {
            var previousScene = SceneManager.GetActiveScene();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            SceneManager.SetActiveScene(scene);
            GameObject parent = null;
            try
            {
                parent = EditorUtility.CreateGameObjectWithHideFlags("Automatic resource test", HideFlags.HideAndDontSave);
                SceneManager.MoveGameObjectToScene(parent, scene);
                var key = AssetDatabase.AssetPathToGUID("Assets/ShellGF/Prefabs/Audio/AudioSource.prefab");
                var reference = new AssetReferenceGameObject(key);
                var prefab = await module.LoadAsync<GameObject>(reference);
                Assert.IsTrue(PrefabUtility.IsPartOfPrefabAsset(prefab));
                var sceneInstance = await module.InstantiateAsync(reference, parent.transform);
                var secondSceneInstance = await module.InstantiateAsync(reference, parent.transform);
                Assert.AreNotSame(sceneInstance, secondSceneInstance);
                var persistentInstance = await module.InstantiateAsync(reference, lifetime: ResourceLifetime.Persistent);
                Assert.AreEqual(4, module.ActiveHandleCount);
                NotifySceneUnloaded();
                Assert.IsTrue(sceneInstance == null && secondSceneInstance == null);
                Assert.IsTrue(persistentInstance != null);
                Assert.AreEqual(1, module.ActiveHandleCount);
                await module.ShutdownAsync();
                Assert.IsTrue(persistentInstance == null);
                Assert.AreEqual(0, module.ActiveHandleCount);
            }
            finally
            {
                await module.ShutdownAsync();
                if (parent != null) UnityEngine.Object.DestroyImmediate(parent);
                SceneManager.SetActiveScene(previousScene);
                EditorSceneManager.CloseScene(scene, true);
            }
        }

        [Test, Description("加载成功后拥有一次引用；Dispose 释放一次，重复释放安全，释放后禁止访问。")]
        public async Task LoadsAssetAndReleasesExactlyOnce()
        {
            var handle = await module.LoadHandleAsync<TextAsset>(immediateAddress);
            Assert.AreEqual("ShellGF resource test", handle.Value.text);
            Assert.AreEqual(1, module.ActiveHandleCount);
            Assert.AreEqual(0, module.PendingOperationCount);
            handle.Dispose();
            handle.Dispose();
            Assert.AreEqual(1, provider.Releases);
            Assert.AreEqual(0, module.ActiveHandleCount);
            Assert.IsTrue(handle.IsReleased);
            Assert.Throws<ObjectDisposedException>(() => { var unused = handle.Value; });
        }

        [Test, Description("同地址两次加载分别拥有引用，释放其中一次不影响另一使用方。")]
        public async Task RepeatedAddressHasIndependentOwnership()
        {
            var first = await module.LoadHandleAsync<TextAsset>(immediateAddress);
            var second = await module.LoadHandleAsync<TextAsset>(immediateAddress);
            Assert.AreSame(first.Value, second.Value);
            Assert.AreEqual(1, provider.Provides);
            first.Dispose();
            Assert.AreEqual(0, provider.Releases);
            Assert.AreEqual("ShellGF resource test", second.Value.text);
            second.Dispose();
            Assert.AreEqual(1, provider.Releases);
        }

        [Test, Description("不存在的地址加载失败，不遗留资源句柄或等待计数。")]
        public async Task MissingAddressFailsWithoutLeaking()
        {
            await ExpectException<InvalidKeyException>(async () => { await module.LoadHandleAsync<TextAsset>(immediateAddress + "/missing"); });
            Assert.AreEqual(0, module.ActiveHandleCount);
            Assert.AreEqual(0, module.PendingOperationCount);
        }

        [Test, Description("地址存在但类型不匹配时报告失败，不调用资源提供器或遗留引用。")]
        public async Task WrongTypeFailsWithoutLeaking()
        {
            await ExpectException<InvalidKeyException>(async () => { await module.LoadHandleAsync<GameObject>(immediateAddress); });
            Assert.AreEqual(0, provider.Provides);
            Assert.AreEqual(0, module.ActiveHandleCount);
            Assert.AreEqual(0, module.PendingOperationCount);
        }

        [Test, Description("底层提供器失败时异常传给调用方，并归还失败操作的引用。")]
        public async Task ProviderFailureDoesNotLeak()
        {
            var error = await ExpectException<InvalidOperationException>(async () => { await module.LoadHandleAsync<TextAsset>(failedAddress); });
            Assert.AreSame(provider.Failure, error);
            Assert.AreEqual(1, provider.Provides);
            Assert.AreEqual(0, module.ActiveHandleCount);
            Assert.AreEqual(0, module.PendingOperationCount);
        }

        [Test, Description("实例化地址不存在时不遗留句柄。")]
        public async Task FailedInstantiationDoesNotLeak()
        {
            await ExpectException<InvalidKeyException>(async () => { await module.InstantiateHandleAsync(immediateAddress + "/missing"); });
            Assert.AreEqual(0, module.ActiveHandleCount);
            Assert.AreEqual(0, module.PendingOperationCount);
        }

        [Test, Description("关闭本模块不会释放另一个使用方持有的同地址资源。")]
        public async Task ShutdownDoesNotReleaseAnotherOwnersReference()
        {
            var other = new ResourceModule();
            try
            {
                await other.InitializeAsync();
                await module.LoadHandleAsync<TextAsset>(immediateAddress);
                var otherHandle = await other.LoadHandleAsync<TextAsset>(immediateAddress);
                await module.ShutdownAsync();
                Assert.AreEqual(0, provider.Releases);
                Assert.AreEqual("ShellGF resource test", otherHandle.Value.text);
                otherHandle.Dispose();
                Assert.AreEqual(1, provider.Releases);
            }
            finally { await other.ShutdownAsync(); }
        }

        [TestCase(null), TestCase(""), TestCase("   ")]
        [Description("空地址在调用 Addressables 前被拒绝。")]
        public async Task RejectsEmptyAddress(string address)
        {
            await ExpectException<ArgumentException>(async () => { await module.LoadHandleAsync<TextAsset>(address); });
            Assert.AreEqual(0, provider.Provides);
        }

        [Test, Description("加载前已取消时不发起底层请求。")]
        public async Task PreCanceledRequestDoesNotStartLoading()
        {
            using (var cancellation = new CancellationTokenSource())
            {
                cancellation.Cancel();
                await ExpectException<OperationCanceledException>(async () => { await module.LoadHandleAsync<TextAsset>(immediateAddress, cancellation.Token); });
            }
            Assert.AreEqual(0, provider.Provides);
            Assert.AreEqual(0, module.PendingOperationCount);
        }

        [Test, Description("加载中取消后不交付句柄，底层加载随后完成时仍会释放资源。")]
        public async Task CanceledLoadReleasesAfterUnderlyingCompletion()
        {
            using (var cancellation = new CancellationTokenSource())
            {
                var request = module.LoadHandleAsync<TextAsset>(delayedAddress, cancellation.Token);
                await WaitFor(() => provider.HasPending);
                cancellation.Cancel();
                await ExpectException<OperationCanceledException>(async () => { await request; });
            }
            Assert.AreEqual(0, module.PendingOperationCount);
            Assert.AreEqual(0, module.ActiveHandleCount);
            provider.CompletePending();
            await WaitFor(() => provider.Releases == 1);
        }

        [Test, Description("后台线程取消令牌时，模块仍在 Unity 主线程清理本次请求。")]
        public async Task BackgroundCancellationReturnsToMainThreadForCleanup()
        {
            using (var cancellation = new CancellationTokenSource())
            {
                var request = module.LoadHandleAsync<TextAsset>(delayedAddress, cancellation.Token);
                await WaitFor(() => provider.HasPending);
                await Task.Run(() => cancellation.Cancel());
                await ExpectException<OperationCanceledException>(async () => { await request; });
            }
            Assert.IsTrue(Cysharp.Threading.Tasks.PlayerLoopHelper.IsMainThread);
            Assert.AreEqual(0, module.PendingOperationCount);
            provider.CompletePending();
            await WaitFor(() => provider.Releases == 1);
        }

        [Test, Description("实例化中取消后，晚到的预制体引用和实例也会被回收。")]
        public async Task CanceledInstantiationReleasesLateInstance()
        {
            var preview = EditorSceneManager.NewPreviewScene();
            GameObject parent = null;
            try
            {
                parent = EditorUtility.CreateGameObjectWithHideFlags("Canceled resource test", HideFlags.HideAndDontSave);
                SceneManager.MoveGameObjectToScene(parent, preview);
                using (var cancellation = new CancellationTokenSource())
                {
                    var request = module.InstantiateHandleAsync(delayedPrefabAddress, parent.transform, cancellation.Token);
                    await WaitFor(() => provider.HasPending);
                    cancellation.Cancel();
                    await ExpectException<OperationCanceledException>(async () => { await request; });
                }
                provider.CompletePending();
                await WaitFor(() => provider.Releases == 1);
                Assert.AreEqual(0, parent.transform.childCount);
                Assert.AreEqual(0, module.ActiveHandleCount);
            }
            finally
            {
                provider.CompletePending();
                if (parent != null) UnityEngine.Object.DestroyImmediate(parent);
                EditorSceneManager.ClosePreviewScene(preview);
            }
        }

        [Test, Description("关闭释放所有未归还句柄，重复关闭与事后 Dispose 不会重复释放。")]
        public async Task ShutdownReleasesOutstandingHandles()
        {
            var first = await module.LoadHandleAsync<TextAsset>(immediateAddress);
            var second = await module.LoadHandleAsync<TextAsset>(immediateAddress);
            await module.ShutdownAsync();
            await module.ShutdownAsync();
            first.Dispose();
            second.Dispose();
            Assert.AreEqual(0, module.ActiveHandleCount);
            Assert.AreEqual(1, provider.Releases);
            Assert.IsTrue(first.IsReleased && second.IsReleased);
        }

        [Test, Description("任意次序归还句柄后，关闭仍按剩余句柄的获取逆序释放，重复归还不重复调用提供器。")]
        public async Task OutOfOrderDisposalPreservesReverseShutdownOrder()
        {
            var handles = new ResourceHandle<TextAsset>[4];
            for (int i = 0; i < handles.Length; i++)
            {
                string address = immediateAddress + "/order-" + i;
                locator.Add(address, new ResourceLocationBase(address, "order-" + i, provider.ProviderId, typeof(TextAsset)));
                handles[i] = await module.LoadHandleAsync<TextAsset>(address);
            }
            Assert.AreEqual(4, module.ActiveHandleCount);
            handles[1].Dispose();
            handles[3].Dispose();
            Assert.AreEqual(2, module.ActiveHandleCount);
            CollectionAssert.AreEqual(new[] { "order-1", "order-3" }, provider.ReleasedIds);

            await module.ShutdownAsync();
            foreach (var handle in handles) handle.Dispose();
            CollectionAssert.AreEqual(new[] { "order-1", "order-3", "order-2", "order-0" }, provider.ReleasedIds);
            Assert.AreEqual(0, module.ActiveHandleCount);
        }

        [Test, Description("模块关闭后拒绝再次初始化或加载；尚未初始化就关闭也安全。")]
        public async Task EnforcesSingleSessionAndStartupBoundaries()
        {
            await module.InitializeAsync();
            var fresh = new ResourceModule();
            await ExpectException<InvalidOperationException>(async () => { await fresh.LoadHandleAsync<TextAsset>(immediateAddress); });
            await fresh.ShutdownAsync();
            await fresh.ShutdownAsync();
            Assert.Throws<InvalidOperationException>(() => fresh.InitializeAsync());
            await module.ShutdownAsync();
            Assert.Throws<InvalidOperationException>(() => module.InitializeAsync());
            await ExpectException<InvalidOperationException>(async () => { await module.LoadHandleAsync<TextAsset>(immediateAddress); });
        }

        [Test, Description("真实 Addressables 预制体可加载、实例化、销毁和释放，操作隔离在预览场景。")]
        public async Task RealPrefabCanBeLoadedInstantiatedAndReleased()
        {
            var preview = EditorSceneManager.NewPreviewScene();
            GameObject parent = null;
            ResourceHandle<GameObject> prefab = null;
            ResourceHandle<GameObject> instance = null;
            try
            {
                parent = EditorUtility.CreateGameObjectWithHideFlags("ShellGF resource test", HideFlags.HideAndDontSave);
                SceneManager.MoveGameObjectToScene(parent, preview);
                var key = AssetDatabase.AssetPathToGUID("Assets/ShellGF/Prefabs/UI/MainMenuPanel.prefab");
                prefab = await module.LoadHandleAsync<GameObject>(key);
                Assert.IsTrue(PrefabUtility.IsPartOfPrefabAsset(prefab.Value));
                instance = await module.InstantiateHandleAsync(key, parent.transform);
                var clone = instance.Value;
                Assert.AreEqual(parent.transform, clone.transform.parent);
                Assert.AreNotSame(prefab.Value, clone);
                Assert.AreEqual(2, module.ActiveHandleCount);
                instance.Dispose();
                Assert.IsTrue(clone == null);
                Assert.AreEqual(1, module.ActiveHandleCount);
                prefab.Dispose();
                Assert.AreEqual(0, module.ActiveHandleCount);
            }
            finally
            {
                instance?.Dispose();
                prefab?.Dispose();
                if (parent != null) UnityEngine.Object.DestroyImmediate(parent);
                EditorSceneManager.ClosePreviewScene(preview);
            }
        }

        private void NotifySceneUnloaded()
        {
            // EditMode 不卸载用户当前场景，直接向模块交付同样的场景卸载通知。
            typeof(ResourceModule).GetMethod("OnSceneUnloaded", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(module, new object[] { SceneManager.GetActiveScene() });
        }

        private static async Task<T> ExpectException<T>(Func<Task> action) where T : Exception
        {
            try { await action(); }
            catch (T error) { return error; }
            throw new AssertionException("预期异常：" + typeof(T).Name);
        }

        private static async Task WaitFor(Func<bool> condition)
        {
            var deadline = DateTime.UtcNow.AddSeconds(5);
            while (!condition())
            {
                Assert.Less(DateTime.UtcNow, deadline, "等待资源操作超时。");
                await Task.Yield();
            }
        }

        private sealed class ResourceTestProvider : ResourceProviderBase
        {
            private readonly string id;
            private ProvideHandle? pending;
            public readonly TextAsset Asset = new TextAsset("ShellGF resource test");
            public readonly InvalidOperationException Failure = new InvalidOperationException("预期的提供器失败。");
            public int Provides { get; private set; }
            public int Releases { get; private set; }
            public readonly List<string> ReleasedIds = new List<string>();
            public bool HasPending => pending.HasValue;
            public override string ProviderId => id;

            public ResourceTestProvider(string id) { this.id = "ShellGFTestProvider-" + id; }
            public override Type GetDefaultType(IResourceLocation location) => location.ResourceType;
            public override void Provide(ProvideHandle handle)
            {
                Provides++;
                if (handle.Location.InternalId.StartsWith("delayed")) pending = handle;
                else if (handle.Location.InternalId == "failed") handle.Complete<TextAsset>(null, false, Failure);
                else handle.Complete(Asset, true, null);
            }
            public void CompletePending()
            {
                if (!pending.HasValue) return;
                var handle = pending.Value;
                pending = null;
                if (handle.Location.InternalId == "delayed-prefab")
                    handle.Complete(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ShellGF/Prefabs/UI/MainMenuPanel.prefab"), true, null);
                else handle.Complete(Asset, true, null);
            }
            public override void Release(IResourceLocation location, object asset)
            {
                Releases++;
                ReleasedIds.Add(location.InternalId);
            }
        }
    }
}
