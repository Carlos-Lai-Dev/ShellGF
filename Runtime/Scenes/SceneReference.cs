using System;
using UnityEngine;

namespace ShellGF.Runtime.Scenes
{
    /// <summary>Inspector 拖拽场景后保存完整资产路径，目标场景需加入 Build Settings。</summary>
    [Serializable]
    public sealed class SceneReference
    {
        [SerializeField] private string path;
        public string Path => path;

        public SceneReference(string path = null) { this.path = path; }
    }
}
