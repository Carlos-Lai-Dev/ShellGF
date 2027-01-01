using ShellGF.Game.Bootstrap;
using ShellGF.Runtime.Localization;
using TMPro;
using UnityEngine;

namespace ShellGF.Game.UI
{
    /// <summary>在现有 TMP 文本上填写字符串 Key；显示中和隐藏缓存中的界面都会随语言刷新。</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(TMP_Text))]
    public sealed class LocalizedText : MonoBehaviour
    {
        [SerializeField] private string key;
        private TMP_Text label;
        private LocalizationModule localization;

        private void Awake() => label = GetComponent<TMP_Text>();
        private void OnEnable()
        {
            var app = GameApplication.Instance;
            if (app == null || app.Localization == null || !app.Localization.IsInitialized) return;
            localization = app.Localization;
            localization.Changed += Refresh;
            Refresh();
        }
        private void OnDisable()
        {
            if (localization == null) return;
            localization.Changed -= Refresh;
            localization = null;
        }
        private void Refresh() => label.text = localization.Get(key);
    }
}
