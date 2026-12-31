using System;
using UnityEngine;

namespace ShellGF.Runtime.Settings
{
    /// <summary>基于 PlayerPrefs 的用户设置存储后端（默认用于 WebGL / H5，底层自动同步浏览器 IndexedDB）。</summary>
    public sealed class PlayerPrefsSettingsStorage : ISettingsStorage
    {
        private const string DefaultKey = "ShellGF.Settings";
        private readonly string storageKey;

        public PlayerPrefsSettingsStorage(string storageKey = DefaultKey)
        {
            if (string.IsNullOrWhiteSpace(storageKey))
                throw new ArgumentException("设置存储键不能为空白。", nameof(storageKey));
            this.storageKey = storageKey;
        }

        public string Read()
        {
            if (!PlayerPrefs.HasKey(storageKey)) return null;
            string json = PlayerPrefs.GetString(storageKey, string.Empty);
            return string.IsNullOrEmpty(json) ? null : json;
        }

        public void Write(string json)
        {
            if (json == null) throw new ArgumentNullException(nameof(json));
            PlayerPrefs.SetString(storageKey, json);
            PlayerPrefs.Save();
        }

        public void Clear()
        {
            PlayerPrefs.DeleteKey(storageKey);
            PlayerPrefs.Save();
        }
    }
}
