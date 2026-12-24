using System;
using ShellGF.Runtime.UI;

namespace ShellGF.Tests.Support
{
    /// <summary>仅供 Editor 验证界面生命周期和异常回退，不参与游戏构建。</summary>
    public sealed class UITestPanel : UIPanel
    {
        public static Action<UITestPanel> Opened;
        public static Action<UITestPanel> Closed;
        public int OpenCount { get; private set; }
        public int CloseCount { get; private set; }
        public int EnableCount { get; private set; }
        public int DisableCount { get; private set; }

        private void OnEnable() { EnableCount++; }
        private void OnDisable() { DisableCount++; }

        protected override void OnOpened()
        {
            OpenCount++;
            Opened?.Invoke(this);
        }

        protected override void OnClosed() { CloseCount++; Closed?.Invoke(this); }
    }
}
