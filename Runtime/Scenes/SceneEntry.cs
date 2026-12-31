using System;
using UnityEngine;

namespace ShellGF.Runtime.Scenes
{
    /// <summary>将业务标识映射到 Inspector 拖入的场景；路径只在加载边界使用。</summary>
    [Serializable]
    public sealed class SceneEntry
    {
        [SerializeField] private SceneKey id;
        [SerializeField] private SceneReference scene = new SceneReference();

        public SceneKey Id => id;
        public string Path => scene.Path;

    }
}
