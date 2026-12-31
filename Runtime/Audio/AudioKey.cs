using System;
using UnityEngine;

namespace ShellGF.Runtime.Audio
{
    /// <summary>轻量强类型音频标识；底层存储字符串，解耦框架核心与具体游戏枚举。</summary>
    [Serializable]
    public struct AudioKey : IEquatable<AudioKey>
    {
        public static readonly AudioKey None = default;

        [SerializeField] private string value;

        public string Value => value ?? string.Empty;
        public bool IsValid => !string.IsNullOrWhiteSpace(value);

        public AudioKey(string value)
        {
            this.value = string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim();
        }

        public bool Equals(AudioKey other) => string.Equals(Value, other.Value, StringComparison.Ordinal);
        public override bool Equals(object obj) => obj is AudioKey other && Equals(other);
        public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(Value);
        public override string ToString() => Value;

        public static bool operator ==(AudioKey left, AudioKey right) => left.Equals(right);
        public static bool operator !=(AudioKey left, AudioKey right) => !left.Equals(right);
    }
}
