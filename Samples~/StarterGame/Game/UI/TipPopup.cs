using Cysharp.Threading.Tasks;
using ShellGF.Runtime.Localization;
using ShellGF.Runtime.UI;
using TMPro;
using UnityEngine;

namespace ShellGF.Game.UI
{
    /// <summary>不拦截输入的短提示；展示时间在预制体中配置。</summary>
    public sealed class TipPopup : GameUIBase, IPromptView
    {
        [SerializeField] private TMP_Text message;
        [SerializeField] private float duration = 2f;
        private string key;
        private object[] arguments;
        private UniTaskCompletionSource<bool> completion;
        private LocalizationModule localization;

        protected override void OnOpened()
        {
            localization = Game.Localization;
            localization.Changed += Refresh;
        }

        void IPromptView.Present(string textKey, object[] values, UniTaskCompletionSource<bool> result)
        {
            key = textKey;
            arguments = values;
            completion = result;
            Refresh();
            WaitAndCompleteAsync(result).Forget();
        }

        private async UniTask WaitAndCompleteAsync(UniTaskCompletionSource<bool> result)
        {
            double deadline = Time.realtimeSinceStartupAsDouble + duration;
            await UniTask.WaitUntil(() => this == null || !ReferenceEquals(completion, result) ||
                Time.realtimeSinceStartupAsDouble >= deadline);
            if (this != null && ReferenceEquals(completion, result)) result.TrySetResult(true);
        }

        private void Refresh()
        {
            if (key == null) return;
            message.text = arguments.Length == 0 ? localization.Get(key) : localization.Format(key, arguments);
        }

        protected override void OnClosed()
        {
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
