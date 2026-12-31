using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;

namespace ShellGF.Runtime.UI
{
    /// <summary>UI 根预制体，统一配置画布、层级、UI 动画模板和常驻黑幕。</summary>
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
        [Header("统一 UI 动画（DOTween 模板，可选）")]
        [SerializeField, Range(0f, 1f), Tooltip("有打开动画时使用的初始透明度；Fade TO 1 时设为 0。")]
        private float openingAlpha = 0f;
        [SerializeField] private Component openingAnimation;
        [SerializeField] private Component closingAnimation;
        [SerializeField] private Component buttonAnimation;
        [SerializeField, Tooltip("编辑器预览对象的父节点，运行时自动隐藏。")]
        private GameObject animationPreview;
        [Header("场景黑幕（DOTween 组件配置）")]
        [SerializeField] private CanvasGroup fadeGroup;
        [SerializeField] private Component fadeOutAnimation;
        [SerializeField] private Component fadeInAnimation;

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
        public Component OpeningAnimation => openingAnimation;
        public Component ClosingAnimation => closingAnimation;
        public Component ButtonAnimation => buttonAnimation;
        public float OpeningAlpha => Mathf.Clamp01(openingAlpha);

        private void Awake()
        {
            if (animationPreview != null) animationPreview.SetActive(false);
            UITweenPlayback.Prepare(openingAnimation);
            UITweenPlayback.Prepare(closingAnimation);
            UITweenPlayback.Prepare(buttonAnimation);
            UITweenPlayback.Prepare(fadeOutAnimation);
            UITweenPlayback.Prepare(fadeInAnimation);
        }

        internal async UniTask FadeOutAsync()
        {
            fadeGroup.blocksRaycasts = true;
            if (await PlayFadeAsync(fadeOutAnimation))
                fadeGroup.alpha = 1f;
        }

        internal async UniTask FadeInAsync()
        {
            fadeGroup.blocksRaycasts = true;
            if (await PlayFadeAsync(fadeInAnimation))
            {
                fadeGroup.alpha = 0f;
                fadeGroup.blocksRaycasts = false;
            }
        }

        internal void ClearFade()
        {
            StopFade();
            fadeGroup.alpha = 0f;
            fadeGroup.blocksRaycasts = false;
        }

        private async UniTask<bool> PlayFadeAsync(Component animation)
        {
            StopFade();
            if (animation == null) return true;
            var completion = new UniTaskCompletionSource<bool>();
            var playback = UITweenPlayback.Create(animation, () => completion.TrySetResult(true), () => completion.TrySetResult(false));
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
