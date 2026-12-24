using System;
using ShellGF.Runtime.Settings;
using UnityEngine;

namespace ShellGF.Runtime.Localization
{
    /// <summary>语言枚举到独立 JSON 的引用；译文在各语言 Excel 中维护。</summary>
    [CreateAssetMenu(menuName = "ShellGF/配置/本地化目录", fileName = "LocalizationCatalog")]
    public sealed class LocalizationCatalog : ScriptableObject
    {
        [SerializeField] private LocalizationLanguageEntry[] languages = Array.Empty<LocalizationLanguageEntry>();
        public LocalizationLanguageEntry[] Languages => languages;

        public LocalizationLanguageEntry GetEntry(Language language)
        {
            foreach (var entry in languages)
                if (entry.Language == language) return entry;
            return null;
        }

        public TextAsset GetJson(Language language) => GetEntry(language)?.Json;
    }
}
