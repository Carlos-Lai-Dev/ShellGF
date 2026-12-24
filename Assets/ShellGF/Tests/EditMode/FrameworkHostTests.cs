using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using ShellGF.Runtime.Core;

namespace ShellGF.Tests.EditMode
{
    public sealed class FrameworkHostTests
    {
        [Test]
        [Description("按注册顺序初始化，反向清理，重复调用不重复执行。")]
        public void StartsInOrderAndShutsDownInReverseWithoutRepeating()
        {
            var trace = new List<string>();
            var host = new FrameworkHost();
            host.Register(new HostTestModule("A", trace));
            host.Register(new HostTestModule("B", trace));

            Finish(host.StartAsync());
            Finish(host.StartAsync());
            Assert.AreEqual(FrameworkState.Running, host.State);
            Assert.AreEqual(2, host.ActiveModuleCount);
            Finish(host.ShutdownAsync());
            Finish(host.ShutdownAsync());

            CollectionAssert.AreEqual(new[] { "init:A", "init:B", "stop:B", "stop:A" }, trace);
            Assert.AreEqual(FrameworkState.Stopped, host.State);
            Assert.AreEqual(0, host.ActiveModuleCount);
        }

        [Test, Description("启动错误直接返回，不自动回退；显式关闭时释放已启动和部分初始化的模块。")]
        public void StartupErrorPropagatesUntilExplicitShutdown()
        {
            var trace = new List<string>();
            var host = new FrameworkHost();
            host.Register(new HostTestModule("A", trace));
            host.Register(new HostTestModule("B", trace, () => throw new InvalidOperationException("init failed")));
            host.Register(new HostTestModule("C", trace));
            var error = Assert.Throws<InvalidOperationException>(() => Finish(host.StartAsync()));
            Assert.AreEqual("init failed", error.Message);
            CollectionAssert.AreEqual(new[] { "init:A", "init:B" }, trace);
            Assert.AreEqual(2, host.ActiveModuleCount);
            Finish(host.ShutdownAsync());
            CollectionAssert.AreEqual(new[] { "init:A", "init:B", "stop:B", "stop:A" }, trace);
            Assert.AreEqual(FrameworkState.Stopped, host.State);
            Assert.AreEqual(0, host.ActiveModuleCount);
        }

        [Test, Description("关闭错误直接返回原异常，不聚合异常或自动继续执行其他模块。")]
        public void ShutdownErrorPropagatesWithoutAggregation()
        {
            var trace = new List<string>();
            var host = new FrameworkHost();
            host.Register(new HostTestModule("A", trace));
            host.Register(new HostTestModule("B", trace, stop: () => throw new InvalidOperationException("cleanup failed")));
            host.Register(new HostTestModule("C", trace));
            Finish(host.StartAsync());
            var error = Assert.Throws<InvalidOperationException>(() => Finish(host.ShutdownAsync()));
            Assert.AreEqual("cleanup failed", error.Message);
            Assert.Throws<InvalidOperationException>(() => Finish(host.ShutdownAsync()));
            CollectionAssert.AreEqual(new[] { "init:A", "init:B", "init:C", "stop:C", "stop:B" }, trace);
            Assert.AreEqual(1, host.ActiveModuleCount);
        }

        [Test, Description("启动失败后的显式关闭等待当前模块清理，不重复执行清理。")]
        public void ShutdownAfterFailedStartupWaitsForCleanup()
        {
            var trace = new List<string>();
            var cleanupGate = new UniTaskCompletionSource();
            var host = new FrameworkHost();
            host.Register(new HostTestModule("A", trace));
            host.Register(new HostTestModule("B", trace, () => throw new InvalidOperationException("init failed"), () => cleanupGate.Task));
            var start = host.StartAsync();
            Assert.Throws<InvalidOperationException>(() => Finish(start));
            var stop = host.ShutdownAsync();
            Assert.AreEqual(UniTaskStatus.Pending, stop.Status);
            CollectionAssert.AreEqual(new[] { "init:A", "init:B", "stop:B" }, trace);
            cleanupGate.TrySetResult();
            Finish(stop);
            CollectionAssert.AreEqual(new[] { "init:A", "init:B", "stop:B", "stop:A" }, trace);
            Assert.AreEqual(FrameworkState.Stopped, host.State);
        }

