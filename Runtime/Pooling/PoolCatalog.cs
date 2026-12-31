using System;
using UnityEngine;

namespace ShellGF.Runtime.Pooling
{
    /// <summary>在 SO Inspector 中维护对象池的标识、预制体与缓存配置。</summary>
    [CreateAssetMenu(menuName = "ShellGF/配置/对象池目录", fileName = "PoolCatalog")]
    public sealed class PoolCatalog : ScriptableObject
    {
        [SerializeField] private PoolEntry[] entries = Array.Empty<PoolEntry>();
        internal PoolEntry[] Entries => entries;

        internal PoolEntry GetEntry(PoolKey id)
        {
            if (id.IsValid)
            {
                foreach (var entry in entries)
                    if (entry.Id == id) return entry;
            }
            throw new ArgumentException($"对象池 {id} 尚未在 {name} 中登记。", nameof(id));
        }
    }
}
