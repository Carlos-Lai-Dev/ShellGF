using System;
using System.Collections.Generic;
using UnityEngine;

namespace ShellGF.Runtime.Audio
{
    /// <summary>可在编辑器中维护的音频枚举、资源引用、预加载与保留期限。</summary>
    [CreateAssetMenu(menuName = "ShellGF/配置/音频目录", fileName = "AudioCatalog")]
    public sealed class AudioCatalog : ScriptableObject
    {
        [SerializeField] private AudioEntry[] entries = Array.Empty<AudioEntry>();
        [NonSerialized] private Dictionary<AudioId, AudioEntry> entryMap;
        internal AudioEntry[] Entries => entries;

        private void OnEnable() => entryMap = null;
        private void OnValidate() => entryMap = null;

        internal bool TryGetKey(AudioId id, out string key)
        {
            key = null;
            if (id == AudioId.None) return false;
            if (entryMap == null) RebuildEntryMap();
            if (!entryMap.TryGetValue(id, out var entry)) return false;
            key = entry.Key;
            return !string.IsNullOrEmpty(key);
        }

        internal float GetVolume(AudioId id)
        {
            if (id == AudioId.None) return 1f;
            if (entryMap == null) RebuildEntryMap();
            return entryMap.TryGetValue(id, out var entry) ? entry.Volume : 1f;
        }

        private void RebuildEntryMap()
        {
            var map = new Dictionary<AudioId, AudioEntry>(entries != null ? entries.Length : 0);
            if (entries != null)
            {
                for (int i = 0; i < entries.Length; i++)
                {
                    var entry = entries[i];
                    if (entry == null || entry.Id == AudioId.None || map.ContainsKey(entry.Id)) continue;
                    if (!string.IsNullOrEmpty(entry.Key)) map.Add(entry.Id, entry);
                }
            }
            entryMap = map;
        }
    }
}
