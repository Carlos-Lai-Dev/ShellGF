using System;
using ShellGF.Runtime.Resources;
using UnityEngine;
using UnityEngine.AddressableAssets;

namespace ShellGF.Runtime.UI
{
    /// <summary>一个固定界面的标识、Addressables 预制体引用、显示层级与保留期限。</summary>
    [Serializable]
    public sealed class UIEntry
    {
        [SerializeField] private UIKey id;
        [SerializeField, Tooltip("拖入已登记到 Addressables 的 UI 预制体，根物体需要 UIPanel 组件。")]
        private AssetReferenceGameObject prefab;
        [SerializeField] private UILayer layer;
        [SerializeField, Tooltip("随场景释放：转场全黑后销毁界面并释放资源；常驻：跨场景保留缓存，转场时仍会关闭。")]
        private ResourceLifetime lifetime;

        public UIKey Id => id;
        public UILayer Layer => layer;
        public ResourceLifetime Lifetime => lifetime;
        internal string Key => prefab?.RuntimeKey?.ToString();
    }
}
