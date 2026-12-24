using System;
using System.IO;
using Cysharp.Threading.Tasks;
using ShellGF.Game.Modules;
using ShellGF.Game.Saving;
using ShellGF.Runtime.Audio;
using ShellGF.Runtime.Bootstrap;
using ShellGF.Runtime.Core;
using ShellGF.Runtime.Configuration;
using ShellGF.Runtime.Localization;
using ShellGF.Runtime.Pooling;
using ShellGF.Runtime.Resources;
using ShellGF.Runtime.Saving;
using ShellGF.Runtime.Scenes;
using ShellGF.Runtime.Settings;
using ShellGF.Runtime.UI;
using UnityEngine;

namespace ShellGF.Game.Bootstrap
{
    /// <summary>游戏启动入口：组装模块并协调场景切换、输入和业务界面。</summary>
    [AddComponentMenu("ShellGF/Game/Application")]
    public sealed class GameApplication : GameBootstrap
    {
        /// <summary>供当前游戏界面的按钮回调获取已由 Mono 组件登记的模块。</summary>
        public static GameApplication Instance { get; private set; }
        public SettingsModule Settings { get; private set; }
        public LocalizationModule Localization { get; private set; }
        public ResourceModule Resources { get; private set; }
        public ConfigModule Configs { get; private set; }
        public UIModule UI { get; private set; }
        public PromptModule Prompts { get; private set; }
        public AudioModule Audio { get; private set; }
        public ObjectPoolModule Pool { get; private set; }
        public SceneModule Scenes { get; private set; }
        public SaveModule<GameSaveData> Saves { get; private set; }
        public GameSaveData SaveData => Saves.Current;
        public DisplayCatalog Display { get; private set; }
        private UserSettings appliedDisplaySettings;
        private AsyncLazy sceneTransition;
        private SceneId transitionTarget;
        private bool isAppUnfocused;
        private bool isAppPaused;

