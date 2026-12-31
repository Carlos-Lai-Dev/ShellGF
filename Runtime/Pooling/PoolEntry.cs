using System;
using ShellGF.Runtime.Resources;
using UnityEngine;
using UnityEngine.AddressableAssets;

namespace ShellGF.Runtime.Pooling
{
    /// <summary>一个预制体池的资源、预热数量、闲置上限与保留期限。</summary>
    [Serializable]
    public sealed class PoolEntry
    {
        [SerializeField] private PoolKey id;
        [SerializeField, Tooltip("拖入已登记到 Addressables 的预制体，运行时转换为 key 加载。")]
        private AssetReferenceGameObject prefab;
        [SerializeField, Min(0), Tooltip("首次准备此池时提前创建的闲置对象数；大于零时启动阶段自动预热。数量不超过闲置上限。")]
        private int prewarmCount;
        [SerializeField, Min(0), Tooltip("最多保留多少个归还后的闲置对象；不限制同时取出的数量。零表示归还时销毁。")]
        private int maxIdleCount = 16;
        [SerializeField, Tooltip("随场景释放：转场销毁此池的全部实例并释放预制体；常驻：转场归还在用对象，保留池和闲置缓存。")]
        private ResourceLifetime lifetime;

        public PoolKey Id => id;
        public int PrewarmCount => Mathf.Clamp(prewarmCount, 0, MaxIdleCount);
        public int MaxIdleCount => Mathf.Max(0, maxIdleCount);
        public ResourceLifetime Lifetime => lifetime;
        internal string Key => prefab?.RuntimeKey?.ToString();
    }
}
