using ShellGF.Runtime.Bootstrap;
using ShellGF.Runtime.Core;
using ShellGF.Runtime.UI;
using UnityEngine;
using UnityEngine.EventSystems;

namespace ShellGF.Game.Modules
{
    [AddComponentMenu("ShellGF/Modules/UI")]
    public sealed class UIComponent : FrameworkModuleComponent
    {
        [SerializeField] private ResourceComponent resources;
        [SerializeField] private UIRoot rootPrefab;
        [SerializeField] private UICatalog catalog;
        [SerializeField] private EventSystem eventSystemPrefab;
        public UIModule Module { get; private set; }

        protected override IFrameworkModule CreateModule() => Module = new UIModule(resources.Module, rootPrefab, catalog, transform, eventSystemPrefab);
    }
}
