using Cysharp.Threading.Tasks;
using ShellGF.Runtime.Localization;
using ShellGF.Runtime.UI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ShellGF.Game.UI
{
    /// <summary>普通 Button 确定/取消；确认结果在固定按钮反馈完成后交付。</summary>
    public sealed class ConfirmationPopup : GameUIBase, IPromptView
    {
        [SerializeField] private TMP_Text message;
        [SerializeField] private Button confirmButton;
        [SerializeField] private Button cancelButton;
        private string key;
        private object[] arguments;
        private UniTaskCompletionSource<bool> completion;
        private LocalizationModule localization;

        protected override void OnOpened()
        {
            confirmButton.onClick.AddListener(Accept);
            cancelButton.onClick.AddListener(Cancel);
            localization = Game.Localization;
            localization.Changed += Refresh;
        }

        void IPromptView.Present(string textKey, object[] values, UniTaskCompletionSource<bool> result)
        {
            key = textKey;
            arguments = values;
            completion = result;
            Refresh();
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(cancelButton.gameObject);
        }

        private void Refresh()
        {
            if (key == null) return;
            message.text = arguments.Length == 0 ? localization.Get(key) : localization.Format(key, arguments);
        }

        private void Accept() => completion?.TrySetResult(true);
        private void Cancel() => completion?.TrySetResult(false);

        protected override void OnClosed()
        {
            confirmButton.onClick.RemoveListener(Accept);
            cancelButton.onClick.RemoveListener(Cancel);
            localization.Changed -= Refresh;
            localization = null;
            var previous = completion;
            completion = null;
            key = null;
            arguments = null;
            previous?.TrySetResult(false);
        }
    }
}
