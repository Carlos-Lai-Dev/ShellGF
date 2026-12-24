using ShellGF.Runtime.Bootstrap;
using ShellGF.Runtime.Core;
using ShellGF.Runtime.Scenes;
using UnityEngine;

namespace ShellGF.Game.Modules
{
    [AddComponentMenu("ShellGF/Modules/Scene")]
    public sealed class SceneComponent : FrameworkModuleComponent
    {
        [SerializeField] private ResourceComponent resources;
        [SerializeField] private SceneCatalog catalog;
        public SceneModule Module { get; private set; }

        protected override IFrameworkModule CreateModule() => Module = new SceneModule(resources.Module, catalog);
    }
}
