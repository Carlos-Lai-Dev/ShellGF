using Cysharp.Threading.Tasks;

namespace ShellGF.Runtime.UI
{
    /// <summary>提示队列向已打开的界面交付文案；界面在展示结束或用户选择后完成结果。</summary>
    public interface IPromptView
    {
        void Present(string key, object[] arguments, UniTaskCompletionSource<bool> completion);
    }
}
