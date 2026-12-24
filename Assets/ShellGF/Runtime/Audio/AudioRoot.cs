using UnityEngine;

namespace ShellGF.Runtime.Audio
{
    /// <summary>音频容器预制体，只保存音源模板和闲置音源池节点。</summary>
    [DisallowMultipleComponent]
    public sealed class AudioRoot : MonoBehaviour
    {
        [SerializeField] private Transform poolRoot;
        [SerializeField, Tooltip("二维音源预制体；启用组件和物体，关闭自动播放，AudioClip 留空。")]
        private AudioSource sourcePrefab;
        internal Transform PoolRoot => poolRoot;
        internal AudioSource SourcePrefab => sourcePrefab;
    }
}
