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

        protected override void OnOpened()
        {
            startButton.onClick.AddListener(StartGame);
            settingsButton.onClick.AddListener(OpenSettings);
            languageButton.onClick.AddListener(ToggleLanguageMenu);
            if (languageDropUp != null) languageDropUp.Bind(Game.Settings, Game.Localization);
            quitButton.onClick.AddListener(QuitGame);
        }

        protected override void OnClosed()
        {
            startButton.onClick.RemoveListener(StartGame);
            settingsButton.onClick.RemoveListener(OpenSettings);
            languageButton.onClick.RemoveListener(ToggleLanguageMenu);
            if (languageDropUp != null) languageDropUp.Unbind();
            quitButton.onClick.RemoveListener(QuitGame);
        }

        private void StartGame()
        {
            if (languageDropUp != null) languageDropUp.Collapse();
            Game.SwitchScene(SceneId.GameScene);
        }

        private void OpenSettings()
        {
            if (languageDropUp != null) languageDropUp.Collapse();
            Game.UI.Open(UIId.SettingsWindow);
        }

        private void ToggleLanguageMenu()
        {
            if (languageDropUp != null) languageDropUp.Toggle();
        }

        private void QuitGame()
        {
            if (languageDropUp != null) languageDropUp.Collapse();
            Game.Prompts.Confirm("NoticeQuit", Game.Quit);
        }
    }
}
