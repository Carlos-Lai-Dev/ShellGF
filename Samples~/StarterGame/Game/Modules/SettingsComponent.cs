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

        protected override IFrameworkModule CreateModule()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            return Module = new SettingsModule(new PlayerPrefsSettingsStorage());
#else
            return Module = new SettingsModule();
#endif
        }
    }
}
