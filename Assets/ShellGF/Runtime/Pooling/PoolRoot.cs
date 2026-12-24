using UnityEngine;

namespace ShellGF.Runtime.Pooling
{
    /// <summary>可编辑的对象池根预制体，未激活的 Idle 节点存放闲置对象。</summary>
    [DisallowMultipleComponent]
    public sealed class PoolRoot : MonoBehaviour
    {
        [SerializeField, Tooltip("在预制体中保持此节点未激活，预热时不会提前触发对象的 Awake / OnEnable。")]
        private Transform idleRoot;

        public Transform IdleRoot => idleRoot;
    }
}
