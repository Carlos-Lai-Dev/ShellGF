using ShellGF.Runtime.Bootstrap;
using ShellGF.Runtime.Core;
using ShellGF.Runtime.Resources;
using UnityEngine;

namespace ShellGF.Game.Modules
{
    [AddComponentMenu("ShellGF/Modules/Resource")]
    public sealed class ResourceComponent : FrameworkModuleComponent
    {
        public ResourceModule Module { get; private set; }

        protected override IFrameworkModule CreateModule() => Module = new ResourceModule();
    }
}
