using System;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using ShellGF.Runtime.Core;
using ShellGF.Tests.Support;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ShellGF.Tests.EditMode
{
    public sealed class GameBootstrapTests
    {
        private Scene preview;
        private BootstrapTestEntry entry;
        private UniTaskCompletionSource modulesReady;
        private UniTaskCompletionSource gameReady;

        [SetUp]
        public void SetUp()
        {
            modulesReady = new UniTaskCompletionSource();
            gameReady = new UniTaskCompletionSource();
            preview = EditorSceneManager.NewPreviewScene();
            var holder = new GameObject("BootstrapTest");
            SceneManager.MoveGameObjectToScene(holder, preview);
            entry = holder.AddComponent<BootstrapTestEntry>();
            var serialized = new SerializedObject(entry);
            serialized.FindProperty("persistAcrossScenes").boolValue = false;
            serialized.FindProperty("startAutomatically").boolValue = false;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        [TearDown]
        public void TearDown()
        {
            try
            {
                modulesReady.TrySetResult();
                gameReady.TrySetResult();
                if (entry != null) entry.ShutdownFrameworkAsync().GetAwaiter().GetResult();
            }
            finally
            {
                if (entry != null) UnityEngine.Object.DestroyImmediate(entry.gameObject);
                if (preview.IsValid()) EditorSceneManager.ClosePreviewScene(preview);
            }
        }

        [Test]
        public void RepeatedStartsShareModuleInitializationAndGamePreparation()
        {
            var module = new BootstrapTestModule(modulesReady.Task);
            entry.Module = module;
            entry.PrepareGame = () => gameReady.Task;
            entry.InitializeEntry();
            var first = entry.StartFrameworkAsync();
            var second = entry.StartFrameworkAsync();
            Assert.AreEqual(1, module.InitializationCount);
            Assert.AreEqual(0, entry.PreparationCount);

            modulesReady.TrySetResult();
            Assert.AreEqual(1, entry.PreparationCount);
            var third = entry.StartFrameworkAsync();
            Assert.AreEqual(UniTaskStatus.Pending, third.Status);
            gameReady.TrySetResult();
            first.GetAwaiter().GetResult();
            second.GetAwaiter().GetResult();
            third.GetAwaiter().GetResult();
            entry.StartFrameworkAsync().GetAwaiter().GetResult();
            Assert.AreEqual(1, entry.PreparationCount);

            entry.ShutdownFrameworkAsync().GetAwaiter().GetResult();
            Assert.Throws<InvalidOperationException>(() => entry.StartFrameworkAsync());
        }

        [Test]
        public void PreparationFailureIsSharedWithoutRepeatingPreparation()
        {
            entry.Module = new BootstrapTestModule(UniTask.CompletedTask);
            var error = new InvalidOperationException("预期的游戏准备失败");
            entry.PrepareGame = () => UniTask.FromException(error);
            entry.InitializeEntry();
            Assert.AreSame(error, Assert.Throws<InvalidOperationException>(() => entry.StartFrameworkAsync().GetAwaiter().GetResult()));
            Assert.AreSame(error, Assert.Throws<InvalidOperationException>(() => entry.StartFrameworkAsync().GetAwaiter().GetResult()));
            Assert.AreEqual(1, entry.PreparationCount);
        }

        private sealed class BootstrapTestModule : IFrameworkModule
        {
            private readonly UniTask initialization;
            public int InitializationCount { get; private set; }
            public BootstrapTestModule(UniTask initialization) => this.initialization = initialization;
            public UniTask InitializeAsync() { InitializationCount++; return initialization; }
            public UniTask ShutdownAsync() => UniTask.CompletedTask;
        }
    }
}
