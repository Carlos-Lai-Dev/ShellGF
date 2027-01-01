using Cysharp.Threading.Tasks;
using ShellGF.Game.Bootstrap;
using ShellGF.Game.Ids;
using ShellGF.Runtime.UI;
using UnityEngine.UI;

namespace ShellGF.Game.UI
{
    /// <summary>游戏界面的共用按钮反馈；业务按钮继续使用 Unity 原生监听。</summary>
    public abstract class GameUIBase : UIPanel
    {
        protected GameApplication Game => GameApplication.Instance;

        protected override UniTask PlayButtonFeedbackAsync(Button button) => UniTask.WhenAll(
            base.PlayButtonFeedbackAsync(button), Game.Audio.PlaySoundToEndAsync(GameAudioKeys.ButtonClick));
    }
}
