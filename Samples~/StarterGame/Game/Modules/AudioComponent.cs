using ShellGF.Runtime.Audio;
using ShellGF.Runtime.Bootstrap;
using ShellGF.Runtime.Core;
using UnityEngine;

namespace ShellGF.Game.Modules
{
    [AddComponentMenu("ShellGF/Modules/Audio")]
    public sealed class AudioComponent : FrameworkModuleComponent
    {
        [SerializeField] private ResourceComponent resources;
        [SerializeField] private SettingsComponent settings;
        [SerializeField] private AudioRoot rootPrefab;
        [SerializeField] private AudioCatalog catalog;
        public AudioModule Module { get; private set; }

        protected override IFrameworkModule CreateModule() => Module = new AudioModule(resources.Module, settings.Module, rootPrefab, catalog, transform);
    }
}