        [Test]
        [Description("并发调用共享一次启动和一次清理的结果。")]
        public void ConcurrentCallersShareOneStartupAndOneShutdown()
        {
            var trace = new List<string>();
            var startGate = new UniTaskCompletionSource();
            var stopGate = new UniTaskCompletionSource();
            var host = new FrameworkHost();
            host.Register(new HostTestModule("A", trace, () => startGate.Task, () => stopGate.Task));

            var firstStart = host.StartAsync();
            var secondStart = host.StartAsync();
            startGate.TrySetResult();
            Finish(firstStart);
            Finish(secondStart);

            var firstStop = host.ShutdownAsync();
            var secondStop = host.ShutdownAsync();
            Assert.AreEqual(UniTaskStatus.Pending, firstStop.Status);
            Assert.AreEqual(UniTaskStatus.Pending, secondStop.Status);
            stopGate.TrySetResult();
            Finish(firstStop);
            Finish(secondStop);
            CollectionAssert.AreEqual(new[] { "init:A", "stop:A" }, trace);
        }

        [Test, Description("启动和显式关闭各自报告原错误，不合并成多层异常。")]
        public void StartupAndShutdownReportTheirOwnErrors()
        {
            var trace = new List<string>();
            var host = new FrameworkHost();
            host.Register(new HostTestModule("A", trace));
            host.Register(new HostTestModule("B", trace, () => throw new InvalidOperationException("B init"), () => throw new InvalidOperationException("B cleanup")));
            Assert.AreEqual("B init", Assert.Throws<InvalidOperationException>(() => Finish(host.StartAsync())).Message);
            Assert.AreEqual("B cleanup", Assert.Throws<InvalidOperationException>(() => Finish(host.ShutdownAsync())).Message);
            CollectionAssert.AreEqual(new[] { "init:A", "init:B", "stop:B" }, trace);
        }

        [Test]
        [Description("拒绝空模块、重复实例、启动后注册和同一 Host 的再次启动。")]
        public void EnforcesRegistrationAndSingleSessionBoundaries()
        {
            var host = new FrameworkHost();
            var module = new HostTestModule("A", new List<string>());
            Assert.Throws<ArgumentNullException>(() => host.Register(null));
            host.Register(module);
            Assert.Throws<InvalidOperationException>(() => host.Register(module));
            Finish(host.StartAsync());
            Assert.Throws<InvalidOperationException>(() => host.Register(new HostTestModule("B", new List<string>())));
            Finish(host.ShutdownAsync());
            Assert.Throws<InvalidOperationException>(() => host.StartAsync());
        }

        [Test]
        [Description("尚未启动就关闭时，不初始化模块，也不执行模块清理。")]
        public void ShutdownBeforeStartupDoesNotInitializeOrReleaseModules()
        {
            var trace = new List<string>();
            var host = new FrameworkHost();
            host.Register(new HostTestModule("A", trace));
            Finish(host.ShutdownAsync());
            Finish(host.ShutdownAsync());
            Assert.IsEmpty(trace);
            Assert.AreEqual(FrameworkState.Stopped, host.State);
            Assert.Throws<InvalidOperationException>(() => host.StartAsync());
        }

        [Test, Description("只更新已运行的模块，普通模块不需要逐帧接口；更新顺序和注册顺序一致。")]
        public void UpdatesRunningModulesInRegistrationOrderAndStopsAfterShutdown()
        {
            var trace = new List<string>();
            var timeSteps = new List<float>();
            var host = new FrameworkHost();
            host.Register(new HostUpdatingTestModule("A", trace, (delta, unscaled) =>
            {
                trace.Add("update:A");
                timeSteps.Add(delta);
                timeSteps.Add(unscaled);
            }));
            host.Register(new HostTestModule("B", trace));
            host.Register(new HostUpdatingTestModule("C", trace, (delta, unscaled) =>
            {
                trace.Add("update:C");
                timeSteps.Add(delta);
                timeSteps.Add(unscaled);
            }));
            host.Update(0.1f, 0.2f);
            Assert.IsEmpty(trace);
            Finish(host.StartAsync());
            trace.Clear();
            host.Update(0.1f, 0.2f);
            CollectionAssert.AreEqual(new[] { "update:A", "update:C" }, trace);
            CollectionAssert.AreEqual(new[] { 0.1f, 0.2f, 0.1f, 0.2f }, timeSteps);
            Finish(host.ShutdownAsync());
            trace.Clear();
            host.Update(0.1f, 0.2f);
            Assert.IsEmpty(trace);
        }

