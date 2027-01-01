using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using ShellGF.Runtime.Resources;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if DOTWEEN
using DG.Tweening;
#endif

namespace ShellGF.Runtime.UI
{
    /// <summary>
    /// UI 预制体根物体上的界面基类，必须配合 RectTransform 使用。
    /// 界面附加资源通过 Resources 属性（面板的 ResourceScope）加载，RequestClose 只隐藏并保留资源，显式 Release 时统一释放。
    /// OnOpened、OnClosed 是同步通知，生命周期的异步加载由 UIModule 管理。
    /// 业务通知和动画回调可能立即关闭或释放面板，所以通知后需要重新确认状态。
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    [RequireComponent(typeof(Canvas), typeof(CanvasGroup), typeof(GraphicRaycaster))]
    [DisallowMultipleComponent]
    public class UIPanel : MonoBehaviour
    {
        private sealed class ButtonFeedback
        {
            public readonly Button Button;
            public readonly Button.ButtonClickedEvent Original;
            public readonly Button.ButtonClickedEvent Routed = new Button.ButtonClickedEvent();

            public ButtonFeedback(Button button)
            {
                Button = button;
                Original = button.onClick;
            }
        }

        private readonly Dictionary<Button, ButtonFeedback> buttonFeedbacks = new Dictionary<Button, ButtonFeedback>();
        private int feedbackVersion;
        private Action<bool> close;
        private UIRoot uiRoot;
        private UniTaskCompletionSource closeCompleted;
        private UITweenPlayback playback;
        private PanelState state = PanelState.Hidden;
        private bool closeRequested;
        private bool pendingRestoreWindow = true;
        private RectTransform panelRect;
        private Vector3 visiblePosition, visibleScale;
        private Quaternion visibleRotation;
        private bool hasVisiblePose;
        public ResourceScope Resources { get; private set; }
        public bool IsOpen => state == PanelState.Opening || state == PanelState.Visible;
        public bool IsOpening => state == PanelState.Opening;
        public bool IsClosing => state == PanelState.Closing;
        internal bool CloseRequested => closeRequested;
        public CanvasGroup Visibility { get; private set; }
        public bool HasOpeningAnimation =>
            UITweenPlayback.IsDotweenEnabled && uiRoot != null && uiRoot.EnablePanelTransition && uiRoot.OpenDuration > 0f;
        public bool HasClosingAnimation =>
            UITweenPlayback.IsDotweenEnabled && uiRoot != null && uiRoot.EnablePanelTransition && uiRoot.CloseDuration > 0f;
        public float OpeningAlpha => uiRoot != null ? uiRoot.OpeningAlpha : 0f;
        internal void CancelPendingClose()
        {
            closeRequested = false;
            pendingRestoreWindow = true;
        }

        /// <summary>可直接绑定关闭按钮；隐藏后保留实例和资源，重复关闭安全。</summary>
        public void RequestClose() => close?.Invoke(true);

        /// <summary>使用 UIRoot 的免费版 DOTween 参数播放当前按钮气泡反馈；未启用或无 DOTween 时直接完成。</summary>
        public UniTask PlayButtonAnimationAsync(Transform button)
        {
            if (uiRoot == null || !uiRoot.EnableButtonBubble) return UniTask.CompletedTask;
            return UITweenPlayback.PlayButtonBubbleAsync(button, uiRoot.ButtonScale, uiRoot.ButtonHalfDuration);
        }

        /// <summary>按钮的统一表现，派生基类可在这里组合音效；业务回调不需要等待。</summary>
        protected virtual UniTask PlayButtonFeedbackAsync(Button button) => PlayButtonAnimationAsync(button.transform);

        private void InitializeButtonFeedback()
        {
            // 固定路由随按钮实例保留；新生成的按钮补一次初始化，已销毁按钮不再持有。
            List<Button> removed = null;
            foreach (var button in buttonFeedbacks.Keys)
            {
                if (button != null) continue;
                removed ??= new List<Button>();
                removed.Add(button);
            }
            if (removed != null)
                foreach (var button in removed) buttonFeedbacks.Remove(button);
            foreach (var button in GetComponentsInChildren<Button>(true))
            {
                if (button.GetComponentInParent<UIPanel>(true) != this || buttonFeedbacks.ContainsKey(button)) continue;
                var feedback = new ButtonFeedback(button);
                feedback.Routed.AddListener(() => ConfirmAndInvokeAsync(feedback).Forget());
                buttonFeedbacks.Add(button, feedback);
                button.onClick = feedback.Routed;
            }
        }

        private void SetButtonEvents(bool business)
        {
            foreach (var feedback in buttonFeedbacks.Values)
                if (feedback.Button != null)
                    feedback.Button.onClick = business ? feedback.Original : feedback.Routed;
        }

        private void InvokeClosed()
        {
            SetButtonEvents(true);
            try { OnClosed(); }
            finally { SetButtonEvents(false); }
        }

