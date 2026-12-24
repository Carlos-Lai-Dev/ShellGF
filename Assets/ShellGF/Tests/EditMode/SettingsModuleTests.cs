using System;
using System.Collections.Generic;
using System.IO;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using ShellGF.Runtime.Core;
using ShellGF.Runtime.Settings;
using UnityEngine;

namespace ShellGF.Tests.EditMode
{
    public sealed class SettingsModuleTests
    {
        private string directory;
        private string filePath;

        [SetUp]
        public void SetUp()
        {
            directory = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Temp", "ShellGF.SettingsTests", Guid.NewGuid().ToString("N")));
            Directory.CreateDirectory(directory);
            filePath = Path.Combine(directory, "nested", "settings.json");
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }

        [Test]
        [Description("首次启动使用自定义默认值；加载与关闭不会隐式创建设置文件。")]
        public void MissingFileUsesDefaultsWithoutWritingOnShutdown()
        {
            var module = new SettingsModule(filePath, new UserSettings(0.8f, 0.6f, 0.4f));
            var host = new FrameworkHost();
            host.Register(module);
            Finish(host.StartAsync());
            AssertVolumes(module.Current, 0.8f, 0.6f, 0.4f);
            Assert.IsTrue(module.HasUnsavedChanges);
            module.SetMasterVolume(0.3f);
            Finish(host.ShutdownAsync());
            Assert.IsFalse(File.Exists(filePath));
            Assert.IsFalse(module.IsInitialized);
        }

        [Test]
        [Description("保存并重新创建模块，音量、禁用开关、窗口模式和分辨率均保留；单项音量修改不丢失新设置。")]
        public void SavesAndReplacesFileAcrossSessions()
        {
            var first = Open();
            first.Update(new UserSettings(0.2f, 0.3f, 0.4f, false, false, false, DisplayResolution.R1280x720));
            first.Save();
            Assert.IsFalse(first.HasUnsavedChanges);
            first.SetMusicVolume(0.7f);
            first.Save();
            Assert.IsEmpty(Directory.GetFiles(Path.GetDirectoryName(filePath), "*.tmp"));
            Finish(first.ShutdownAsync());

            var second = Open();
            AssertVolumes(second.Current, 0.2f, 0.7f, 0.4f);
            Assert.IsFalse(second.Current.MusicEnabled);
            Assert.IsFalse(second.Current.SoundEnabled);
            Assert.IsFalse(second.Current.FullScreen);
            Assert.AreEqual(DisplayResolution.R1280x720, second.Current.Resolution);
            Assert.IsFalse(second.HasUnsavedChanges);
            Finish(second.ShutdownAsync());
        }

        [Test]
        [Description("恢复自定义默认值会通知订阅者，保存后下次启动仍是默认值。")]
        public void ResetsToCustomDefaultsAndPersistsThem()
        {
            var module = new SettingsModule(filePath, new UserSettings(0.9f, 0.8f, 0.7f));
            Finish(module.InitializeAsync());
            module.Update(new UserSettings(0f, 0f, 0f));
            module.Save();
            int changes = 0;
            module.Changed += _ => changes++;
            module.ResetToDefaults();
            Assert.AreEqual(1, changes);
            Assert.IsTrue(module.HasUnsavedChanges);
            AssertVolumes(module.Current, 0.9f, 0.8f, 0.7f);
            module.Save();
            Finish(module.ShutdownAsync());

            var next = Open();
            AssertVolumes(next.Current, 0.9f, 0.8f, 0.7f);
            Finish(next.ShutdownAsync());
        }

