using System;
using ShellGF.Runtime.Settings;
using UnityEngine;

namespace ShellGF.Runtime.Localization
{
    [Serializable]
    public sealed class LocalizationLanguageEntry
    {
        [SerializeField] private Language language;
        [SerializeField, Tooltip("语言自己的名称，如 Français；用于玩家语言列表。")]
        private string displayName;
        [SerializeField, Tooltip("地区代码，如 fr、en-US；用于数字等格式化。")]
        private string cultureCode;
        [SerializeField] private TextAsset json;
        public Language Language => language;
        public string DisplayName => displayName;
        public string CultureCode => cultureCode;
        public TextAsset Json => json;
    }
}
