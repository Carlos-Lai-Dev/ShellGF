using System;
using UnityEngine;

namespace ShellGF.Runtime.Configuration
{
    /// <summary>运行时“配置名 → JSON”目录；只维护 JSON 资产映射，不耦合 Excel 导表工具。</summary>
    [CreateAssetMenu(menuName = "ShellGF/配置/通用配置目录", fileName = "ConfigCatalog")]
    public sealed class ConfigCatalog : ScriptableObject
    {
        [SerializeField] private ConfigEntry[] tables = Array.Empty<ConfigEntry>();
        internal ConfigEntry[] Tables => tables;
    }
}
