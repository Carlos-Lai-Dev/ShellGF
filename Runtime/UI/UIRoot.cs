using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;

namespace ShellGF.Runtime.UI
{
    /// <summary>UI 根预制体，统一配置画布、层级、免费版 DOTween 动画参数和常驻黑幕。</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster))]
    [RequireComponent(typeof(CanvasGroup))]
    public sealed class UIRoot : MonoBehaviour
    {
        [FormerlySerializedAs("normalLayer")]
        [SerializeField, Tooltip("场景常驻面板层，例如 HUD 和小地图。")]
        private RectTransform panelLayer;
        [SerializeField, Tooltip("功能窗口层，例如设置和背包；位于 Panel 之上。")]
        private RectTransform windowLayer;
        [SerializeField, Tooltip("提示弹窗层，例如 Tip；位于 Window 之上。")]
        private RectTransform popupLayer;
        [SerializeField, Tooltip("未激活的加载节点，保证界面绑定上下文后才触发 OnEnable。")]
        private RectTransform loadingRoot;

        [Header("统一 UI 动画（免费版 DOTween，可选）")]
        [SerializeField, Tooltip("是否启用窗口/面板的统一开关淡入淡出与缩放动画。")]
        private bool enablePanelTransition = true;
        [SerializeField, Min(0f), Tooltip("面板打开动画时长（秒）；0 表示立即打开。")]
        private float openDuration = 0.22f;
        [SerializeField, Min(0f), Tooltip("面板关闭动画时长（秒）；0 表示立即关闭。")]
        private float closeDuration = 0.18f;
        [SerializeField, Range(0f, 1f), Tooltip("有打开动画时使用的初始透明度。")]
        private float openingAlpha = 0f;
        [SerializeField, Tooltip("是否启用原生按钮点击时的统一气泡缩放反馈。")]
        private bool enableButtonBubble = true;
        [SerializeField, Range(1f, 1.5f), Tooltip("按钮点击气泡缩放倍率。")]
        private float buttonScale = 1.12f;
        [SerializeField, Min(0f), Tooltip("按钮气泡单程时长（秒，往返 Yoyo 总时长为两倍）。")]
        private float buttonHalfDuration = 0.1f;

        [Header("场景黑幕（免费版 DOTween，可选）")]
        [SerializeField] private CanvasGroup fadeGroup;
        [SerializeField, Min(0f), Tooltip("切场景淡出至全黑的时长（秒）。")]
        private float fadeOutDuration = 0.25f;
        [SerializeField, Min(0f), Tooltip("场景就绪后淡入显示画面的时长（秒）。")]
        private float fadeInDuration = 0.3f;

        private Canvas cachedCanvas;
        private CanvasGroup cachedInputGroup;
        private UITweenPlayback activeFade;
        private UniTaskCompletionSource<bool> activeFadeCompletion;

        public Canvas Canvas => cachedCanvas != null ? cachedCanvas : cachedCanvas = GetComponent<Canvas>();
        internal CanvasGroup InputGroup => cachedInputGroup != null ? cachedInputGroup : cachedInputGroup = GetComponent<CanvasGroup>();
        public RectTransform PanelLayer => panelLayer;
        public RectTransform WindowLayer => windowLayer;
        public RectTransform PopupLayer => popupLayer;
        public RectTransform LoadingRoot => loadingRoot;
        public bool EnablePanelTransition => enablePanelTransition;
        public float OpenDuration => openDuration;
        public float CloseDuration => closeDuration;
        public float OpeningAlpha => Mathf.Clamp01(openingAlpha);
        public bool EnableButtonBubble => enableButtonBubble;
        public float ButtonScale => buttonScale;
        public float ButtonHalfDuration => buttonHalfDuration;

        internal async UniTask FadeOutAsync()
        {
            if (fadeGroup == null) return;
            fadeGroup.blocksRaycasts = true;
            if (await PlayFadeAsync(1f, fadeOutDuration))
                fadeGroup.alpha = 1f;
        }

        internal async UniTask FadeInAsync()
        {
            if (fadeGroup == null) return;
            fadeGroup.blocksRaycasts = true;
            if (await PlayFadeAsync(0f, fadeInDuration))
            {
                fadeGroup.alpha = 0f;
                fadeGroup.blocksRaycasts = false;
            }
        }

        internal void ClearFade()
        {
            StopFade();
            if (fadeGroup == null) return;
            fadeGroup.alpha = 0f;
            fadeGroup.blocksRaycasts = false;
        }

        private async UniTask<bool> PlayFadeAsync(float targetAlpha, float duration)
        {
            StopFade();
            if (fadeGroup == null || duration <= 0f || !UITweenPlayback.IsDotweenEnabled) return true;
            var completion = new UniTaskCompletionSource<bool>();
            var playback = UITweenPlayback.CreateCanvasFade(
                fadeGroup,
                targetAlpha,
                duration,
                () => completion.TrySetResult(true),
                () => completion.TrySetResult(false));
            if (playback == null) return true;
            activeFade = playback;
            activeFadeCompletion = completion;
            try
            {
                playback.Play();
                return await completion.Task;
            }
            finally
            {
                if (ReferenceEquals(activeFade, playback)) activeFade = null;
                if (ReferenceEquals(activeFadeCompletion, completion)) activeFadeCompletion = null;
                playback.Dispose();
            }
        }

        private void StopFade()
        {
            var completion = activeFadeCompletion;
            var playback = activeFade;
            activeFadeCompletion = null;
            activeFade = null;
            playback?.Dispose();
            completion?.TrySetResult(false);
        }

        private void OnDestroy() => StopFade();
    }
}