        private async UniTask ConfirmAndInvokeAsync(ButtonFeedback feedback)
        {
            if (!IsOpen || !Visibility.interactable) return;
            int version = feedbackVersion;
            Visibility.interactable = false;
            try
            {
                await PlayButtonFeedbackAsync(feedback.Button);
                if (this != null && IsOpen && version == feedbackVersion && feedback.Button != null &&
                    ReferenceEquals(feedback.Button.onClick, feedback.Routed))
                    feedback.Original.Invoke();
            }
            catch (OperationCanceledException) { }
            finally
            {
                // 旧反馈不能在关闭、重开后触发旧监听或解除新一轮交互锁。
                if (version == feedbackVersion && this != null && state == PanelState.Visible)
                    Visibility.interactable = true;
            }
        }

        internal void Bind(ResourceScope resources, UIRoot root, Action<bool> requestClose)
        {
            uiRoot = root;
            Resources = resources;
            close = requestClose;
            panelRect = (RectTransform)transform;
            Visibility = GetComponent<CanvasGroup>();
            InitializeButtonFeedback();
            SetVisible(false);
        }

        internal void NotifyOpened()
        {
            feedbackVersion++;
            // 先恢复上次正常显示的姿态，避免关闭动画留下 scale=0 或屏幕外位置。
            RestoreVisiblePose();
            state = PanelState.Opening;
            SetVisible(true);
            ClearSelection();
            if (this == null || !IsOpen) return;
            // 只在首次加载时激活；切换激活与 OnOpened 均在原事件上执行，确保 Awake/OnEnable/OnOpened 绑定的按钮不破坏路由。
            SetButtonEvents(true);
            try
            {
                if (!gameObject.activeSelf) gameObject.SetActive(true);
                // OnEnable 中允许请求关闭，此时不能继续发出打开通知。
                if (this != null && IsOpen)
                {
                    OnOpened();
                    if (this != null && IsOpen) InitializeButtonFeedback();
                }
            }
            catch
            {
                // 业务 OnOpened 抛异常时回滚至 Hidden，避免面板永久卡死在 Opening 并拦截全屏射线。
                if (this != null && state == PanelState.Opening)
                {
                    state = PanelState.Hidden;
                    closeRequested = false;
                    pendingRestoreWindow = true;
                    SetVisible(false);
                }
                throw;
            }
            finally { SetButtonEvents(false); }
            if (this == null || !IsOpen) return;
            // 业务刷新允许调整布局；动画开始前保存本次的正常显示姿态。
            CaptureVisiblePose();
            bool hasOpening = HasOpeningAnimation;
            if (hasOpening)
            {
                Visibility.alpha = OpeningAlpha;
                PlayBubbleScale(opening: true);
                PlayAutomatic(true);
                return;
            }
            CompleteOpen();
        }

        /// <summary>入场完成后恢复交互；由框架自动播放的完成通知调用。</summary>
        private void CompleteOpen()
        {
            if (!IsOpening) return;
            StopTransition();
            if (this == null || !IsOpening) return;
            // 恢复入场动画前记录的标准姿态，避免动画被提前截断时把过冲缩放固化到 visibleScale 导致持续漂移。
            RestoreVisiblePose();
            if (Visibility != null) Visibility.alpha = 1f;
            state = PanelState.Visible;
            if (closeRequested)
            {
                bool restoreWindow = pendingRestoreWindow;
                closeRequested = false;
                pendingRestoreWindow = true;
                // 回到模块执行打开期间排队的关闭请求，保留原始 restoreWindow 语义以防破坏窗口栈。
                close?.Invoke(restoreWindow);
            }
            else if (Visibility != null)
            {
                Visibility.interactable = true;
            }
        }

        internal void NotifyClosed(bool restoreWindow = true)
        {
            if (!IsOpen) return;
            if (IsOpening)
            {
                closeRequested = true;
                pendingRestoreWindow = restoreWindow;
                return;
            }
            // 同时保留打开后由业务或拖动调整的正常位置，随后才让退场动画修改它。
            CaptureVisiblePose();
            state = PanelState.Closing;
            closeCompleted = new UniTaskCompletionSource();
            // 只禁用当前界面的标准控件；自身图形在退场期间继续参与射线检测。
            Visibility.interactable = false;
            Visibility.blocksRaycasts = true;
            ClearSelection();
            if (this == null || !IsClosing) return;
            feedbackVersion++;
            InvokeClosed();
            if (this == null || !IsClosing) return;
            if (HasClosingAnimation)
            {
                PlayBubbleScale(opening: false);
                PlayAutomatic(false);
                return;
            }
            CompleteClose();
        }

        /// <summary>退场完成后隐藏并允许重新打开；自动动画由框架调用。</summary>
        private void CompleteClose()
        {
            if (!IsClosing) return;
            StopTransition();
            if (this == null || !IsClosing) return;
            state = PanelState.Hidden;
            SetVisible(false);
            var completed = closeCompleted;
            closeCompleted = null;
            // 最后通知等待者；其同步续体可能立刻重新显示窗口，不能再覆盖新状态。
            completed?.TrySetResult();
        }

