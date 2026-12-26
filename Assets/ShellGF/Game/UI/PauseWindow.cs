using Cysharp.Threading.Tasks;
using ShellGF.Runtime.Audio;
using ShellGF.Runtime.Scenes;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ShellGF.Game.UI
{
    /// <summary>打开时暂停游戏时间与背景音乐，关闭或销毁时恢复。</summary>
    public sealed class PauseWindow : GameUIBase
    {
        [SerializeField] private Button resumeButton;
        [SerializeField] private Button returnButton;
        private float previousTimeScale;
        private bool paused;
        private bool promptPending;
        private AudioModule audioModule;
        private bool resumeMusic;

        protected override void OnOpened()
        {
            promptPending = false;
            previousTimeScale = Time.timeScale;
            paused = true;
            Time.timeScale = 0f;
            audioModule = Game.Audio;
            resumeMusic = audioModule.PauseMusic();
            resumeButton.onClick.AddListener(ResumeGame);
            returnButton.onClick.AddListener(ReturnToMenu);
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(resumeButton.gameObject);
        }

        protected override void OnClosed()
        {
            promptPending = false;
            resumeButton.onClick.RemoveListener(ResumeGame);
            returnButton.onClick.RemoveListener(ReturnToMenu);
            RestoreGame();
        }

        private void ResumeGame()
        {
            if (promptPending) Game?.Prompts?.Clear();
            RequestClose();
        }

        private void ReturnToMenu() => ReturnToMenuAsync().Forget();

        private async UniTaskVoid ReturnToMenuAsync()
        {
            if (promptPending || !IsOpen || Game == null || Game.Prompts == null || !Game.Prompts.IsInitialized) return;
            promptPending = true;
            try
            {
                bool confirmed = await Game.Prompts.ConfirmAsync("NoticeReturnMenu");
                if (confirmed && this != null && IsOpen) ReturnConfirmed();
            }
            finally
            {
                promptPending = false;
            }
        }

        private void ReturnConfirmed()
        {
            resumeMusic = false;
            RequestClose();
            Game.SwitchScene(SceneId.MenuScene);
        }

        private void OnDestroy() => RestoreGame();

        private void RestoreGame()
        {
            if (!paused) return;
            paused = false;
            Time.timeScale = previousTimeScale;
            if (resumeMusic) audioModule.ResumeMusic();
            resumeMusic = false;
            audioModule = null;
        }
    }
}
