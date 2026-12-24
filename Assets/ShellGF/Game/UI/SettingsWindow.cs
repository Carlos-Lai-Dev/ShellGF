using ShellGF.Runtime.Settings;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ShellGF.Game.UI
{
    /// <summary>音量、禁用开关和显示设置即时生效；返回时保存。</summary>
    public sealed class SettingsWindow : GameUIBase
    {
        [SerializeField] private Slider masterVolume;
        [SerializeField] private Slider musicVolume;
        [SerializeField] private Slider soundVolume;
        [SerializeField] private TMP_Text masterValue;
        [SerializeField] private TMP_Text musicValue;
        [SerializeField] private TMP_Text soundValue;
        [SerializeField] private Toggle muteMusic;
        [SerializeField] private Toggle muteSounds;
        [SerializeField] private Toggle fullScreen;
        [SerializeField] private TMP_Dropdown resolution;
        [SerializeField] private Button returnButton;
        private SettingsModule settings;

        protected override void OnOpened()
        {
            settings = Game.Settings;
            resolution.ClearOptions();
            resolution.AddOptions(Game.Display.GetOptions());
            Refresh(settings.Current);
            masterVolume.onValueChanged.AddListener(settings.SetMasterVolume);
            musicVolume.onValueChanged.AddListener(settings.SetMusicVolume);
            soundVolume.onValueChanged.AddListener(settings.SetSoundVolume);
            settings.Changed += Refresh;
            muteMusic.onValueChanged.AddListener(SetMusicMuted);
            muteSounds.onValueChanged.AddListener(SetSoundsMuted);
            fullScreen.onValueChanged.AddListener(settings.SetFullScreen);
            resolution.onValueChanged.AddListener(SetResolution);
            returnButton.onClick.AddListener(SaveAndClose);
        }

        protected override void OnClosed()
        {
            returnButton.onClick.RemoveListener(SaveAndClose);
            resolution.Hide();
            masterVolume.onValueChanged.RemoveListener(settings.SetMasterVolume);
            musicVolume.onValueChanged.RemoveListener(settings.SetMusicVolume);
            soundVolume.onValueChanged.RemoveListener(settings.SetSoundVolume);
            settings.Changed -= Refresh;
            muteMusic.onValueChanged.RemoveListener(SetMusicMuted);
            muteSounds.onValueChanged.RemoveListener(SetSoundsMuted);
            fullScreen.onValueChanged.RemoveListener(settings.SetFullScreen);
            resolution.onValueChanged.RemoveListener(SetResolution);
            settings = null;
        }

        private void Refresh(UserSettings values)
        {
            masterVolume.SetValueWithoutNotify(values.MasterVolume);
            musicVolume.SetValueWithoutNotify(values.MusicVolume);
            soundVolume.SetValueWithoutNotify(values.SoundVolume);
            masterValue.SetText("{0}%", Mathf.RoundToInt(values.MasterVolume * 100f));
            musicValue.SetText("{0}%", Mathf.RoundToInt(values.MusicVolume * 100f));
            soundValue.SetText("{0}%", Mathf.RoundToInt(values.SoundVolume * 100f));
            muteMusic.SetIsOnWithoutNotify(!values.MusicEnabled);
            muteSounds.SetIsOnWithoutNotify(!values.SoundEnabled);
            fullScreen.SetIsOnWithoutNotify(values.FullScreen);
            resolution.SetValueWithoutNotify(Game.Display.GetIndex(values.Resolution));
        }

        private void SetMusicMuted(bool value) => settings.SetMusicEnabled(!value);
        private void SetSoundsMuted(bool value) => settings.SetSoundEnabled(!value);
        private void SetResolution(int value) => settings.SetResolution(Game.Display.GetResolution(value));

        private void SaveAndClose()
        {
            settings.Save();
            RequestClose();
        }
    }
}
