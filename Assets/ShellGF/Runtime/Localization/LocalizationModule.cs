using System;
using System.Collections.Generic;
using System.Globalization;
using Cysharp.Threading.Tasks;
using ShellGF.Runtime.Core;
using ShellGF.Runtime.Settings;

namespace ShellGF.Runtime.Localization
{
    /// <summary>按字符串 Key 查询译文；跟随设置切换语言，不依赖 UI，也不在运行时读取 Excel。</summary>
    public sealed class LocalizationModule : IFrameworkModule
    {
        private readonly LocalizationCatalog catalog;
        private readonly SettingsModule settings;
        private Dictionary<string, string> chinese;
        private Dictionary<string, string> texts;
        private CultureInfo currentCulture = CultureInfo.InvariantCulture;
        public bool IsInitialized { get; private set; }
        public Language CurrentLanguage { get; private set; }
        public LocalizationLanguageEntry[] Languages => catalog.Languages;
        public event Action Changed;

        public LocalizationModule(LocalizationCatalog catalog, SettingsModule settings)
        {
            this.catalog = catalog;
            this.settings = settings;
        }

        public UniTask InitializeAsync()
        {
            if (IsInitialized) return UniTask.CompletedTask;
            chinese = LocalizationTable.Parse(catalog.GetJson(Language.Chinese)).ToDictionary();
            LoadLanguage(settings.Current.Language);
            settings.Changed += ApplySettings;
            IsInitialized = true;
            return UniTask.CompletedTask;
        }

        public string Get(string key)
        {
            if (string.IsNullOrEmpty(key)) return string.Empty;
            if (texts.TryGetValue(key, out var text) && !string.IsNullOrEmpty(text)) return text;
            return chinese.TryGetValue(key, out var fallback) ? fallback : "[" + key + "]";
        }

        public string Format(string key, params object[] arguments)
        {
            return string.Format(currentCulture, Get(key), arguments);
        }

        public string GetLanguageName(Language language) => catalog.GetEntry(language)?.DisplayName ?? language.ToString();

        private void ApplySettings(UserSettings values)
        {
            if (CurrentLanguage == values.Language) return;
            LoadLanguage(values.Language);
            Changed?.Invoke();
        }

        private void LoadLanguage(Language language)
        {
            var json = catalog.GetJson(language);
            texts = language == Language.Chinese || json == null
                ? chinese : LocalizationTable.Parse(json).ToDictionary();
            CurrentLanguage = language;
            string code = catalog.GetEntry(language)?.CultureCode;
            if (string.IsNullOrWhiteSpace(code)) code = catalog.GetEntry(Language.Chinese)?.CultureCode;
            currentCulture = string.IsNullOrWhiteSpace(code) ? CultureInfo.InvariantCulture : CultureInfo.GetCultureInfo(code);
        }

        public UniTask ShutdownAsync()
        {
            settings.Changed -= ApplySettings;
            Changed = null;
            texts = null;
            chinese = null;
            currentCulture = CultureInfo.InvariantCulture;
            IsInitialized = false;
            return UniTask.CompletedTask;
        }
    }
}
