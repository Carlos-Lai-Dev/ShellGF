using System;
using UnityEngine;

namespace ShellGF.Runtime.UI
{
    /// <summary>轻量强类型界面标识；底层存储字符串，解耦框架核心与具体游戏枚举。</summary>
    [Serializable]
    public struct UIKey : IEquatable<UIKey>
    {
        public static readonly UIKey None = default;

        [SerializeField] private string value;

        public string Value => value ?? string.Empty;
        public bool IsValid => !string.IsNullOrWhiteSpace(value);

        public UIKey(string value)
        {
            this.value = string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim();
        }

        public bool Equals(UIKey other) => string.Equals(Value, other.Value, StringComparison.Ordinal);
        public override bool Equals(object obj) => obj is UIKey other && Equals(other);
        public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(Value);
        public override string ToString() => Value;

        public static bool operator ==(UIKey left, UIKey right) => left.Equals(right);
        public static bool operator !=(UIKey left, UIKey right) => !left.Equals(right);
    }
}
