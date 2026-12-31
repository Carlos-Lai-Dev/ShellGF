using System;
using UnityEngine;

namespace ShellGF.Runtime.UI
{
    /// <summary>固定界面的标识、预制体引用与显示层级配置。</summary>
    [CreateAssetMenu(menuName = "ShellGF/配置/UI 目录", fileName = "UICatalog")]
    public sealed class UICatalog : ScriptableObject
    {
        [SerializeField] private UIEntry[] entries = Array.Empty<UIEntry>();

        internal UIEntry GetEntry(UIKey id)
        {
            if (id.IsValid)
            {
                foreach (var entry in entries)
                    if (entry.Id == id) return entry;
            }
            throw new ArgumentException($"UI {id} 尚未在 {name} 中登记。", nameof(id));
        }
    }
}
