using System;
using ShellGF.Runtime.Resources;
using UnityEngine;
using UnityEngine.AddressableAssets;

namespace ShellGF.Runtime.Audio
{
    /// <summary>音频标识对应的 Addressables 资源引用、预加载选项与保留期限。</summary>
    [Serializable]
    public sealed class AudioEntry
    {
        [SerializeField] private AudioKey id;
        [SerializeField, Tooltip("拖入已登记到 Addressables 的音频，运行时转换为 key 加载。")]
        private AssetReferenceT<AudioClip> clip = new AssetReferenceT<AudioClip>(string.Empty);
        [SerializeField, Tooltip("模块初始化时提前准备此音频，适合按钮等需要即时播放的声音。")]
        private bool preload;
        [SerializeField, Tooltip("随场景释放：转场全黑后停止播放并释放缓存；常驻：保留到模块关闭。Preload 只控制启动加载，不改变保留期限。")]
        private ResourceLifetime lifetime;
        [SerializeField, Range(0.05f, 1.5f), Tooltip("单条音频的独立混音音量系数（1 = 原始电平）。")]
        private float volume = 1f;

        public AudioKey Id => id;
        public string Key => clip?.RuntimeKey?.ToString();
        public bool Preload => preload;
        public ResourceLifetime Lifetime => lifetime;
        public float Volume => volume > 0.0001f ? volume : 1f;
    }
}
