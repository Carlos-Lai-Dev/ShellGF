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
#if UNITY_WEBGL && !UNITY_EDITOR
            if (fullScreen != null) fullScreen.gameObject.SetActive(false);
            if (resolution != null) resolution.gameObject.SetActive(false);
#else
            resolution.ClearOptions();
            resolution.AddOptions(Game.Display.GetOptions());
#endif
            Refresh(settings.Current);
            masterVolume.onValueChanged.AddListener(settings.SetMasterVolume);
            musicVolume.onValueChanged.AddListener(settings.SetMusicVolume);
            soundVolume.onValueChanged.AddListener(settings.SetSoundVolume);
            settings.Changed += Refresh;
            muteMusic.onValueChanged.AddListener(SetMusicMuted);
            muteSounds.onValueChanged.AddListener(SetSoundsMuted);
#if !(UNITY_WEBGL && !UNITY_EDITOR)
            fullScreen.onValueChanged.AddListener(settings.SetFullScreen);
            resolution.onValueChanged.AddListener(SetResolution);
#endif
            returnButton.onClick.AddListener(SaveAndClose);
        }

        protected override void OnClosed()
        {
            returnButton.onClick.RemoveListener(SaveAndClose);
#if !(UNITY_WEBGL && !UNITY_EDITOR)
            resolution.Hide();
#endif
            masterVolume.onValueChanged.RemoveListener(settings.SetMasterVolume);
            musicVolume.onValueChanged.RemoveListener(settings.SetMusicVolume);
            soundVolume.onValueChanged.RemoveListener(settings.SetSoundVolume);
            settings.Changed -= Refresh;
            muteMusic.onValueChanged.RemoveListener(SetMusicMuted);
            muteSounds.onValueChanged.RemoveListener(SetSoundsMuted);
#if !(UNITY_WEBGL && !UNITY_EDITOR)
            fullScreen.onValueChanged.RemoveListener(settings.SetFullScreen);
            resolution.onValueChanged.RemoveListener(SetResolution);
#endif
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
#if !(UNITY_WEBGL && !UNITY_EDITOR)
            fullScreen.SetIsOnWithoutNotify(values.FullScreen);
            resolution.SetValueWithoutNotify(Game.Display.GetIndex(values.Resolution));
#endif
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
