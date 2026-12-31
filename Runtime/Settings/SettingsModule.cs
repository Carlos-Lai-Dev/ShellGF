using System;
using System.IO;
using Cysharp.Threading.Tasks;
using ShellGF.Runtime.Core;
using UnityEngine;

namespace ShellGF.Runtime.Settings
{
    /// <summary>
    /// 加载并保存小型用户设置。所有操作仅限 Unity 主线程，读写为同步操作。
    /// 修改只更新内存；用户确认设置时调用 Save，关闭模块不会自动保存未确认的修改。
    /// 持久化后端通过 ISettingsStorage 注入，隔离文件系统、WebGL PlayerPrefs 或云存储差异。
    /// </summary>
    public sealed class SettingsModule : IFrameworkModule
    {
        private readonly ISettingsStorage storage;
        private readonly UserSettings defaults;
        private UserSettings current;
        private bool stopped;

        public string FilePath => (storage as FileSettingsStorage)?.FilePath;
        public bool IsInitialized { get; private set; }
        public bool HasUnsavedChanges { get; private set; }

        /// <summary>设置变化后的只读快照；回调在调用线程同步执行，初始化不触发通知。</summary>
        public event Action<UserSettings> Changed;

        public UserSettings Current
        {
            get
            {
                EnsureInitialized();
                return current;
            }
        }

        /// <param name="filePath">为空时使用 persistentDataPath/ShellGF/settings.json。</param>
        /// <param name="defaults">游戏自定义默认值；为空时三种音量均为 1。</param>
        public SettingsModule(string filePath = null, UserSettings defaults = null)
            : this(new FileSettingsStorage(filePath), defaults)
        {
        }

        public SettingsModule(ISettingsStorage storage, UserSettings defaults = null)
        {
            this.storage = storage ?? throw new ArgumentNullException(nameof(storage));
            this.defaults = defaults ?? new UserSettings();
        }

        public UniTask InitializeAsync()
        {
            if (stopped) throw new InvalidOperationException("设置模块已关闭，请创建新的实例。");
            if (IsInitialized) return UniTask.CompletedTask;

            current = defaults;
            HasUnsavedChanges = true;
            ReadSettings();
            IsInitialized = true;
            return UniTask.CompletedTask;
        }

        private void ReadSettings()
        {
            try
            {
                var json = storage.Read();
                if (json == null) return;
                if (string.IsNullOrWhiteSpace(json) || !json.TrimStart().StartsWith("{", StringComparison.Ordinal))
                    throw new ArgumentException("设置文件内容为空或格式无效。");
                // 先填入默认值，已有设置文件缺少新字段时直接使用对应默认值。
                var data = new SettingsFile(defaults);
                JsonUtility.FromJsonOverwrite(json, data);

                current = new UserSettings(data.masterVolume, data.musicVolume, data.soundVolume,
                    data.musicEnabled, data.soundEnabled, data.fullScreen, data.resolution, data.language);
                HasUnsavedChanges = false;
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException || error is ArgumentException)
            {
                string source = FilePath ?? storage.GetType().Name;
                Debug.LogWarning($"[ShellGF] 无法读取用户设置，已使用默认值。来源：{source}；原因：{error.Message}");
            }
        }

        /// <summary>替换设置并通知订阅者；数值相同时不重复通知。</summary>
        public void Update(UserSettings settings)
        {
            EnsureInitialized();
            if (settings == null) throw new ArgumentNullException(nameof(settings));
            if (current.MasterVolume == settings.MasterVolume &&
                current.MusicVolume == settings.MusicVolume && current.SoundVolume == settings.SoundVolume &&
                current.MusicEnabled == settings.MusicEnabled && current.SoundEnabled == settings.SoundEnabled &&
                current.FullScreen == settings.FullScreen && current.Resolution == settings.Resolution && current.Language == settings.Language)
                return;

            current = settings;
            HasUnsavedChanges = true;
            Changed?.Invoke(current);
        }

        public void SetMasterVolume(float value) => Update(Current.With(masterVolume: value));
        public void SetMusicVolume(float value) => Update(Current.With(musicVolume: value));
        public void SetSoundVolume(float value) => Update(Current.With(soundVolume: value));
        public void SetMusicEnabled(bool value) => Update(Current.With(musicEnabled: value));
        public void SetSoundEnabled(bool value) => Update(Current.With(soundEnabled: value));
        public void SetFullScreen(bool value) => Update(Current.With(fullScreen: value));
        public void SetResolution(DisplayResolution value) => Update(Current.With(resolution: value));
        public void SetLanguage(Language value) => Update(Current.With(language: value));

        /// <summary>恢复构造时指定的默认值；需要调用 Save 才会写入磁盘。</summary>
        public void ResetToDefaults() => Update(defaults);

        /// <summary>
        /// 显式保存当前值；通过存储后端持久化。
        /// 保存失败会抛出异常并保留未保存标记，供调用方提示或重试。
        /// </summary>
        public void Save()
        {
            EnsureInitialized();
            storage.Write(JsonUtility.ToJson(new SettingsFile(current), true));
            HasUnsavedChanges = false;
        }

        /// <summary>丢弃内存中的修改与订阅；可在初始化未完成时退出并重复关闭。</summary>
        public UniTask ShutdownAsync()
        {
            IsInitialized = false;
            stopped = true;
            current = null;
            HasUnsavedChanges = false;
            Changed = null;
            return UniTask.CompletedTask;
        }

        private void EnsureInitialized()
        {
            if (!IsInitialized) throw new InvalidOperationException("设置模块尚未初始化或已经关闭。");
        }

        [Serializable]
        private sealed class SettingsFile
        {
            public float masterVolume;
            public float musicVolume;
            public float soundVolume;
            public bool musicEnabled;
            public bool soundEnabled;
            public bool fullScreen;
            public DisplayResolution resolution;
            public Language language;

            public SettingsFile(UserSettings values)
            {
                masterVolume = values.MasterVolume;
                musicVolume = values.MusicVolume;
                soundVolume = values.SoundVolume;
                musicEnabled = values.MusicEnabled;
                soundEnabled = values.SoundEnabled;
                fullScreen = values.FullScreen;
                resolution = values.Resolution;
                language = values.Language;
            }
        }
    }
}
