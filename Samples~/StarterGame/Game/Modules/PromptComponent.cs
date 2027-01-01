using ShellGF.Game.Ids;
using ShellGF.Runtime.Bootstrap;
using ShellGF.Runtime.Core;
using ShellGF.Runtime.UI;
using UnityEngine;

namespace ShellGF.Game.Modules
{
    [AddComponentMenu("ShellGF/Modules/Prompt")]
    public sealed class PromptComponent : FrameworkModuleComponent
    {
        [SerializeField] private UIComponent ui;
        [SerializeField] private UIKey tipKey = GameUIKeys.TipPopup;
        [SerializeField] private UIKey confirmationKey = GameUIKeys.ConfirmationPopup;
        public PromptModule Module { get; private set; }

        protected override IFrameworkModule CreateModule()
        {
            var resolvedTip = tipKey.IsValid ? tipKey : GameUIKeys.TipPopup;
            var resolvedConfirm = confirmationKey.IsValid ? confirmationKey : GameUIKeys.ConfirmationPopup;
            return Module = new PromptModule(ui.Module, resolvedTip, resolvedConfirm);
        }
    }
}
