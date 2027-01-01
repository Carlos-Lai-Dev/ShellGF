using System;
using System.IO;
using System.Security.Cryptography;
using Cysharp.Threading.Tasks;
using ShellGF.Game.Ids;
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
        /// <summary>供业务层在场景 UI 打开前通过 ShellGF ResourceModule (AA) 异步预加载场景资源。</summary>
        public static Func<SceneKey, UniTask> BeforeScenePreparedAsync;
        /// <summary>供业务层在场景切换释放对象池与卸载旧场景前停止业务渲染并归还池对象。</summary>
        public static Action OnSceneChanging;
        /// <summary>供业务层在对象池释放与旧场景卸载完成后清理场景级本地缓存与资源句柄。</summary>
        public static Action OnSceneResourcesReleasing;

        [SerializeField] private bool autoSaveOnPauseOrQuit;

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
        private SceneKey transitionTarget;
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
        private static void ResetInstance()
        {
            Instance = null;
            BeforeScenePreparedAsync = null;
            OnSceneChanging = null;
            OnSceneResourcesReleasing = null;
        }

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
            UI?.CreateRoot();
        }

        protected override async UniTask OnStartedAsync()
        {
            TryLoadOnStartup();
            Settings.Changed += ApplyDisplaySettings;
            ApplyDisplaySettings(Settings.Current);
            if (Scenes.CurrentScene == GameSceneKeys.MenuScene || Scenes.CurrentScene == GameSceneKeys.GameScene)
            {
                UI.PushInputLock();
                try
                {
                    await PrepareSceneAsync();
                    if (UI == null || !UI.IsInitialized) return;
                    await UI.FadeInAsync();
                }
                finally { EndLoading(); }
            }
            else await SwitchSceneAsync(GameSceneKeys.MenuScene);
        }

        protected override void OnStartupFailed(Exception error)
        {
            // 启动阶段任何模块或首屏资源加载失败时立即撤除纯黑幕，避免停留在无提示死黑屏。
            if (UI != null)
            {
                UI.ClearFade();
                if (UI.IsInitialized && UI.InputLockCount > 0)
                    UI.PopInputLock();
            }
        }

        /// <summary>供普通按钮回调直接调用；已有场景切换进行中时安全忽略，异步任务及错误由入口内部接管。</summary>
        public void SwitchScene(SceneKey target)
        {
            if (sceneTransition != null) return;
            SwitchSceneAsync(target).Forget();
        }

        public void Quit() => QuitAsync().Forget();

        /// <summary>统一保存当前整份存档；文件错误交给调用界面提示或重试。</summary>
        public void Save() => Saves.Save();

        /// <summary>读取整份存档；没有文件返回 false，失败不替换当前数据。</summary>
        public bool Load() => Saves.Load();

        private void TryLoadOnStartup()
        {
            try { Load(); }
            catch (Exception error) when (error is InvalidDataException || error is NotSupportedException ||
                error is FormatException || error is CryptographicException ||
                error is IOException || error is UnauthorizedAccessException)
            {
                Debug.LogWarning($"[ShellGF] 主存档读取失败，尝试从备份恢复；原因：{error.Message}");
                bool restored = false;
                try
                {
                    restored = RestoreSaveBackup();
                    if (restored)
                        Debug.Log("[ShellGF] 已成功从 ShellGF 备份存档恢复进度。");
                    else
                        Debug.LogWarning("[ShellGF] 无可用备份存档，将隔离损坏/不兼容主档并使用初始默认数据。");
                }
                catch (Exception backupError)
                {
                    Debug.LogWarning($"[ShellGF] 备份存档同样不可用，将隔离损坏/不兼容主档并使用初始默认数据；原因：{backupError.Message}");
                }

                if (!restored)
                {
                    try
                    {
                        string tag = error is NotSupportedException ? "incompatible" : "corrupt";
                        Saves.QuarantineCorruptMain(tag);
                    }
                    catch (Exception quarantineError)
                    {
                        Debug.LogWarning($"[ShellGF] 隔离损坏/不兼容主档失败：{quarantineError.Message}");
                    }
                    Saves.NewGame();
                }
            }
            catch (Exception unexpectedError)
            {
                // 兼容受限移动 WebView 禁用 IndexedDB / localStorage 导致 PlayerPrefs 抛异常的情况，直接降级默认存档继续启动。
                Debug.LogWarning($"[ShellGF] 启动读档发生非预期异常，已降级使用默认存档：{unexpectedError.Message}");
                Saves.NewGame();
            }
        }

        public void NewGame() => Saves.NewGame();

        public bool RestoreSaveBackup() => Saves.RestoreBackup();

        private async UniTask QuitAsync()
        {
            if (autoSaveOnPauseOrQuit) TryAutoSave();
            TrySaveSettings();
            try
            {
                await ShutdownFrameworkAsync();
            }
            catch (Exception error)
            {
                Debug.LogWarning($"[ShellGF] 退出关闭框架期间发生异常：{error.Message}");
            }
            finally
            {
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#else
                Application.Quit();
#endif
            }
        }

        /// <summary>确认反馈之后调用：淡出、切换场景、准备 UI 与音乐，最后淡入；若已有切换进行中则安全复用当前切换任务。</summary>
        public UniTask SwitchSceneAsync(SceneKey target)
        {
            if (sceneTransition != null)
            {
                if (transitionTarget != target)
                    Debug.LogWarning($"[ShellGF] 已有场景切换正在进行（目标={transitionTarget}），已忽略并发切换请求（目标={target}）。");
                return sceneTransition.Task;
            }
            transitionTarget = target;
            sceneTransition = new AsyncLazy(() => SwitchSceneCoreAsync(target));
            return sceneTransition.Task;
        }

        private async UniTask SwitchSceneCoreAsync(SceneKey target)
        {
            UI.PushInputLock();
            try
            {
                Audio.StopMusic();
                await UI.PrepareForSceneChangeAsync();
                if (UI == null || !UI.IsInitialized || Scenes == null || !Scenes.IsInitialized) return;
                OnSceneChanging?.Invoke();
                await Pool.ReleaseSceneResourcesAsync();
                await Audio.ReleaseSceneResourcesAsync();
                if (Scenes == null || !Scenes.IsInitialized) return;
                await Scenes.SwitchAsync(target);
                if (UI == null || !UI.IsInitialized || Scenes == null || !Scenes.IsInitialized) return;
                OnSceneResourcesReleasing?.Invoke();
                await PrepareSceneAsync();
                if (UI == null || !UI.IsInitialized) return;
                await UI.FadeInAsync();
            }
            finally
            {
                sceneTransition = null;
                EndLoading();
            }
        }

        private void EndLoading()
        {
            if (UI == null || !UI.IsInitialized) return;
            UI.ClearFade();
            UI.PopInputLock();
        }

        private async UniTask PrepareSceneAsync()
        {
            if (BeforeScenePreparedAsync != null)
                await BeforeScenePreparedAsync(Scenes.CurrentScene);
            UIKey panel = UIKey.None;
            AudioKey music = AudioKey.None;
            if (Scenes.CurrentScene == GameSceneKeys.MenuScene)
            {
                panel = GameUIKeys.MainMenuPanel;
                music = GameAudioKeys.MenuMusic;
            }
            else if (Scenes.CurrentScene == GameSceneKeys.GameScene)
            {
                panel = GameUIKeys.GameplayPanel;
                music = GameAudioKeys.GameMusic;
            }
            if (panel.IsValid)
            {
                await UI.OpenAsync(panel);
                if (music.IsValid)
                    Audio.PlayMusicAsync(music).Forget();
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
            if (pauseStatus)
            {
                if (autoSaveOnPauseOrQuit) TryAutoSave();
                TrySaveSettings();
            }
        }

        private void OnApplicationQuit()
        {
            if (autoSaveOnPauseOrQuit) TryAutoSave();
            TrySaveSettings();
        }

        private void TryAutoSave()
        {
            if (Instance != this || Saves == null || !Saves.IsInitialized) return;
            try { Saves.Save(); }
            catch (Exception error) { Debug.LogWarning($"[ShellGF] 自动存档失败：{error.Message}"); }
        }

        private void TrySaveSettings()
        {
            if (Instance != this || Settings == null || !Settings.IsInitialized) return;
            try { Settings.Save(); }
            catch (Exception error) { Debug.LogWarning($"[ShellGF] 保存设置失败：{error.Message}"); }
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
