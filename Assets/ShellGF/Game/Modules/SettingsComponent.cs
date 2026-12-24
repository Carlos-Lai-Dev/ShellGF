using ShellGF.Runtime.Bootstrap;
using ShellGF.Runtime.Core;
using ShellGF.Runtime.Settings;
using UnityEngine;

namespace ShellGF.Game.Modules
{
    [AddComponentMenu("ShellGF/Modules/Settings")]
    public sealed class SettingsComponent : FrameworkModuleComponent
    {
        [SerializeField] private DisplayCatalog displayCatalog;
        public DisplayCatalog Display => displayCatalog;
        public SettingsModule Module { get; private set; }

        protected override IFrameworkModule CreateModule() => Module = new SettingsModule();
    }
}
