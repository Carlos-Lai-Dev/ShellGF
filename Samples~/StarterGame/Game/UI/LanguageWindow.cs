using System;
using System.Linq;
using ShellGF.Runtime.Localization;
using ShellGF.Runtime.Settings;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ShellGF.Game.UI
{
    /// <summary>选择语言即时刷新，返回时保存并关闭窗口。</summary>
    public sealed class LanguageWindow : GameUIBase
    {
        [SerializeField] private TMP_Dropdown languageDropdown;
        [SerializeField] private Button returnButton;
        private SettingsModule settings;
        private LocalizationModule localization;
        private LocalizationLanguageEntry[] languages;

        protected override void OnOpened()
        {
            settings = Game.Settings;
            localization = Game.Localization;
            languages = localization.Languages;
            languageDropdown.ClearOptions();
            languageDropdown.AddOptions(languages.Select(entry => entry.DisplayName).ToList());
            Refresh();
            localization.Changed += Refresh;
            languageDropdown.onValueChanged.AddListener(SelectLanguage);
            returnButton.onClick.AddListener(SaveAndClose);
        }

        protected override void OnClosed()
        {
            localization.Changed -= Refresh;
            languageDropdown.Hide();
            languageDropdown.onValueChanged.RemoveListener(SelectLanguage);
            returnButton.onClick.RemoveListener(SaveAndClose);
        }

        private void SelectLanguage(int index) => settings.SetLanguage(languages[index].Language);
        private void Refresh()
        {
            var language = settings.Current.Language;
            languageDropdown.SetValueWithoutNotify(Math.Max(0, Array.FindIndex(languages, entry => entry.Language == language)));
        }

        private void SaveAndClose()
        {
            settings.Save();
            RequestClose();
        }
    }
}
