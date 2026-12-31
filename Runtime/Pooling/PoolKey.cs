using System;
using UnityEngine;

namespace ShellGF.Runtime.Pooling
{
    /// <summary>轻量强类型对象池标识；底层存储字符串，解耦框架核心与具体游戏枚举。</summary>
    [Serializable]
    public struct PoolKey : IEquatable<PoolKey>
    {
        public static readonly PoolKey None = default;

        [SerializeField] private string value;

        public string Value => value ?? string.Empty;
        public bool IsValid => !string.IsNullOrWhiteSpace(value);

        public PoolKey(string value)
        {
            this.value = string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim();
        }

        public bool Equals(PoolKey other) => string.Equals(Value, other.Value, StringComparison.Ordinal);
        public override bool Equals(object obj) => obj is PoolKey other && Equals(other);
        public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(Value);
        public override string ToString() => Value;

        public static bool operator ==(PoolKey left, PoolKey right) => left.Equals(right);
        public static bool operator !=(PoolKey left, PoolKey right) => !left.Equals(right);
    }
}
