using System;
using System.IO;
using UnityEngine;

namespace ShellGF.Runtime.Saving
{
    /// <summary>基于 PlayerPrefs 的存档存储后端（默认用于 WebGL / H5，底层自动同步浏览器 IndexedDB），以 Base64 保存加密字节。</summary>
    public sealed class PlayerPrefsSaveStorage : ISaveStorage
    {
        private const string DefaultKeyPrefix = "ShellGF.Save";
        private readonly string keyPrefix;
        private readonly string mainKey;
        private readonly string backupKey;
        private readonly string beforeRestoreKey;

        public PlayerPrefsSaveStorage(string keyPrefix = DefaultKeyPrefix)
        {
            if (string.IsNullOrWhiteSpace(keyPrefix))
                throw new ArgumentException("存档键前缀不能为空。", nameof(keyPrefix));
            this.keyPrefix = keyPrefix;
            mainKey = keyPrefix + ".Main";
            backupKey = keyPrefix + ".Bak";
            beforeRestoreKey = keyPrefix + ".BeforeRestore";
        }

        public bool Exists() => PlayerPrefs.HasKey(mainKey) && !string.IsNullOrEmpty(PlayerPrefs.GetString(mainKey));

        public bool HasBackup() => PlayerPrefs.HasKey(backupKey) && !string.IsNullOrEmpty(PlayerPrefs.GetString(backupKey));

        public byte[] Read() => ReadKey(mainKey);

        public byte[] ReadBackup() => ReadKey(backupKey);

        public void Write(byte[] bytes, bool rotateBackup)
        {
            if (rotateBackup && Exists())
                PlayerPrefs.SetString(backupKey, PlayerPrefs.GetString(mainKey));
            PlayerPrefs.SetString(mainKey, Convert.ToBase64String(bytes));
            PlayerPrefs.Save();
        }

        public void RestoreFromBackup(byte[] backupBytes)
        {
            if (Exists())
                PlayerPrefs.SetString(beforeRestoreKey, PlayerPrefs.GetString(mainKey));
            PlayerPrefs.SetString(mainKey, Convert.ToBase64String(backupBytes));
            PlayerPrefs.Save();
        }

        public void QuarantineMain(string tag)
        {
            if (!PlayerPrefs.HasKey(mainKey)) return;
            string safeTag = string.IsNullOrWhiteSpace(tag) ? "corrupt" : tag;
            string raw = PlayerPrefs.GetString(mainKey);
            if (!string.IsNullOrEmpty(raw))
                PlayerPrefs.SetString(keyPrefix + "." + safeTag, raw);
            PlayerPrefs.DeleteKey(mainKey);
            PlayerPrefs.Save();
        }

        public void Clear()
        {
            PlayerPrefs.DeleteKey(mainKey);
            PlayerPrefs.DeleteKey(backupKey);
            PlayerPrefs.DeleteKey(beforeRestoreKey);
            PlayerPrefs.Save();
        }

        private static byte[] ReadKey(string key)
        {
            if (!PlayerPrefs.HasKey(key)) return null;
            string encoded = PlayerPrefs.GetString(key);
            if (string.IsNullOrEmpty(encoded)) return null;
            try { return Convert.FromBase64String(encoded); }
            catch (FormatException error) { throw new InvalidDataException("存档编码内容已损坏。", error); }
        }
    }
}
