using System;
using UnityEngine;

namespace ShellGF.Runtime.Scenes
{
    /// <summary>将业务枚举映射到 Inspector 拖入的场景；路径只在加载边界使用。</summary>
    [Serializable]
    public sealed class SceneEntry
    {
        [SerializeField] private SceneId id;
        [SerializeField] private SceneReference scene = new SceneReference();

        public SceneId Id => id;
        public string Path => scene.Path;

    }
}
