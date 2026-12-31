using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using ShellGF.Runtime.Core;
using UnityEngine;
using UnityEngine.EventSystems;

namespace ShellGF.Runtime.UI
{
    /// <summary>两条独立 FIFO 队列：短提示自动结束，确认框等待确定或取消。</summary>
    public sealed class PromptModule : IFrameworkModule
    {
        private readonly UIModule ui;
        private readonly PromptQueue tips;
        private readonly PromptQueue confirmations;
        private int version;
        private bool clearing;
        private bool stopped;
        public bool IsInitialized { get; private set; }

        public PromptModule(UIModule ui)
            : this(ui, new UIKey("TipPopup"), new UIKey("ConfirmationPopup"))
        {
        }

        public PromptModule(UIModule ui, UIKey tipKey, UIKey confirmationKey)
        {
            this.ui = ui ?? throw new ArgumentNullException(nameof(ui));
            if (!tipKey.IsValid) throw new ArgumentException("短提示界面标识不能为空。", nameof(tipKey));
            if (!confirmationKey.IsValid) throw new ArgumentException("确认弹窗界面标识不能为空。", nameof(confirmationKey));
            tips = new PromptQueue(tipKey);
            confirmations = new PromptQueue(confirmationKey);
        }

        public UniTask InitializeAsync()
        {
            if (stopped) throw new InvalidOperationException("提示模块已关闭，请创建新的实例。");
            if (IsInitialized) return UniTask.CompletedTask;
            if (!ui.IsInitialized) throw new InvalidOperationException("请先初始化 UI 模块。");
            ui.ClosingAll += Clear;
            IsInitialized = true;
            return UniTask.CompletedTask;
        }

        public void ShowTip(string key, params object[] arguments) => Enqueue(tips, key, arguments).Forget();

        /// <summary>普通按钮可传入普通方法；仅点击确定且当前请求仍有效时执行。</summary>
        public void Confirm(string key, Action onConfirmed, params object[] arguments)
            => ConfirmAndInvokeAsync(key, onConfirmed, arguments).Forget();

        public UniTask<bool> ConfirmAsync(string key, params object[] arguments)
            => Enqueue(confirmations, key, arguments);

        private async UniTask ConfirmAndInvokeAsync(string key, Action onConfirmed, object[] arguments)
        {
            if (await ConfirmAsync(key, arguments)) onConfirmed?.Invoke();
        }

        private UniTask<bool> Enqueue(PromptQueue queue, string key, object[] arguments)
        {
            if (!IsInitialized || !ui.IsInitialized) throw new InvalidOperationException("提示模块尚未就绪或已经关闭。");
            if (clearing || !ui.InputEnabled) return UniTask.FromResult(false);
            var request = new PromptRequest(key, arguments, version);
            queue.Pending.Enqueue(request);
            var operation = RunAsync(queue, request);
            ContinueQueueAsync(queue, version).Forget();
            return operation;
        }

        private void StartNext(PromptQueue queue)
        {
            if (!IsInitialized || clearing || queue.Current != null || queue.Pending.Count == 0) return;
            queue.Current = queue.Pending.Dequeue();
            queue.Current.Turn.TrySetResult(true);
        }

        private async UniTask<bool> RunAsync(PromptQueue queue, PromptRequest request)
        {
            if (!await request.Turn.Task) return false;
            UIPanel panel = null;
            GameObject previousSelection = queue == confirmations && EventSystem.current != null
                ? EventSystem.current.currentSelectedGameObject : null;
            bool accepted = false;
            try
            {
                panel = await ui.OpenAsync(queue.Id);
                if (request.Version == version)
                {
                    ((IPromptView)panel).Present(request.Key, request.Arguments, request.Completion);
                    accepted = await request.Completion.Task;
                }
            }
            catch (OperationCanceledException) { } // 玩家关闭加载中的提示或批量清理。
            finally
            {
                if (panel != null)
                {
                    panel.RequestClose();
                    try { await panel.WaitForCloseAsync(); }
                    catch (OperationCanceledException) { accepted = false; } // 关闭动画期间被强制释放。
                }
                if (request.Version == version && ui.IsInitialized && ui.InputEnabled &&
                    previousSelection != null && previousSelection.activeInHierarchy && EventSystem.current != null)
                    EventSystem.current.SetSelectedGameObject(previousSelection);
                queue.Current = null;
                if (IsInitialized) ContinueQueueAsync(queue, version).Forget();
            }
            return accepted && request.Version == version && IsInitialized;
        }

        private async UniTask ContinueQueueAsync(PromptQueue queue, int expectedVersion)
        {
            // 先交付上一条结果，让业务有机会转场、清空队列，再显示下一条。
            await UniTask.Yield();
            if (expectedVersion == version) StartNext(queue);
        }

        /// <summary>取消全部请求并关闭提示，确认返回 false；缓存释放由 UI 模块管理。</summary>
        public void Clear()
        {
            if (clearing) return;
            clearing = true;
            version++;
            try
            {
                Cancel(tips);
                Cancel(confirmations);
            }
            finally { clearing = false; }
        }

        private void Cancel(PromptQueue queue)
        {
            while (queue.Pending.Count > 0) queue.Pending.Dequeue().Turn.TrySetResult(false);
            queue.Current?.Completion.TrySetResult(false);
            ui.Close(queue.Id);
        }

        public UniTask ShutdownAsync()
        {
            if (stopped) return UniTask.CompletedTask;
            stopped = true;
            IsInitialized = false;
            ui.ClosingAll -= Clear;
            Clear();
            return UniTask.CompletedTask;
        }

        private sealed class PromptQueue
        {
            public readonly UIKey Id;
            public readonly Queue<PromptRequest> Pending = new Queue<PromptRequest>();
            public PromptRequest Current;
            public PromptQueue(UIKey id) => Id = id;
        }

        private sealed class PromptRequest
        {
            public readonly string Key;
            public readonly object[] Arguments;
            public readonly int Version;
            public readonly UniTaskCompletionSource<bool> Turn = new UniTaskCompletionSource<bool>();
            public readonly UniTaskCompletionSource<bool> Completion = new UniTaskCompletionSource<bool>();

            public PromptRequest(string key, object[] arguments, int version)
            { Key = key; Arguments = arguments; Version = version; }
        }
    }
}
