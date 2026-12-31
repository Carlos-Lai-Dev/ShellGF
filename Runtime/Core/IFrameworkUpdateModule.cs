namespace ShellGF.Runtime.Core
{
    /// <summary>需要逐帧更新的模块；由 FrameworkHost 按注册顺序调用。</summary>
    public interface IFrameworkUpdateModule : IFrameworkModule
    {
        /// <param name="deltaTime">受 Time.timeScale 影响的游戏时间。</param>
        /// <param name="unscaledDeltaTime">不受暂停影响的真实时间。</param>
        void OnUpdate(float deltaTime, float unscaledDeltaTime);
    }
}
