using UnityEngine;

namespace ShellGF.Runtime.Resources
{
    /// <summary>资源缓存的保留期限，供目录映射和通用自动加载使用；常驻资源仍在所属模块关闭时释放。</summary>
    public enum ResourceLifetime
    {
        [InspectorName("随场景释放")]
        Scene = 0,
        [InspectorName("常驻")]
        Persistent = 1
    }
}
