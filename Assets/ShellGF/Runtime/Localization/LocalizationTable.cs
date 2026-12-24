using System;
using System.Collections.Generic;
using UnityEngine;

namespace ShellGF.Runtime.Localization
{
    /// <summary>一份语言 JSON 的结构，运行时按字符串 Key 查询。</summary>
    [Serializable]
    public sealed class LocalizationTable
    {
        [SerializeField] private LocalizationTextEntry[] entries = Array.Empty<LocalizationTextEntry>();
        public LocalizationTextEntry[] Entries => entries;

        public LocalizationTable(LocalizationTextEntry[] entries) => this.entries = entries ?? Array.Empty<LocalizationTextEntry>();

        public static LocalizationTable Parse(TextAsset json)
        {
            if (json == null) throw new ArgumentNullException(nameof(json));
            var table = JsonUtility.FromJson<LocalizationTable>(json.text);
            if (table == null) throw new FormatException($"本地化 JSON 内容无效：{json.name}");
            if (table.entries == null) table.entries = Array.Empty<LocalizationTextEntry>();
            return table;
        }

        public Dictionary<string, string> ToDictionary()
        {
            var result = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var entry in entries) result.Add(entry.Key, entry.Text);
            return result;
        }
    }
}
