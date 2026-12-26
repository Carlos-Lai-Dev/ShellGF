using Cysharp.Threading.Tasks;
using ShellGF.Runtime.Scenes;
using ShellGF.Runtime.UI;
using UnityEngine;
using UnityEngine.UI;

namespace ShellGF.Game.UI
{
    /// <summary>菜单按钮等待气泡动画和确认音效完成，再执行业务。</summary>
    public sealed class MainMenuPanel : GameUIBase
    {
        [SerializeField] private Button startButton;
        [SerializeField] private Button settingsButton;
        [SerializeField] private Button languageButton;
        [SerializeField] private UILanguageDropUp languageDropUp;
        [SerializeField] private Button quitButton;
        private bool promptPending;

        protected override void OnOpened()
        {
            promptPending = false;
            startButton.onClick.AddListener(StartGame);
            settingsButton.onClick.AddListener(OpenSettings);
            languageButton.onClick.AddListener(ToggleLanguageMenu);
            if (languageDropUp != null) languageDropUp.Bind(Game.Settings, Game.Localization);
            quitButton.onClick.AddListener(QuitGame);
        }

        protected override void OnClosed()
        {
            promptPending = false;
            startButton.onClick.RemoveListener(StartGame);
            settingsButton.onClick.RemoveListener(OpenSettings);
            languageButton.onClick.RemoveListener(ToggleLanguageMenu);
            if (languageDropUp != null) languageDropUp.Unbind();
            quitButton.onClick.RemoveListener(QuitGame);
        }

        private void StartGame()
        {
            if (promptPending) return;
            if (languageDropUp != null) languageDropUp.Collapse();
            Game.SwitchScene(SceneId.GameScene);
        }

        private void OpenSettings()
        {
            if (promptPending) return;
            if (languageDropUp != null) languageDropUp.Collapse();
            Game.UI.Open(UIId.SettingsWindow);
        }

        private void ToggleLanguageMenu()
        {
            if (languageDropUp != null) languageDropUp.Toggle();
        }

        private void QuitGame() => QuitGameAsync().Forget();

        private async UniTaskVoid QuitGameAsync()
        {
            if (promptPending || !IsOpen || Game == null || Game.Prompts == null || !Game.Prompts.IsInitialized) return;
            promptPending = true;
            if (languageDropUp != null) languageDropUp.Collapse();
            try
            {
                bool confirmed = await Game.Prompts.ConfirmAsync("NoticeQuit");
                if (confirmed && this != null && IsOpen) Game.Quit();
            }
            finally
            {
                promptPending = false;
            }
        }
    }
}
