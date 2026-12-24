using ShellGF.Runtime.Bootstrap;
using ShellGF.Runtime.Core;
using ShellGF.Runtime.Localization;
using UnityEngine;

namespace ShellGF.Game.Modules
{
    [AddComponentMenu("ShellGF/Modules/Localization")]
    public sealed class LocalizationComponent : FrameworkModuleComponent
    {
        [SerializeField] private LocalizationCatalog catalog;
        [SerializeField] private SettingsComponent settings;
        public LocalizationModule Module { get; private set; }

        protected override IFrameworkModule CreateModule() => Module = new LocalizationModule(catalog, settings.Module);
    }
}