        [Test]
        [Description("只对实际变化发出通知，旧快照保持原值，单项修改不影响其他音量。")]
        public void NotifiesOnlyOnChangesAndKeepsSnapshotsStable()
        {
            var module = Open();
            module.Save();
            var snapshot = module.Current;
            int changes = 0;
            UserSettings notified = null;
            module.Changed += value => { changes++; notified = value; };
            module.Update(new UserSettings());
            Assert.AreEqual(0, changes);
            Assert.IsFalse(module.HasUnsavedChanges);
            module.SetMasterVolume(0.2f);
            module.SetMusicVolume(0.3f);
            module.SetSoundVolume(0.4f);
            Assert.AreEqual(3, changes);
            Assert.AreSame(module.Current, notified);
            AssertVolumes(module.Current, 0.2f, 0.3f, 0.4f);
            AssertVolumes(snapshot, 1f, 1f, 1f);
            Finish(module.ShutdownAsync());
        }

        [TestCase("not json")]
        [TestCase("{\"masterVolume\":-0.1}")]
        [TestCase("{\"musicVolume\":2}")]
        [TestCase("{\"resolution\":-1}")]
        [TestCase("{\"resolution\":999}")]
        [Description("损坏、音量或分辨率无效时，警告并回退默认值，保留原文件直到显式保存。")]
        public void InvalidFilesFallBackWithoutOverwriting(string content)
        {
            WriteFile(content);
            var warnings = new List<string>();
            Application.LogCallback capture = (message, stack, type) =>
            {
                if (type == LogType.Warning) warnings.Add(message);
            };
            Application.logMessageReceived += capture;
            try
            {
                var module = Open();
                AssertVolumes(module.Current, 1f, 1f, 1f);
                Assert.AreEqual(DisplayResolution.R1920x1080, module.Current.Resolution);
                Assert.IsTrue(module.HasUnsavedChanges);
                Assert.AreEqual(1, warnings.Count);
                StringAssert.Contains("无法读取用户设置，已使用默认值", warnings[0]);
                StringAssert.Contains(filePath, warnings[0]);
                StringAssert.Contains("原因：", warnings[0]);
                Assert.AreEqual(content, File.ReadAllText(filePath));
                Finish(module.ShutdownAsync());
                Assert.AreEqual(content, File.ReadAllText(filePath));
            }
            finally
            {
                Application.logMessageReceived -= capture;
            }
        }

        [TestCase("{}", 0.9f)]
        [TestCase("{\"masterVolume\":0.2}", 0.2f)]
        [Description("文件缺少设置字段时，保留游戏提供的对应默认值。")]
        public void MissingVolumeFieldsUseGameDefaults(string content, float masterVolume)
        {
            WriteFile(content);
            var module = new SettingsModule(filePath, new UserSettings(0.9f, 0.8f, 0.7f));
            Finish(module.InitializeAsync());
            AssertVolumes(module.Current, masterVolume, 0.8f, 0.7f);
            Assert.IsFalse(module.HasUnsavedChanges);
            Finish(module.ShutdownAsync());
        }

        [Test]
        [Description("目标文件被独占时保存失败，原内容与未保存标记保留，释放占用后可重试。")]
        public void FailedReplacePreservesPreviousFileAndAllowsRetry()
        {
            var module = Open();
            module.Save();
            string original = File.ReadAllText(filePath);
            module.SetMasterVolume(0.4f);
            using (var locked = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                Assert.Throws<IOException>(() => module.Save());
            }
            Assert.AreEqual(original, File.ReadAllText(filePath));
            Assert.IsTrue(module.HasUnsavedChanges);
            Assert.IsEmpty(Directory.GetFiles(Path.GetDirectoryName(filePath), "*.tmp"));
            module.Save();
            Assert.IsFalse(module.HasUnsavedChanges);
            Finish(module.ShutdownAsync());
            var next = Open();
            Assert.AreEqual(0.4f, next.Current.MasterVolume);
            Finish(next.ShutdownAsync());
        }

        [TestCase(-0.1f)]
        [TestCase(1.1f)]
        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        [TestCase(float.NegativeInfinity)]
        [Description("拒绝越界、NaN 和无穷音量，不改变当前设置或发出通知。")]
        public void InvalidUpdatesDoNotMutateSettings(float value)
        {
            var module = Open();
            int changes = 0;
            module.Changed += _ => changes++;
            Assert.Throws<ArgumentOutOfRangeException>(() => module.SetMasterVolume(value));
            Assert.Throws<ArgumentOutOfRangeException>(() => module.SetMusicVolume(value));
            Assert.Throws<ArgumentOutOfRangeException>(() => module.SetSoundVolume(value));
            AssertVolumes(module.Current, 1f, 1f, 1f);
            Assert.AreEqual(0, changes);
            Finish(module.ShutdownAsync());
        }

