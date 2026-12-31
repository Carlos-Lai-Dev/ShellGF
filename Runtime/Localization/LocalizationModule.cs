using System;
using System.Collections.Generic;
using System.Globalization;
using Cysharp.Threading.Tasks;
using ShellGF.Runtime.Core;
using ShellGF.Runtime.Settings;
using UnityEngine;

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
        private bool stopped;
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
            if (stopped) throw new InvalidOperationException("本地化模块已关闭，请创建新的实例。");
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
            if (!IsInitialized || texts == null || chinese == null) return "[" + key + "]";
            if (texts.TryGetValue(key, out var text) && !string.IsNullOrEmpty(text)) return text;
            return chinese.TryGetValue(key, out var fallback) ? fallback : "[" + key + "]";
        }

        public string Format(string key, params object[] arguments)
        {
            string template = Get(key);
            if (arguments == null || arguments.Length == 0) return template;
            try
            {
                return string.Format(currentCulture, template, arguments);
            }
            catch (FormatException error)
            {
                Debug.LogWarning($"[ShellGF] 本地化格式化失败（key={key}）：{error.Message}");
                return template;
            }
        }

        public string GetLanguageName(Language language) => catalog.GetEntry(language)?.DisplayName ?? language.ToString();

        private void ApplySettings(UserSettings values)
        {
            if (!IsInitialized || CurrentLanguage == values.Language) return;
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
            if (string.IsNullOrWhiteSpace(code))
            {
                currentCulture = CultureInfo.InvariantCulture;
            }
            else
            {
                try { currentCulture = CultureInfo.GetCultureInfo(code); }
                catch (CultureNotFoundException error)
                {
                    Debug.LogWarning($"[ShellGF] 无效的区域文化代码 '{code}'，已回退至 InvariantCulture：{error.Message}");
                    currentCulture = CultureInfo.InvariantCulture;
                }
            }
        }

        public UniTask ShutdownAsync()
        {
            if (stopped) return UniTask.CompletedTask;
            stopped = true;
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