        [TestCase(false)]
        [TestCase(true)]
        [Description("更新回调发起正常关闭后，无论关闭同步完成还是仍在等待，本帧剩余模块都不再更新。")]
        public void ShutdownDuringUpdateStopsRemainingDispatch(bool waitForShutdown)
        {
            var trace = new List<string>();
            var host = new FrameworkHost();
            var gate = new UniTaskCompletionSource();
            UniTask shutdown = UniTask.CompletedTask;
            host.Register(new HostUpdatingTestModule("A", trace, (_, __) =>
            {
                trace.Add("update:A");
                shutdown = host.ShutdownAsync();
            }));
            host.Register(new HostUpdatingTestModule("B", trace, (_, __) => trace.Add("update:B")));
            if (waitForShutdown) host.Register(new HostTestModule("Gate", trace, stop: () => gate.Task));
            Finish(host.StartAsync());
            trace.Clear();
            try
            {
                host.Update(0.1f, 0.2f);
                CollectionAssert.Contains(trace, "update:A");
                CollectionAssert.DoesNotContain(trace, "update:B");
                Assert.AreEqual(waitForShutdown ? FrameworkState.Stopping : FrameworkState.Stopped, host.State);
                int count = trace.Count;
                host.Update(0.1f, 0.2f);
                Assert.AreEqual(count, trace.Count);
            }
            finally
            {
                gate.TrySetResult();
                Finish(shutdown);
            }
            Assert.AreEqual(FrameworkState.Stopped, host.State);
            Assert.AreEqual(0, host.ActiveModuleCount);
        }

        [Test, Description("初始化期间不分发更新；暂停时仍传递真实时间。")]
        public void WaitsForInitializationAndForwardsUnscaledTimeWhilePaused()
        {
            var gate = new UniTaskCompletionSource();
            var host = new FrameworkHost();
            int updates = 0;
            host.Register(new HostUpdatingTestModule("A", new List<string>(), (delta, unscaled) =>
            {
                updates++;
                Assert.AreEqual(0f, delta);
                Assert.AreEqual(0.25f, unscaled);
            }, () => gate.Task));
            var start = host.StartAsync();
            host.Update(0f, 0.25f);
            Assert.AreEqual(0, updates);
            gate.TrySetResult();
            Finish(start);
            host.Update(0f, 0.25f);
            Assert.AreEqual(1, updates);
            Finish(host.ShutdownAsync());
        }

        private static void Finish(UniTask task)
        {
            Assert.AreNotEqual(UniTaskStatus.Pending, task.Status, "测试操作意外停留在等待状态。");
            task.GetAwaiter().GetResult();
        }

        private sealed class HostUpdatingTestModule : HostTestModule, IFrameworkUpdateModule
        {
            private readonly Action<float, float> update;

            public HostUpdatingTestModule(string name, List<string> trace, Action<float, float> update,
                Func<UniTask> initialize = null) : base(name, trace, initialize)
            {
                this.update = update;
            }

            public void OnUpdate(float deltaTime, float unscaledDeltaTime) => update(deltaTime, unscaledDeltaTime);
        }

        private class HostTestModule : IFrameworkModule
        {
            private readonly string name;
            private readonly List<string> trace;
            private readonly Func<UniTask> initialize;
            private readonly Func<UniTask> stop;

            public HostTestModule(string name, List<string> trace,
                Func<UniTask> initialize = null, Func<UniTask> stop = null)
            {
                this.name = name;
                this.trace = trace;
                this.initialize = initialize;
                this.stop = stop;
            }

            public UniTask InitializeAsync()
            {
                trace.Add("init:" + name);
                return initialize == null ? UniTask.CompletedTask : initialize();
            }

            public UniTask ShutdownAsync()
            {
                trace.Add("stop:" + name);
                return stop == null ? UniTask.CompletedTask : stop();
            }
        }
    }
}
