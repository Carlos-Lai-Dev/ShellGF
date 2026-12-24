using System;
using System.IO;
using NUnit.Framework;
using ShellGF.Runtime.Localization;
using ShellGF.Runtime.Settings;
using UnityEditor;
using UnityEngine;

namespace ShellGF.Tests.EditMode
{
    public sealed class LocalizationModuleTests
    {
        private string directory;
        private SettingsModule settings;
        private LocalizationModule localization;
        private LocalizationCatalog catalog;
        private TextAsset chineseJson;
        private TextAsset englishJson;

        [SetUp]
        public void SetUp()
        {
            directory = Path.Combine(Application.dataPath, "..", "Temp", "ShellGF.LocalizationTests", Guid.NewGuid().ToString("N"));
            settings = new SettingsModule(Path.Combine(directory, "settings.json"));
            settings.InitializeAsync().GetAwaiter().GetResult();

            chineseJson = new TextAsset(JsonUtility.ToJson(new LocalizationTable(new[]
            {
                new LocalizationTextEntry("Hello", "你好"),
                new LocalizationTextEntry("OnlyChinese", "仅中文"),
                new LocalizationTextEntry("Greet", "欢迎，{0}")
            })));
            englishJson = new TextAsset(JsonUtility.ToJson(new LocalizationTable(new[]
            {
                new LocalizationTextEntry("Hello", "Hello"),
                new LocalizationTextEntry("OnlyChinese", ""),
                new LocalizationTextEntry("Greet", "Welcome, {0}")
            })));

            catalog = ScriptableObject.CreateInstance<LocalizationCatalog>();
            catalog.hideFlags = HideFlags.HideAndDontSave;
            var serialized = new SerializedObject(catalog);
            var languages = serialized.FindProperty("languages");
            languages.arraySize = 2;
            SetEntry(languages.GetArrayElementAtIndex(0), Language.Chinese, "简体中文", "zh-CN", chineseJson);
            SetEntry(languages.GetArrayElementAtIndex(1), Language.English, "English", "", englishJson);
            serialized.ApplyModifiedPropertiesWithoutUndo();

            localization = new LocalizationModule(catalog, settings);
            localization.InitializeAsync().GetAwaiter().GetResult();
        }

        [TearDown]
        public void TearDown()
        {
            try
            {
                localization?.ShutdownAsync().GetAwaiter().GetResult();
                settings?.ShutdownAsync().GetAwaiter().GetResult();
            }
            finally
            {
                if (catalog != null) UnityEngine.Object.DestroyImmediate(catalog);
                if (chineseJson != null) UnityEngine.Object.DestroyImmediate(chineseJson);
                if (englishJson != null) UnityEngine.Object.DestroyImmediate(englishJson);
                if (!string.IsNullOrEmpty(directory) && Directory.Exists(directory))
                    Directory.Delete(directory, true);
            }
        }

        [Test]
        public void LookupFallsBackToChineseAndNotifiesOnLanguageChange()
        {
            int notifications = 0;
            localization.Changed += () => notifications++;

            Assert.AreEqual("你好", localization.Get("Hello"));
            Assert.AreEqual("[MissingKey]", localization.Get("MissingKey"));
            Assert.AreEqual(string.Empty, localization.Get(string.Empty));
            Assert.AreEqual("欢迎，玩家", localization.Format("Greet", "玩家"));

            settings.SetLanguage(Language.English);
            Assert.AreEqual(1, notifications);
            Assert.AreEqual(Language.English, localization.CurrentLanguage);
            Assert.AreEqual("Hello", localization.Get("Hello"));
            Assert.AreEqual("仅中文", localization.Get("OnlyChinese"));
            // 英文条目未填 CultureCode 时，应安全回退而不抛出 ArgumentNullException。
            Assert.AreEqual("Welcome, Hero", localization.Format("Greet", "Hero"));
        }

        [Test]
        public void ParseHandlesEmptyEntriesAndRejectsInvalidJson()
        {
            var emptyObject = new TextAsset("{}");
            var emptyContent = new TextAsset(string.Empty);
            try
            {
                var table = LocalizationTable.Parse(emptyObject);
                Assert.AreEqual(0, table.ToDictionary().Count);
                Assert.Throws<FormatException>(() => LocalizationTable.Parse(emptyContent));
                Assert.Throws<ArgumentNullException>(() => LocalizationTable.Parse(null));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(emptyObject);
                UnityEngine.Object.DestroyImmediate(emptyContent);
            }
        }

        private static void SetEntry(SerializedProperty entry, Language language, string displayName, string cultureCode, TextAsset json)
        {
            entry.FindPropertyRelative("language").intValue = (int)language;
            entry.FindPropertyRelative("displayName").stringValue = displayName;
            entry.FindPropertyRelative("cultureCode").stringValue = cultureCode;
            entry.FindPropertyRelative("json").objectReferenceValue = json;
        }
    }
}
