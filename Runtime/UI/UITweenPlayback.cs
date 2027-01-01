using System;
using Cysharp.Threading.Tasks;
using UnityEngine;
#if DOTWEEN
using DG.Tweening;
#endif

namespace ShellGF.Runtime.UI
{
    /// <summary>
    /// 面板、按钮与黑幕共用的可选免费版 DOTween 播放适配器（无需 DOTween Pro）。
    /// 未安装 DOTween 或未定义 DOTWEEN 宏时静默跳过，零编译依赖。
    /// </summary>
    public sealed class UITweenPlayback : IDisposable
    {
#if DOTWEEN
        public static bool IsDotweenEnabled => true;

        private readonly Tween tween;
        private readonly Action completed;
        private readonly Action interrupted;
        private bool disposed;
        private bool killed;

        private UITweenPlayback(Tween tween, Action completed, Action interrupted)
        {
            this.tween = tween;
            this.completed = completed;
            this.interrupted = interrupted;
            tween.SetId(this);
            tween.OnComplete(() => Finish(false));
            tween.OnKill(() =>
            {
                killed = true;
                Finish(true);
            });
        }

        public static UITweenPlayback CreateCanvasFade(
            CanvasGroup group,
            float targetAlpha,
            float duration,
            Action completed,
            Action interrupted)
        {
            if (group == null || duration <= 0f) return null;
            Tween t = DOTween.To(() => group.alpha, a => group.alpha = a, targetAlpha, duration)
                .SetEase(Ease.OutQuad)
                .SetUpdate(true)
                .SetAutoKill(true)
                .SetLink(group.gameObject, LinkBehaviour.KillOnDestroy);
            t.Pause();
            return new UITweenPlayback(t, completed, interrupted);
        }

        public static async UniTask PlayButtonBubbleAsync(Transform target, float scaleMultiplier, float halfDuration)
        {
            if (target == null || halfDuration <= 0f || Mathf.Approximately(scaleMultiplier, 1f)) return;
            Vector3 baseScale = target.localScale;
            Vector3 peakScale = baseScale * scaleMultiplier;
            var completion = new UniTaskCompletionSource();
            Tween t = DOTween.To(() => target.localScale, s => target.localScale = s, peakScale, halfDuration)
                .SetEase(Ease.OutQuad)
                .SetLoops(2, LoopType.Yoyo)
                .SetUpdate(true)
                .SetAutoKill(true)
                .SetLink(target.gameObject, LinkBehaviour.KillOnDestroy);
            t.Pause();
            using (var playback = new UITweenPlayback(t, () => completion.TrySetResult(), () => completion.TrySetCanceled()))
            {
                playback.Play();
                try
                {
                    await completion.Task;
                }
                finally
                {
                    if (target != null) target.localScale = baseScale;
                }
            }
        }

        public void Play()
        {
            if (!disposed && tween != null && tween.active) tween.Play();
        }

        private void Finish(bool wasInterrupted)
        {
            if (disposed) return;
            if (wasInterrupted) interrupted?.Invoke();
            else completed?.Invoke();
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            if (!killed) DOTween.Kill(this, false);
        }
#else
        public static bool IsDotweenEnabled => false;

        public static UITweenPlayback CreateCanvasFade(
            CanvasGroup group,
            float targetAlpha,
            float duration,
            Action completed,
            Action interrupted) => null;

        public static UniTask PlayButtonBubbleAsync(Transform target, float scaleMultiplier, float halfDuration)
            => UniTask.CompletedTask;

        public void Play() { }
        public void Dispose() { }
#endif
    }
}
