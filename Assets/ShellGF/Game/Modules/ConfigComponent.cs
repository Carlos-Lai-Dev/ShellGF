using ShellGF.Runtime.Bootstrap;
using ShellGF.Runtime.Configuration;
using ShellGF.Runtime.Core;
using UnityEngine;

namespace ShellGF.Game.Modules
{
    [AddComponentMenu("ShellGF/Modules/Config")]
    public sealed class ConfigComponent : FrameworkModuleComponent
    {
        [SerializeField] private ConfigCatalog catalog;
        public ConfigModule Module { get; private set; }

        protected override IFrameworkModule CreateModule() => Module = new ConfigModule(catalog);
    }
}
