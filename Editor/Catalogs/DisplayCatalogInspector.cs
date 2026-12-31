using System;
using System.Collections.Generic;
using ShellGF.Runtime.Settings;
using UnityEditor;
using UnityEngine;

namespace ShellGF.Editor.Catalogs
{
    [CustomEditor(typeof(DisplayCatalog))]
    public sealed class DisplayCatalogInspector : ResourceCatalogInspector
    {
        private string resolvedSourcePath;
        protected override Type IdType => typeof(DisplayResolution);
        protected override string SourcePath => resolvedSourcePath ??= EnumSourceWriter.ResolveEnumSourcePath(typeof(DisplayResolution));
        protected override string ResourcePropertyPath => null;
        protected override string EntriesPropertyPath => "resolutions";
        protected override bool HasNoneId => false;
        protected override string HelpText => "选择分辨率枚举并填写宽高，列表顺序对应设置下拉框。新增枚举可使用 R2560x1440 等名称；编号 0 是默认分辨率，保留不删。";

        protected override void InitializeEntry(SerializedProperty entry)
        {
            entry.FindPropertyRelative("size").vector2IntValue = Vector2Int.zero;
        }

        protected override void ValidateMappings(out string error, out string warning)
        {
            base.ValidateMappings(out error, out warning);
            var errors = new List<string>();
            if (!string.IsNullOrEmpty(error)) errors.Add(error);
            var entries = serializedObject.FindProperty(EntriesPropertyPath);
            for (int i = 0; i < entries.arraySize; i++)
            {
                var size = entries.GetArrayElementAtIndex(i).FindPropertyRelative("size").vector2IntValue;
                if (size.x <= 0 || size.y <= 0)
                    errors.Add($"第 {i + 1} 行的分辨率宽高必须大于 0。");
            }
            error = string.Join("\n", errors);
        }
    }
}