        /// <summary>等待关闭，包括入场中排队的关闭；强制释放时取消等待。</summary>
        public async UniTask WaitForCloseAsync()
        {
            if (IsOpening && closeRequested)
                await UniTask.WaitUntil(() => this == null || !IsOpening);
            if (this == null || state == PanelState.Released) throw new OperationCanceledException();
            if (closeCompleted != null) await closeCompleted.Task;
        }

        private void PlayAutomatic(bool opening)
        {
            var expectedState = opening ? PanelState.Opening : PanelState.Closing;
            if (this == null || state != expectedState || uiRoot == null) return;
            float duration = opening ? uiRoot.OpenDuration : uiRoot.CloseDuration;
            var next = UITweenPlayback.CreateCanvasFade(
                Visibility,
                opening ? 1f : 0f,
                duration,
                opening ? (Action)CompleteOpen : CompleteClose,
                () => CompleteInterruptedAnimation(opening));
            if (next == null)
            {
                CompleteInterruptedAnimation(opening);
                return;
            }
            if (state != expectedState) { next.Dispose(); return; }
            playback = next;
            next.Play();
        }

        private void CompleteInterruptedAnimation(bool opening)
        {
            if (this == null || state != (opening ? PanelState.Opening : PanelState.Closing)) return;
            if (opening)
            {
                RestoreVisiblePose();
                Visibility.alpha = 1f;
                CompleteOpen();
            }
            else CompleteClose();
        }

        private void PlayBubbleScale(bool opening)
        {
#if DOTWEEN
            if (panelRect == null) return;
            DOTween.Kill(panelRect);
            if (opening)
            {
                panelRect.localScale = visibleScale * 0.84f;
                DOTween.To(() => panelRect.localScale, s => panelRect.localScale = s, visibleScale, 0.22f)
                    .SetTarget(panelRect)
                    .SetEase(Ease.OutBack)
                    .SetUpdate(true)
                    .SetLink(gameObject, LinkBehaviour.KillOnDestroy);
            }
            else
            {
                DOTween.To(() => panelRect.localScale, s => panelRect.localScale = s, visibleScale * 0.86f, 0.18f)
                    .SetTarget(panelRect)
                    .SetEase(Ease.InBack)
                    .SetUpdate(true)
                    .SetLink(gameObject, LinkBehaviour.KillOnDestroy);
            }
#endif
        }

        private void OnDestroy() => StopTransition();

        private void StopTransition()
        {
#if DOTWEEN
            if (panelRect != null) DOTween.Kill(panelRect);
#endif
            var previous = playback;
            playback = null;
            previous?.Dispose();
        }

        private void ClearSelection()
        {
            var events = EventSystem.current;
            if (events != null && events.currentSelectedGameObject != null &&
                events.currentSelectedGameObject.transform.IsChildOf(transform))
                events.SetSelectedGameObject(null);
        }

        internal void NotifyReleased()
        {
            bool wasOpen = IsOpen;
            state = PanelState.Released;
            feedbackVersion++;
            closeRequested = false;
            pendingRestoreWindow = true;
            close = null;
            var completed = closeCompleted;
            closeCompleted = null;
            // 先取消重开等待，再停止可能触发用户回调的 Tween。
            completed?.TrySetCanceled();
            StopTransition();
            SetVisible(false);
            ClearSelection();
            // 强制释放直接清理，不再播放退场动画；已开始关闭时不重复通知。
            if (wasOpen) InvokeClosed();
        }

        private void CaptureVisiblePose()
        {
            visiblePosition = panelRect.anchoredPosition3D;
            visibleScale = panelRect.localScale;
            visibleRotation = panelRect.localRotation;
            hasVisiblePose = true;
        }

        private void RestoreVisiblePose()
        {
            if (!hasVisiblePose) return;
            panelRect.anchoredPosition3D = visiblePosition;
            panelRect.localScale = visibleScale;
            panelRect.localRotation = visibleRotation;
        }

        private void SetVisible(bool visible)
        {
            if (Visibility == null) return;
            Visibility.alpha = visible ? 1f : 0f;
            // 显示准备和隐藏都先禁用交互，只有 CompleteOpen 会解锁。
            Visibility.interactable = false;
            Visibility.blocksRaycasts = visible;
        }

        /// <summary>每次显示时调用，可注册按钮监听、刷新界面；附加资源应按需缓存。</summary>
        protected virtual void OnOpened() { }
        /// <summary>每次开始关闭时调用，可移除监听、停止业务更新；退场动画期间资源仍然有效。</summary>
        protected virtual void OnClosed() { }

        private enum PanelState
        {
            Hidden,
            Opening,
            Visible,
            Closing,
            Released
        }
    }
}
