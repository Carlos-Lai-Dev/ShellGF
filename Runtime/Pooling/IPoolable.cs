namespace ShellGF.Runtime.Pooling
{
    /// <summary>预制体脚本可选实现；不要求额外挂载统一组件。</summary>
    public interface IPoolable
    {
        /// <summary>每次取出并激活后调用，用于重置数据、开始本次表现。</summary>
        void OnSpawned();
        /// <summary>正常归还、停用前调用；彻底销毁仍使用 Unity 的 OnDisable / OnDestroy。</summary>
        void OnReturned();
    }
}
