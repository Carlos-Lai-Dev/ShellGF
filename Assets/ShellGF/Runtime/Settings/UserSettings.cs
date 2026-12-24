using System;
using System.Collections.Generic;

namespace ShellGF.Runtime.Settings
{
    /// <summary>用户音量、音频开关、显示与语言设置的只读快照。</summary>
    public sealed class UserSettings
    {
        private static readonly HashSet<DisplayResolution> validResolutions =
            new HashSet<DisplayResolution>((DisplayResolution[])Enum.GetValues(typeof(DisplayResolution)));
        private static readonly HashSet<Language> validLanguages =
            new HashSet<Language>((Language[])Enum.GetValues(typeof(Language)));

        public float MasterVolume { get; }
        public float MusicVolume { get; }
        public float SoundVolume { get; }
        public bool MusicEnabled { get; }
        public bool SoundEnabled { get; }
        public bool FullScreen { get; }
        public DisplayResolution Resolution { get; }
        public Language Language { get; }

        public UserSettings(float masterVolume = 1f, float musicVolume = 1f, float soundVolume = 1f,
            bool musicEnabled = true, bool soundEnabled = true, bool fullScreen = true,
            DisplayResolution resolution = DisplayResolution.R1920x1080, Language language = Language.Chinese)
        {
            ValidateVolume(masterVolume, nameof(masterVolume));
            ValidateVolume(musicVolume, nameof(musicVolume));
            ValidateVolume(soundVolume, nameof(soundVolume));
            MasterVolume = masterVolume;
            MusicVolume = musicVolume;
            SoundVolume = soundVolume;
            MusicEnabled = musicEnabled;
            SoundEnabled = soundEnabled;
            FullScreen = fullScreen;
            if (!validResolutions.Contains(resolution)) throw new ArgumentOutOfRangeException(nameof(resolution));
            Resolution = resolution;
            if (!validLanguages.Contains(language)) throw new ArgumentOutOfRangeException(nameof(language));
            Language = language;
        }

        internal UserSettings With(float? masterVolume = null, float? musicVolume = null, float? soundVolume = null,
            bool? musicEnabled = null, bool? soundEnabled = null, bool? fullScreen = null, DisplayResolution? resolution = null, Language? language = null)
            => new UserSettings(masterVolume ?? MasterVolume, musicVolume ?? MusicVolume, soundVolume ?? SoundVolume,
                musicEnabled ?? MusicEnabled, soundEnabled ?? SoundEnabled, fullScreen ?? FullScreen, resolution ?? Resolution, language ?? Language);

        private static void ValidateVolume(float value, string name)
        {
            if (float.IsNaN(value) || float.IsInfinity(value) || value < 0f || value > 1f)
                throw new ArgumentOutOfRangeException(name, value, "音量必须是 0～1 之间的有限数值。");
        }
    }
}
