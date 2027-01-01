using ShellGF.Runtime.UI;

namespace ShellGF.Game.Ids
{
    /// <summary>当前游戏的界面标识常量表；与 UICatalog.asset 中的条目 Key 对应。</summary>
    public static class GameUIKeys
    {
        public static readonly UIKey MainMenuPanel = new UIKey("MainMenuPanel");
        public static readonly UIKey GameplayPanel = new UIKey("GameplayPanel");
        public static readonly UIKey SettingsWindow = new UIKey("SettingsWindow");
        public static readonly UIKey LanguageWindow = new UIKey("LanguageWindow");
        public static readonly UIKey TipPopup = new UIKey("TipPopup");
        public static readonly UIKey ConfirmationPopup = new UIKey("ConfirmationPopup");
        public static readonly UIKey PauseWindow = new UIKey("PauseWindow");
    }
}