        [TestCase(-1)]
        [TestCase(999)]
        [Description("无效分辨率不能修改设置、改变保存标记或发出通知。")]
        public void InvalidResolutionDoesNotMutateSettings(int value)
        {
            var module = Open();
            module.Save();
            var snapshot = module.Current;
            int changes = 0;
            module.Changed += _ => changes++;
            Assert.Throws<ArgumentOutOfRangeException>(() => module.SetResolution((DisplayResolution)value));
            Assert.AreSame(snapshot, module.Current);
            Assert.IsFalse(module.HasUnsavedChanges);
            Assert.AreEqual(0, changes);
            Finish(module.ShutdownAsync());
        }

        [TestCase(-1)]
        [TestCase(999)]
        [Description("无效语言不能修改设置、改变保存标记或发出通知。")]
        public void InvalidLanguageDoesNotMutateSettings(int value)
        {
            var module = Open();
            module.Save();
            var snapshot = module.Current;
            int changes = 0;
            module.Changed += _ => changes++;
            Assert.Throws<ArgumentOutOfRangeException>(() => module.SetLanguage((Language)value));
            Assert.AreSame(snapshot, module.Current);
            Assert.IsFalse(module.HasUnsavedChanges);
            Assert.AreEqual(0, changes);
            Finish(module.ShutdownAsync());
        }

        [Test, Description("枚举新增或保留非连续编号后，所有实际定义的设置值均能通过校验。")]
        public void AcceptsEveryDefinedSettingEnumValue()
        {
            foreach (var resolution in (DisplayResolution[])Enum.GetValues(typeof(DisplayResolution)))
                Assert.AreEqual(resolution, new UserSettings(resolution: resolution).Resolution);
            foreach (var language in (Language[])Enum.GetValues(typeof(Language)))
                Assert.AreEqual(language, new UserSettings(language: language).Language);
        }

        [Test]
        [Description("重复初始化不重载；关闭前后拒绝无效操作。")]
        public void EnforcesLifecycleBoundaries()
        {
            var module = new SettingsModule(filePath);
            Assert.Throws<InvalidOperationException>(() => { var unused = module.Current; });
            Assert.Throws<InvalidOperationException>(() => module.Save());
            Assert.IsFalse(module.IsInitialized);
            Assert.IsFalse(File.Exists(filePath));
            Finish(module.InitializeAsync());
            module.SetMasterVolume(0.2f);
            Finish(module.InitializeAsync());
            Assert.AreEqual(0.2f, module.Current.MasterVolume);
            Assert.Throws<ArgumentNullException>(() => module.Update(null));
            Finish(module.ShutdownAsync());
            Finish(module.ShutdownAsync());
            Assert.Throws<InvalidOperationException>(() => Finish(module.InitializeAsync()));
            Assert.Throws<InvalidOperationException>(() => module.SetMusicVolume(0.3f));
            Assert.Throws<InvalidOperationException>(() => module.Save());
        }

        private SettingsModule Open()
        {
            var module = new SettingsModule(filePath);
            Finish(module.InitializeAsync());
            return module;
        }

        private void WriteFile(string content)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(filePath));
            File.WriteAllText(filePath, content);
        }

        private static void Finish(UniTask task)
        {
            Assert.AreNotEqual(UniTaskStatus.Pending, task.Status, "设置操作意外停留在等待状态。");
            task.GetAwaiter().GetResult();
        }

        private static void AssertVolumes(UserSettings values, float master, float music, float sound)
        {
            Assert.AreEqual(master, values.MasterVolume);
            Assert.AreEqual(music, values.MusicVolume);
            Assert.AreEqual(sound, values.SoundVolume);
        }
    }
}
