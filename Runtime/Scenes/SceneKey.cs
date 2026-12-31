using System;
using UnityEngine;

namespace ShellGF.Runtime.Scenes
{
    /// <summary>轻量强类型场景标识；底层存储字符串，解耦框架核心与具体游戏枚举。</summary>
    [Serializable]
    public struct SceneKey : IEquatable<SceneKey>
    {
        public static readonly SceneKey None = default;

        [SerializeField] private string value;

        public string Value => value ?? string.Empty;
        public bool IsValid => !string.IsNullOrWhiteSpace(value);

        public SceneKey(string value)
        {
            this.value = string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim();
        }

        public bool Equals(SceneKey other) => string.Equals(Value, other.Value, StringComparison.Ordinal);
        public override bool Equals(object obj) => obj is SceneKey other && Equals(other);
        public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(Value);
        public override string ToString() => Value;

        public static bool operator ==(SceneKey left, SceneKey right) => left.Equals(right);
        public static bool operator !=(SceneKey left, SceneKey right) => !left.Equals(right);
    }
}
