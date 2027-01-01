using ShellGF.Game.Ids;
using UnityEngine;
using UnityEngine.UI;

namespace ShellGF.Game.UI
{
    /// <summary>游戏界面右上角的暂停入口，按钮反馈由 GameUIBase 统一处理。</summary>
    public sealed class GameplayPanel : GameUIBase
    {
        [SerializeField] private Button pauseButton;

        protected override void OnOpened() => pauseButton.onClick.AddListener(OpenPause);
        protected override void OnClosed() => pauseButton.onClick.RemoveListener(OpenPause);

        private void OpenPause() => Game.UI.Open(GameUIKeys.PauseWindow);
    }
}
