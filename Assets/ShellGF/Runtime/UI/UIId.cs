namespace ShellGF.Runtime.UI
{
    /// <summary>与业务脚本、预制体同名，后缀对应显示层级。新增界面时追加编号，不改变已使用的值。</summary>
    public enum UIId
    {
        None = 0,
        MainMenuPanel = 4,
        GameplayPanel = 5,
        SettingsWindow = 6,
        LanguageWindow = 7,
        TipPopup = 8,
        ConfirmationPopup = 9,
        PauseWindow = 10
    }
}
