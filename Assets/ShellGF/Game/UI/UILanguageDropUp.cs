using System.Collections.Generic;
using ShellGF.Runtime.Localization;
using ShellGF.Runtime.Settings;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
#if DOTWEEN
using DG.Tweening;
#endif

namespace ShellGF.Game.UI
{
    /// <summary>主界面左下角语言切换上拉菜单：默认显示当前语言，点击向上展开选项列表。</summary>
    public sealed class UILanguageDropUp : MonoBehaviour
    {
        [SerializeField] private TMP_Text currentLanguageText;
        [SerializeField] private RectTransform dropUpRoot;
        [SerializeField] private CanvasGroup dropUpGroup;
        [SerializeField] private Button optionTemplate;

        private readonly List<Button> optionButtons = new List<Button>();
        private SettingsModule settings;
        private LocalizationModule localization;
        private bool isExpanded;

        public void Bind(SettingsModule settingsModule, LocalizationModule localizationModule)
        {
            Unbind();
            settings = settingsModule;
            localization = localizationModule;
            if (settings == null || localization == null) return;

            localization.Changed += RefreshCurrentLabel;
            BuildOptionsIfNeeded();
            RefreshCurrentLabel();
            CollapseImmediate();
        }

        public void Unbind()
        {
            if (localization != null)
            {
                localization.Changed -= RefreshCurrentLabel;
                localization = null;
            }
            settings = null;
            KillTweens();
            CollapseImmediate();
        }

        public void Toggle()
        {
            if (isExpanded) Collapse();
            else Expand();
        }

        public void Collapse()
        {
            if (dropUpRoot == null || !isExpanded) return;
            isExpanded = false;
            KillTweens();
#if DOTWEEN
            DOTween.To(() => dropUpRoot.localScale, s => dropUpRoot.localScale = s, new Vector3(1f, 0.2f, 1f), 0.14f)
                .SetTarget(dropUpRoot)
                .SetEase(Ease.InQuad)
                .SetUpdate(true)
                .OnComplete(() =>
                {
                    if (dropUpRoot != null && !isExpanded) dropUpRoot.gameObject.SetActive(false);
                });

            if (dropUpGroup != null)
            {
                DOTween.To(() => dropUpGroup.alpha, a => dropUpGroup.alpha = a, 0f, 0.12f)
                    .SetTarget(dropUpGroup)
                    .SetEase(Ease.InQuad)
                    .SetUpdate(true);
            }
#else
            CollapseImmediate();
#endif
        }

        private void BuildOptionsIfNeeded()
        {
            if (optionTemplate == null || dropUpRoot == null || localization == null) return;
            optionTemplate.gameObject.SetActive(false);

            var languages = localization.Languages;
            if (optionButtons.Count == languages.Length) return;

            for (int i = 0; i < optionButtons.Count; i++)
            {
                if (optionButtons[i] != null) Destroy(optionButtons[i].gameObject);
            }
            optionButtons.Clear();

            for (int i = 0; i < languages.Length; i++)
            {
                var entry = languages[i];
                var btn = Instantiate(optionTemplate, dropUpRoot, false);
                btn.name = $"Option_{entry.Language}";
                btn.gameObject.SetActive(true);

                var label = btn.GetComponentInChildren<TMP_Text>(true);
                if (label != null) label.SetText(entry.DisplayName);

                var targetLanguage = entry.Language;
                btn.onClick.AddListener(() => SelectLanguage(targetLanguage));
                optionButtons.Add(btn);
            }
        }

        private void SelectLanguage(Language language)
        {
            if (settings != null)
            {
                settings.SetLanguage(language);
                settings.Save();
            }
            RefreshCurrentLabel();
            Collapse();
        }

        private void RefreshCurrentLabel()
        {
            if (currentLanguageText == null || settings == null || localization == null) return;
            var current = settings.Current.Language;
            var languages = localization.Languages;
            for (int i = 0; i < languages.Length; i++)
            {
                if (languages[i].Language == current)
                {
                    currentLanguageText.SetText(languages[i].DisplayName);
                    return;
                }
            }
            currentLanguageText.SetText(current.ToString());
        }

        private void Expand()
        {
            if (dropUpRoot == null) return;
            isExpanded = true;
            KillTweens();
            dropUpRoot.gameObject.SetActive(true);
#if DOTWEEN
            dropUpRoot.localScale = new Vector3(1f, 0.2f, 1f);
            if (dropUpGroup != null) dropUpGroup.alpha = 0f;

            DOTween.To(() => dropUpRoot.localScale, s => dropUpRoot.localScale = s, Vector3.one, 0.2f)
                .SetTarget(dropUpRoot)
                .SetEase(Ease.OutBack)
                .SetUpdate(true);

            if (dropUpGroup != null)
            {
                DOTween.To(() => dropUpGroup.alpha, a => dropUpGroup.alpha = a, 1f, 0.14f)
                    .SetTarget(dropUpGroup)
                    .SetEase(Ease.OutQuad)
                    .SetUpdate(true);
            }
#else
            dropUpRoot.localScale = Vector3.one;
            if (dropUpGroup != null) dropUpGroup.alpha = 1f;
#endif
        }

        private void CollapseImmediate()
        {
            isExpanded = false;
            if (dropUpRoot != null)
            {
                dropUpRoot.localScale = Vector3.one;
                dropUpRoot.gameObject.SetActive(false);
            }
            if (dropUpGroup != null) dropUpGroup.alpha = 0f;
        }

        private void KillTweens()
        {
#if DOTWEEN
            if (dropUpRoot != null) DOTween.Kill(dropUpRoot);
            if (dropUpGroup != null) DOTween.Kill(dropUpGroup);
#endif
        }

        private void OnDisable() => KillTweens();
        private void OnDestroy() => Unbind();
    }
}
