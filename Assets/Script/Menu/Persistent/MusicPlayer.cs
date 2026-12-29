using System.Diagnostics.CodeAnalysis;
using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using YARG.Settings;
using YARG.Helpers.Extensions;
using YARG.Core.Audio;
using YARG.Core.Song;
using YARG.Song;
using System.Threading.Tasks;

namespace YARG.Menu.Persistent
{
    public class MusicPlayer : MonoBehaviour
    {
        private static SongEntry _nowPlaying = null;
        public static SongEntry NowPlaying => _nowPlaying;

        private object _lock = new();
        private StemMixer _mixer = null;

        [SerializeField]
        private Image _playPauseButton;
        [SerializeField]
        private TextMeshProUGUI _songText;
        [SerializeField]
        private TextMeshProUGUI _artistText;

        [Space]
        [SerializeField]
        private Sprite _playSprite;
        [SerializeField]
        private Sprite _pauseSprite;

        private async void OnEnable()
        {
            if (_songText != null) _songText.text = string.Empty;
            if (_artistText != null) _artistText.text = string.Empty;

            // Immediately disable without touching disk or audio stems when menu background music is turned off
            if (SettingsManager.Settings != null && !SettingsManager.Settings.MenuMusicEnabled.Value)
            {
                StopAndClearMixer();
                gameObject.SetActive(false);
                return;
            }

            // Wait until the loading is done
            await UniTask.WaitUntil(() => !LoadingScreen.IsActive);

            if (this == null || !isActiveAndEnabled)
            {
                return;
            }

            // Re-check after initial settings load completes and disable if menu music is off or library is empty
            if ((SettingsManager.Settings != null && !SettingsManager.Settings.MenuMusicEnabled.Value) ||
                SongContainer.Count <= 0)
            {
                StopAndClearMixer();
                gameObject.SetActive(false);
                return;
            }
            StemSettings.ApplySettings = SettingsManager.Settings.ApplyVolumesInMusicPlayer.Value;
            NextSong();
        }

        private void OnDisable()
        {
            if (SettingsManager.Settings != null)
            {
                StemSettings.ApplySettings = SettingsManager.Settings.ApplyVolumesInMusicLibrary.Value; // reset to default value
            }
            StopAndClearMixer();
        }

        private void StopAndClearMixer()
        {
            lock (_lock)
            {
                _current = null;
                _mixer?.Dispose();
                _mixer = null;
            }
            _nowPlaying = null;
        }

        public void ApplyMenuMusicSetting(bool enabled)
        {
            if (!enabled)
            {
                StopAndClearMixer();
                if (_songText != null) _songText.text = string.Empty;
                if (_artistText != null) _artistText.text = string.Empty;
                if (gameObject.activeSelf)
                {
                    gameObject.SetActive(false);
                }
                return;
            }

            if (GlobalVariables.Instance == null ||
                GlobalVariables.Instance.CurrentScene is not (SceneIndex.Menu or SceneIndex.Content) ||
                SongContainer.Count <= 0)
            {
                return;
            }

            if (!gameObject.activeSelf)
            {
                gameObject.SetActive(true);
            }
            else
            {
                bool hasMixer;
                lock (_lock)
                {
                    hasMixer = _mixer != null;
                }
                if (!hasMixer)
                {
                    StemSettings.ApplySettings = SettingsManager.Settings.ApplyVolumesInMusicPlayer.Value;
                    NextSong();
                }
            }
        }

        private static Task<StemMixer> _current;
        public async void NextSong()
        {
            if (SettingsManager.Settings != null && !SettingsManager.Settings.MenuMusicEnabled.Value)
            {
                StopAndClearMixer();
                return;
            }

            const int MAX_TRIES = 20;
            for (int tries = 0; tries < MAX_TRIES; tries++)
            {
                var entry = SongContainer.GetRandomSong();
                if (entry == _nowPlaying)
                {
                    continue;
                }
                _nowPlaying = entry;

                Task<StemMixer> task;
                lock (_lock)
                {
                    const float SPEED = 1f;
                    _current = task = Task.Run(() => entry.LoadAudio(SPEED, SettingsManager.Settings.MusicPlayerVolume.Value, SettingsManager.Settings.CensorMatureContent.Value, SongStem.Crowd));
                }

                var mixer = await task;
                lock (_lock)
                {
                    if (_current != task || !gameObject.activeSelf)
                    {
                        mixer?.Dispose();
                        return;
                    }

                    if (mixer == null)
                    {
                        continue;
                    }

                    _mixer?.Dispose();
                    _mixer = mixer;
                    _mixer.SongEnd += () =>
                    {
                        _mixer.Dispose();
                        _mixer = null;
                        NextSong();
                    };
                    _mixer.Play();

                    _songText.text = entry.Name;
                    _artistText.text = entry.Artist;
                    _playPauseButton.sprite = _pauseSprite;
                }
                return;
            }
            _nowPlaying = null;
        }

        public void UpdateVolume(double volume)
        {
            lock (_lock)
            {
                _mixer?.SetVolume(volume);
            }
        }

        public void TogglePlay()
        {
            lock (_lock)
            {
                if (_mixer == null)
                {
                    return;
                }

                if (!_mixer.IsPaused)
                {
                    _mixer.Pause();
                    _playPauseButton.sprite = _playSprite;
                }
                else
                {
                    _mixer.Play();
                    _playPauseButton.sprite = _pauseSprite;
                }
            }
        }
    }
}