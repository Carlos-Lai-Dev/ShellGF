using System;
using UnityEngine;

namespace ShellGF.Runtime.Scenes
{
    /// <summary>Build Settings 场景的标识与场景引用配置。</summary>
    [CreateAssetMenu(menuName = "ShellGF/配置/场景目录", fileName = "SceneCatalog")]
    public sealed class SceneCatalog : ScriptableObject
    {
        [SerializeField] private SceneEntry[] entries = Array.Empty<SceneEntry>();
        internal SceneEntry[] Entries => entries;

        internal string GetPath(SceneKey id)
        {
            if (id.IsValid)
            {
                foreach (var entry in entries)
                    if (entry.Id == id) return entry.Path;
            }
            throw new ArgumentOutOfRangeException(nameof(id), id, $"场景尚未在 {name} 中登记。");
        }
    }
}
