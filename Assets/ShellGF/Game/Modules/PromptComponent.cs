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
        public PromptModule Module { get; private set; }

        protected override IFrameworkModule CreateModule() => Module = new PromptModule(ui.Module);
    }
}
