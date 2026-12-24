using System;
using System.Collections.Generic;
using UnityEngine;

namespace ShellGF.Runtime.Settings
{
    /// <summary>分辨率枚举与宽高的统一配置，同时提供设置下拉框选项。</summary>
    [CreateAssetMenu(menuName = "ShellGF/配置/显示目录", fileName = "DisplayCatalog")]
    public sealed class DisplayCatalog : ScriptableObject
    {
        [Serializable]
        private sealed class ResolutionEntry
        {
            [SerializeField] private DisplayResolution id;
            [SerializeField] private Vector2Int size;

            public DisplayResolution Id => id;
            public Vector2Int Size => size;
        }

        [SerializeField] private ResolutionEntry[] resolutions = Array.Empty<ResolutionEntry>();

        public Vector2Int GetSize(DisplayResolution id) => resolutions[GetIndex(id)].Size;
        public DisplayResolution GetResolution(int index) => resolutions[index].Id;

        public int GetIndex(DisplayResolution id)
        {
            for (int i = 0; i < resolutions.Length; i++)
                if (resolutions[i].Id == id) return i;
            throw new ArgumentOutOfRangeException(nameof(id), id, $"分辨率尚未在 {name} 中配置。");
        }

        public List<string> GetOptions()
        {
            var options = new List<string>(resolutions.Length);
            foreach (var option in resolutions)
                options.Add(option.Size.x.ToString() + " × " + option.Size.y.ToString());
            return options;
        }
    }
}
