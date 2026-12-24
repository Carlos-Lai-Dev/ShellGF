using ShellGF.Game.Saving;
using ShellGF.Runtime.Bootstrap;
using ShellGF.Runtime.Core;
using ShellGF.Runtime.Saving;
using UnityEngine;

namespace ShellGF.Game.Modules
{
    [AddComponentMenu("ShellGF/Modules/Save")]
    public sealed class SaveComponent : FrameworkModuleComponent
    {
        [SerializeField, Tooltip("当前总存档 SO；其 Defaults 引用独立的初始模板。")]
        private GameSaveData saveData;
        public SaveModule<GameSaveData> Module { get; private set; }

        protected override IFrameworkModule CreateModule()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            return Module = new SaveModule<GameSaveData>(saveData, new PlayerPrefsSaveStorage());
#else
            return Module = new SaveModule<GameSaveData>(saveData);
#endif
        }
    }
}
