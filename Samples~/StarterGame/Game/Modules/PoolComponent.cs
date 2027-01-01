using ShellGF.Runtime.Bootstrap;
using ShellGF.Runtime.Core;
using ShellGF.Runtime.Pooling;
using UnityEngine;

namespace ShellGF.Game.Modules
{
    [AddComponentMenu("ShellGF/Modules/Pool")]
    public sealed class PoolComponent : FrameworkModuleComponent
    {
        [SerializeField] private ResourceComponent resources;
        [SerializeField] private PoolRoot rootPrefab;
        [SerializeField] private PoolCatalog catalog;
        public ObjectPoolModule Module { get; private set; }

        protected override IFrameworkModule CreateModule() => Module = new ObjectPoolModule(resources.Module, rootPrefab, catalog, transform);
    }
}
