using System.Collections.Generic;
using UnityEngine;

namespace ShellGF.Runtime.Configuration
{
    /// <summary>按表头和 Id 为表格型 JSON 建立索引，不依赖枚举和业务配置类。</summary>
    internal static class ConfigTable
    {
        internal static Dictionary<string, Dictionary<string, string>> Parse(TextAsset text)
        {
            return ConfigJsonCodec.ReadTable(text);
        }
    }
}
