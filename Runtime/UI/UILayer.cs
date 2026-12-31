namespace ShellGF.Runtime.UI
{
    /// <summary>从下到上为场景面板、功能窗口、提示弹窗；同层最后打开的界面显示在最前。</summary>
    public enum UILayer
    {
        /// <summary>当前场景中持续显示的界面，例如 HUD、小地图和主菜单。</summary>
        Panel = 0,
        /// <summary>按需打开的功能窗口，例如设置和背包。</summary>
        Window = 2,
        // 保留原 Popup 编号；显示顺序由 UIRoot 的节点顺序决定。
        /// <summary>显示在窗口之上的轻量提示，例如 Tip 和物品说明。</summary>
        Popup = 1
    }
}