        protected override void ConfigureModules(FrameworkHost host)
        {
            Instance = this;
            base.ConfigureModules(host);
            var settings = GetComponentInChildren<SettingsComponent>();
            Settings = settings.Module;
            Display = settings.Display;
            Saves = GetComponentInChildren<SaveComponent>().Module;
            Resources = GetComponentInChildren<ResourceComponent>().Module;
            Configs = GetComponentInChildren<ConfigComponent>().Module;
            Localization = GetComponentInChildren<LocalizationComponent>().Module;
            Audio = GetComponentInChildren<AudioComponent>().Module;
            UI = GetComponentInChildren<UIComponent>().Module;
            Prompts = GetComponentInChildren<PromptComponent>().Module;
            Pool = GetComponentInChildren<PoolComponent>().Module;
            Scenes = GetComponentInChildren<SceneComponent>().Module;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetInstance() => Instance = null;

        protected override void Awake()
        {
            // 返回菜单时场景内也有入口预制体，只保留已运行的入口与 AudioListener。
            if (Instance != null && Instance != this)
            {
                gameObject.SetActive(false);
                Destroy(gameObject);
                return;
            }
            base.Awake();
            UI.CreateRoot();
        }

        protected override async UniTask OnStartedAsync()
        {
            TryLoadOnStartup();
            Settings.Changed += ApplyDisplaySettings;
            ApplyDisplaySettings(Settings.Current);
            if (Scenes.CurrentScene == SceneId.MenuScene)
            {
                bool inputWasEnabled = UI.InputEnabled;
                UI.InputEnabled = false;
                try
                {
                    await PrepareSceneAsync();
                    await UI.FadeInAsync();
                }
                finally { EndLoading(inputWasEnabled); }
            }
            else await SwitchSceneAsync(SceneId.MenuScene);
        }

        /// <summary>供普通按钮回调直接调用；异步任务及错误由入口内部接管。</summary>
        public void SwitchScene(SceneId target) => SwitchSceneAsync(target).Forget();

        public void Quit() => QuitAsync().Forget();

        /// <summary>统一保存当前整份存档；文件错误交给调用界面提示或重试。</summary>
        public void Save() => Saves.Save();

        /// <summary>读取整份存档；没有文件返回 false，失败不替换当前数据。</summary>
        public bool Load() => Saves.Load();

        private void TryLoadOnStartup()
        {
            try { Load(); }
            catch (Exception error) when (error is InvalidDataException || error is IOException || error is UnauthorizedAccessException)
            {
                Debug.LogWarning($"[ShellGF] 启动自动读档失败，已使用初始数据；原因：{error.Message}");
            }
        }

        public void NewGame() => Saves.NewGame();

        public bool RestoreSaveBackup() => Saves.RestoreBackup();

        private async UniTask QuitAsync()
        {
            Settings.Save();
            await ShutdownFrameworkAsync();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        /// <summary>确认反馈之后调用：淡出、切换场景、准备 UI 与音乐，最后淡入。</summary>
        public UniTask SwitchSceneAsync(SceneId target)
        {
            if (sceneTransition != null)
            {
                if (transitionTarget != target) throw new InvalidOperationException("已有场景正在切换，请等待当前加载完成。");
                return sceneTransition.Task;
            }
            transitionTarget = target;
            sceneTransition = new AsyncLazy(() => SwitchSceneCoreAsync(target));
            return sceneTransition.Task;
        }

        private async UniTask SwitchSceneCoreAsync(SceneId target)
        {
            bool inputWasEnabled = UI.InputEnabled;
            try
            {
                UI.InputEnabled = false;
                Audio.StopMusic();
                await UI.PrepareForSceneChangeAsync();
                await Pool.ReleaseSceneResourcesAsync();
                await Audio.ReleaseSceneResourcesAsync();
                await Scenes.SwitchAsync(target);
                await PrepareSceneAsync();
                await UI.FadeInAsync();
            }
            finally
            {
                sceneTransition = null;
                EndLoading(inputWasEnabled);
            }
        }

        private void EndLoading(bool inputWasEnabled)
        {
            UI.ClearFade();
            UI.InputEnabled = inputWasEnabled;
        }

        private async UniTask PrepareSceneAsync()
        {
            var (panel, music) = Scenes.CurrentScene switch
            {
                SceneId.MenuScene => (UIId.MainMenuPanel, AudioId.MenuMusic),
                SceneId.GameScene => (UIId.GameplayPanel, AudioId.GameMusic),
                _ => (UIId.None, AudioId.None)
            };
            if (panel != UIId.None)
            {
                await UI.OpenAsync(panel);
                await Audio.PlayMusicAsync(music);
            }
        }

        private void ApplyDisplaySettings(UserSettings values)
        {
#if UNITY_WEBGL || UNITY_ANDROID || UNITY_IOS
            appliedDisplaySettings = values;
            return;
#else
            if (appliedDisplaySettings != null && appliedDisplaySettings.FullScreen == values.FullScreen &&
                appliedDisplaySettings.Resolution == values.Resolution) return;
            var size = Display.GetSize(values.Resolution);
            Screen.SetResolution(size.x, size.y, values.FullScreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);
            appliedDisplaySettings = values;
#endif
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            isAppUnfocused = !hasFocus;
            ApplyBackgroundAudioMute();
        }

        private void OnApplicationPause(bool pauseStatus)
        {
            isAppPaused = pauseStatus;
            ApplyBackgroundAudioMute();
        }

        private void ApplyBackgroundAudioMute()
        {
            if (Instance != this) return;
            bool muted = isAppUnfocused || isAppPaused;
            AudioListener.pause = muted;
            AudioListener.volume = muted ? 0f : 1f;
        }

        protected override void OnDestroy()
        {
            if (Instance == this)
            {
                AudioListener.pause = false;
                AudioListener.volume = 1f;
                Instance = null;
                if (Settings != null) Settings.Changed -= ApplyDisplaySettings;
            }
            base.OnDestroy();
        }

    }
}
