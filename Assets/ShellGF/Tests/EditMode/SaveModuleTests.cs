using System;
using System.Collections.Generic;
using System.IO;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using ShellGF.Runtime.Saving;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ShellGF.Tests.EditMode
{
    public sealed class SaveModuleTests
    {
        private string directory;
        private SaveTestRoot currentData;
        private SaveTestSubData profile;
        private SaveTestRoot defaults;
        private SaveTestSubData defaultProfile;
        private readonly List<SaveModule<SaveTestRoot>> modules = new List<SaveModule<SaveTestRoot>>();

        [SetUp]
        public void SetUp()
        {
            directory = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Temp", "ShellGF.SaveTests", Guid.NewGuid().ToString("N")));
            profile = ScriptableObject.CreateInstance<SaveTestSubData>();
            currentData = ScriptableObject.CreateInstance<SaveTestRoot>();
            defaults = ScriptableObject.CreateInstance<SaveTestRoot>();
            defaultProfile = ScriptableObject.CreateInstance<SaveTestSubData>();
            var initial = new SerializedObject(defaults);
            initial.FindProperty("profile").objectReferenceValue = defaultProfile;
            initial.ApplyModifiedPropertiesWithoutUndo();
            var serialized = new SerializedObject(currentData);
            serialized.FindProperty("profile").objectReferenceValue = profile;
            serialized.FindProperty("defaults").objectReferenceValue = defaults;
            // 固定密钥仅用于测试夹具，正式资产在编辑器用 CSPRNG 独立生成。
            var key = new byte[64];
            for (int index = 0; index < key.Length; index++) key[index] = (byte)(index + 1);
            serialized.FindProperty("encryptionKey").stringValue = Convert.ToBase64String(key);
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var module in modules) Finish(module.ShutdownAsync());
            modules.Clear();
            Object.DestroyImmediate(currentData);
            Object.DestroyImmediate(profile);
            Object.DestroyImmediate(defaults);
            Object.DestroyImmediate(defaultProfile);
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }

        [Test]
        public void UsesProvidedSoAndNewGameRestoresFromSeparateDefaults()
        {
            var module = Open();
            Assert.AreSame(currentData, module.Current);
            Assert.AreSame(profile, module.Current.Profile);
            module.Current.Profile.coins = 500;
            Assert.AreEqual(0, defaultProfile.coins);
            module.NewGame();
            Assert.AreSame(currentData, module.Current);
            Assert.AreSame(profile, module.Current.Profile);
            Assert.AreEqual(0, module.Current.Profile.coins);
            Finish(module.ShutdownAsync());
            Assert.IsTrue(currentData != null && profile != null);
            Assert.IsFalse(Directory.Exists(directory));
        }

        [Test]
        public void WholeSaveRoundTripsAcrossSessionsAndRotatesPreviousBytes()
        {
            var first = Open();
            first.Current.Profile.level = 5;
            first.Current.Profile.coins = 300;
            first.Save();
            var initialBytes = File.ReadAllBytes(first.FilePath);
            Assert.AreEqual((byte)'S', initialBytes[0]);
            first.Save();
            CollectionAssert.AreNotEqual(initialBytes, File.ReadAllBytes(first.FilePath));
            CollectionAssert.AreEqual(initialBytes, File.ReadAllBytes(first.FilePath + ".bak"));
            Finish(first.ShutdownAsync());
            var second = Open();
            Assert.AreEqual(0, profile.coins);
            var currentProfile = second.Current.Profile;
            Assert.IsTrue(second.Load());
            Assert.AreSame(currentData, second.Current);
            Assert.AreSame(currentProfile, second.Current.Profile);
            Assert.AreEqual(5, second.Current.Profile.level);
            Assert.AreEqual(300, second.Current.Profile.coins);
            Assert.AreEqual(0, defaultProfile.coins);
            Assert.IsEmpty(Directory.GetFiles(directory, "*.tmp"));
        }

        [TestCase(0)]
        [TestCase(5)]
        [TestCase(25)]
        public void ModifiedHeaderIvOrCiphertextDoesNotChangeCurrentOrOverwriteFiles(int index)
        {
            var module = Open();
            module.Save();
            module.Current.Profile.coins = 10;
            module.Save();
            string path = module.FilePath;
            var backup = File.ReadAllBytes(path + ".bak");
            var damaged = File.ReadAllBytes(path);
            damaged[index] ^= 1;
            File.WriteAllBytes(path, damaged);
            var current = module.Current;
            module.Current.Profile.coins = 99;
            Assert.Throws<InvalidDataException>(() => module.Load());
            Assert.AreSame(current, module.Current);
            Assert.AreEqual(99, module.Current.Profile.coins);
            Assert.Throws<InvalidDataException>(() => module.Save());
            CollectionAssert.AreEqual(damaged, File.ReadAllBytes(path));
            CollectionAssert.AreEqual(backup, File.ReadAllBytes(path + ".bak"));
        }

        [Test]
        public void ModifiedTagAndTruncatedFilesAreRejected()
        {
            var module = Open();
            module.Save();
            string path = module.FilePath;
            var file = File.ReadAllBytes(path);
            file[file.Length - 1] ^= 1;
            File.WriteAllBytes(path, file);
            Assert.Throws<InvalidDataException>(() => module.Load());
            File.WriteAllBytes(path, new byte[10]);
            Assert.Throws<InvalidDataException>(() => module.Load());
        }

        [Test]
        public void SubDataValuesRoundTripWithoutBusinessRangeChecks()
        {
            var module = Open();
            module.Current.Profile.level = 0;
            module.Current.Profile.health = module.Current.Profile.maxHealth + 1;
            module.Current.Profile.coins = -10;
            module.Save();
            module.NewGame();
            Assert.IsTrue(module.Load());
            Assert.AreEqual(0, module.Current.Profile.level);
            Assert.AreEqual(module.Current.Profile.maxHealth + 1, module.Current.Profile.health);
            Assert.AreEqual(-10, module.Current.Profile.coins);
        }

        [Test]
        public void RestoreBackupPreservesDamagedOriginalAndKeepsBackup()
        {
            var module = Open();
            module.Current.Profile.coins = 20;
            module.Save();
            module.Current.Profile.coins = 40;
            module.Save();
            string path = module.FilePath;
            var backup = File.ReadAllBytes(path + ".bak");
            var damaged = new byte[] { 1, 2, 3 };
            File.WriteAllBytes(path, damaged);
            Assert.IsTrue(module.RestoreBackup());
            Assert.AreEqual(20, module.Current.Profile.coins);
            CollectionAssert.AreEqual(backup, File.ReadAllBytes(path));
            CollectionAssert.AreEqual(backup, File.ReadAllBytes(path + ".bak"));
            var archives = Directory.GetFiles(directory, "*.before-restore.*");
            Assert.AreEqual(1, archives.Length);
            CollectionAssert.AreEqual(damaged, File.ReadAllBytes(archives[0]));
            module.Current.Profile.coins = 30;
            module.Save();
            Assert.IsTrue(module.Load());
            Assert.AreEqual(30, module.Current.Profile.coins);
        }

        [Test]
        public void LockedFileReportsFailureWithoutChangingFiles()
        {
            var module = Open();
            module.Save();
            string path = module.FilePath;
            var original = File.ReadAllBytes(path);
            using (new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                Assert.Throws<IOException>(() => module.Save());
            CollectionAssert.AreEqual(original, File.ReadAllBytes(path));
            Assert.IsFalse(module.HasBackup());
            Assert.IsEmpty(Directory.GetFiles(directory, "*.tmp"));
        }

        [Test]
        public void VersionMismatchDoesNotChangeCurrentOrOverwriteFile()
        {
            var first = Open();
            first.Save();
            var original = File.ReadAllBytes(first.FilePath);
            Finish(first.ShutdownAsync());
            var serialized = new SerializedObject(currentData);
            serialized.FindProperty("version").intValue = 2;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            var second = Open();
            var current = second.Current;
            Assert.Throws<NotSupportedException>(() => second.Load());
            Assert.AreSame(current, second.Current);
            Assert.Throws<NotSupportedException>(() => second.Save());
            CollectionAssert.AreEqual(original, File.ReadAllBytes(second.FilePath));
        }

        [Test]
        public void DifferentEncryptionKeyCannotReadOrOverwriteExistingSave()
        {
            var first = Open();
            first.Save();
            string path = first.FilePath;
            var original = File.ReadAllBytes(path);
            Finish(first.ShutdownAsync());
            var serialized = new SerializedObject(currentData);
            var key = Convert.FromBase64String(serialized.FindProperty("encryptionKey").stringValue);
            key[32] ^= 1;
            serialized.FindProperty("encryptionKey").stringValue = Convert.ToBase64String(key);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            var second = Open();
            var current = second.Current;
            Assert.Throws<InvalidDataException>(() => second.Load());
            Assert.Throws<InvalidDataException>(() => second.Save());
            Assert.AreSame(current, second.Current);
            CollectionAssert.AreEqual(original, File.ReadAllBytes(path));
        }

        [Test]
        public void MissingSaveAndBackupDoNotChangeCurrentData()
        {
            var module = Open();
            module.NewGame();
            var current = module.Current;
            Assert.IsFalse(module.Load());
            Assert.IsFalse(module.RestoreBackup());
            Assert.AreSame(current, module.Current);
        }

        [Test]
        [Description("总存档使用 SaveData 基类字段时，仍按实际子 SO 类型保存和读取全部字段。")]
        public void BaseTypedFieldLoadsConcreteDataWithoutReplacingReferences()
        {
            var template = ScriptableObject.CreateInstance<PolymorphicSaveRoot>();
            var data = ScriptableObject.CreateInstance<PolymorphicSaveRoot>();
            template.profile = defaultProfile;
            data.profile = profile;
            ConfigurePolymorphicSaveRoot(data, template);
            var module = new SaveModule<PolymorphicSaveRoot>(data, directory);
            try
            {
                defaultProfile.coins = 37;
                Finish(module.InitializeAsync());
                Assert.AreEqual(37, profile.coins);
                profile.coins = 246;
                module.Save();
                profile.coins = 0;
                Assert.IsTrue(module.Load());
                Assert.AreEqual(246, profile.coins);
                Assert.AreSame(profile, data.profile);
                Assert.AreEqual(37, defaultProfile.coins);
            }
            finally
            {
                Finish(module.ShutdownAsync());
                Object.DestroyImmediate(data);
                Object.DestroyImmediate(template);
            }
        }

        [Test]
        [Description("当前数据与模板实际类型不一致时，在写入当前数据或文件前拒绝初始化。")]
        public void RejectsMismatchedConcreteTemplateTypes()
        {
            var template = ScriptableObject.CreateInstance<PolymorphicSaveRoot>();
            var data = ScriptableObject.CreateInstance<PolymorphicSaveRoot>();
            var other = ScriptableObject.CreateInstance<OtherSaveData>();
            template.profile = other;
            data.profile = profile;
            ConfigurePolymorphicSaveRoot(data, template);
            var module = new SaveModule<PolymorphicSaveRoot>(data, directory);
            try
            {
                profile.coins = 135;
                StringAssert.Contains("相同类型", Assert.Throws<InvalidOperationException>(() => Finish(module.InitializeAsync())).Message);
                Assert.AreEqual(135, profile.coins);
                Assert.IsFalse(module.IsInitialized);
                Assert.IsFalse(module.Exists());
            }
            finally
            {
                Finish(module.ShutdownAsync());
                Object.DestroyImmediate(data);
                Object.DestroyImmediate(template);
                Object.DestroyImmediate(other);
            }
        }

        [Test]
        [Description("PlayerPrefsSaveStorage（WebGL 默认后端）支持加密读写、备份轮换与损坏恢复。")]
        public void PlayerPrefsStorageRoundTripsRotatesAndRestoresBackup()
        {
            string keyPrefix = "ShellGF.SaveTest." + Guid.NewGuid().ToString("N");
            var storage = new PlayerPrefsSaveStorage(keyPrefix);
            var module = new SaveModule<SaveTestRoot>(currentData, storage);
            try
            {
                Finish(module.InitializeAsync());
                Assert.IsNull(module.FilePath);
                Assert.IsFalse(module.Exists());
                Assert.IsFalse(module.HasBackup());

                module.Current.Profile.coins = 120;
                module.Save();
                Assert.IsTrue(module.Exists());
                Assert.IsFalse(module.HasBackup());

                module.Current.Profile.coins = 250;
                module.Save();
                Assert.IsTrue(module.HasBackup());

                module.NewGame();
                Assert.IsTrue(module.Load());
                Assert.AreEqual(250, module.Current.Profile.coins);

                // 模拟主档损坏，验证拒绝覆盖并能从备份恢复。
                PlayerPrefs.SetString(keyPrefix + ".Main", "not-valid-base64!!!");
                Assert.Throws<InvalidDataException>(() => module.Load());
                Assert.Throws<InvalidDataException>(() => module.Save());

                Assert.IsTrue(module.RestoreBackup());
                Assert.AreEqual(120, module.Current.Profile.coins);
                Assert.IsTrue(module.HasBackup());
            }
            finally
            {
                Finish(module.ShutdownAsync());
                storage.Clear();
            }
        }

        private void ConfigurePolymorphicSaveRoot(PolymorphicSaveRoot data, PolymorphicSaveRoot template)
        {
            var serialized = new SerializedObject(data);
            serialized.FindProperty("defaults").objectReferenceValue = template;
            serialized.FindProperty("encryptionKey").stringValue = new SerializedObject(currentData).FindProperty("encryptionKey").stringValue;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private sealed class SaveTestRoot : SaveRoot
        {
            [SerializeField] private SaveTestSubData profile;
            public SaveTestSubData Profile => profile;
        }

        private sealed class SaveTestSubData : SaveData
        {
            public int level = 1;
            public int maxHealth = 100;
            public int health = 100;
            public int coins;
        }

        private sealed class PolymorphicSaveRoot : SaveRoot
        {
            public SaveData profile;
        }

        private sealed class OtherSaveData : SaveData { }

        private SaveModule<SaveTestRoot> Open()
        {
            var module = new SaveModule<SaveTestRoot>(currentData, directory);
            modules.Add(module);
            Finish(module.InitializeAsync());
            return module;
        }

        private static void Finish(UniTask task)
        {
            Assert.AreNotEqual(UniTaskStatus.Pending, task.Status);
            task.GetAwaiter().GetResult();
        }
    }
}


