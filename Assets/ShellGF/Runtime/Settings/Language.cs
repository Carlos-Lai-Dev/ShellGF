using UnityEngine;

namespace ShellGF.Runtime.Settings
{
    /// <summary>当前支持的语言，编号用于用户设置，已有编号保持不变。</summary>
    public enum Language
    {
        [InspectorName("简体中文")]
        Chinese = 0,
        [InspectorName("English")]
        English = 1,
        [InspectorName("日本語")]
        Japanese = 2,
        [InspectorName("한국어")]
        Korean = 3
    }
}
