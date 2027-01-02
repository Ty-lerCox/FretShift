using Cysharp.Threading.Tasks;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using YARG.Helpers.Extensions;
using YARG.Playlists;
using YARG.Song;

namespace YARG.Gameplay.HUD
{
    public class PauseMenuManager : GameplayBehaviour
    {
        protected override bool DisableUntilSongStarts => false;

        public enum Menu
        {
            None,
            QuickPlayPause,
            PracticePause,
            SelectSections,
            ReplayPause,
            QuickSettings,
            SettingsMenu,
            SetlistPause,
            FailPause
        }

        private Dictionary<Menu, PauseMenuObject> _menus;

        private readonly Stack<Menu> _openMenus = new();
        private PauseHud10FtOverlay _overlay10Ft;
        private PracticeStudio10FtOverlay _practiceStudioOverlay10Ft;
        private SongFailed10FtOverlay _songFailedOverlay10Ft;
        private CanvasGroup _legacyCanvasGroup;
        private readonly List<Canvas> _suppressedChildCanvases = new();
        private readonly List<CanvasGroup> _suppressedIgnoreParentGroups = new();

        public bool AreLegacyPauseVisualsVisible { get; private set; } = true;

        public static bool UsesV3Overlay(Menu menu) =>
            GameplayOvershellRules.UsesV3PauseOverlay((int) menu);

        [Space]
        [SerializeField]
        private TextMeshProUGUI _albumText;
        [SerializeField]
        private TextMeshProUGUI _songText;
        [SerializeField]
        private TextMeshProUGUI _artistText;
        [SerializeField]
        private TextMeshProUGUI _sourceText;
        [SerializeField]
        private Image _sourceIcon;
        [SerializeField]
        private RawImage _albumCover;

        public bool IsOpen => _openMenus.Count > 0;

        protected override void GameplayAwake()
        {
            // Convert to dictionary with "Menu" as key
            var children = GetComponentsInChildren<PauseMenuObject>(true);
            _menus = children.ToDictionary(i => i.Menu, i => i);
            EnsureLegacyCanvasGroup();
        }

        private void Start()
        {
            // Set text info
            _albumText.text = GameManager.Song.Album;
            _songText.text = GameManager.Song.Name;
            _artistText.text = GameManager.Song.Artist;
            _sourceText.text = SongSources.SourceToGameName(GameManager.Song.Source);

            // Set source icon
            _sourceIcon.sprite = SongSources.SourceToIcon(GameManager.Song.Source);

            // Set album cover
            _albumCover.LoadAlbumCover(GameManager.Song, CancellationToken.None);
        }

        protected override void GameplayDestroy()
        {
            if (_overlay10Ft != null)
            {
                Destroy(_overlay10Ft.gameObject);
                _overlay10Ft = null;
            }

            if (_practiceStudioOverlay10Ft != null)
            {
                Destroy(_practiceStudioOverlay10Ft.gameObject);
                _practiceStudioOverlay10Ft = null;
            }

            if (_songFailedOverlay10Ft != null)
            {
                Destroy(_songFailedOverlay10Ft.gameObject);
                _songFailedOverlay10Ft = null;
            }

            if (_albumCover.texture != null)
            {
                // Make sure to free the texture. *This is NOT destroying the raw image*.
                Destroy(_albumCover.texture);
            }
        }

        public PauseMenuObject PushMenu(Menu menu)
        {
            // Active if not
            if (!gameObject.activeSelf)
            {
                gameObject.SetActive(true);
            }

            // Get the new one
            if (!_menus.TryGetValue(menu, out var newMenu))
            {
                throw new InvalidOperationException($"Failed to open menu {menu}.");
            }

            // Deactivate 10-foot overlay BEFORE disabling underlying menu so Navigator.PopScheme stays LIFO-clean
            Deactivate10FtOverlay();

            // Close the currently open one
            if (_openMenus.TryPeek(out var currentMenuEnum) &&
                _menus.TryGetValue(currentMenuEnum, out var currentMenu))
            {
                currentMenu.gameObject.SetActive(false);
            }

            // Show the new one
            newMenu.gameObject.SetActive(true);

            // ... and push it onto the stack
            _openMenus.Push(menu);
            Sync10FtOverlay();

            return newMenu;
        }

        public void PopMenu()
        {
            // Deactivate 10-foot overlay BEFORE disabling underlying menu so Navigator.PopScheme stays LIFO-clean
            Deactivate10FtOverlay();

            // Close the currently open one
            if (_openMenus.TryPeek(out var currentMenuEnum) &&
                _menus.TryGetValue(currentMenuEnum, out var currentMenu))
            {
                currentMenu.gameObject.SetActive(false);
            }

            _openMenus.Pop();
            var menu = _openMenus.Count <= 0 ? Menu.None : _openMenus.Peek();

            // Show the under one
            if (_menus.TryGetValue(menu, out var newMenu))
            {
                newMenu.gameObject.SetActive(true);
            }
            else if (menu != Menu.None)
            {
                throw new InvalidOperationException($"Failed to open menu {menu}.");
            }

            Sync10FtOverlay();
        }

        public void PopAllMenusWithResume()
        {
            if (YARG.Online.OnlineSessionManager.IsClient)
            {
                YARG.Menu.Persistent.ToastManager.ToastInformation("Only the Online Host can resume the band.");
                return;
            }

            PopAllMenus();
            GameManager.Resume();
        }

        public void ResumeWithSyncedTranspose(int activeSemitones)
        {
            var song = GameManager != null ? GameManager.Song : GlobalVariables.State.CurrentSong;
            if (song != null)
            {
                SongTransposeContainer.SetTransposeSemitones(
                    song.Hash.ToString(),
                    activeSemitones,
                    song.RealGuitarDefaultTranspose);
            }

            PopAllMenusWithResume();
        }

        public void ApplyTransposeAndRestart(int newSemitones)
        {
            var song = GameManager != null ? GameManager.Song : GlobalVariables.State.CurrentSong;
            if (song != null)
            {
                SongTransposeContainer.SetTransposeSemitones(
                    song.Hash.ToString(),
                    newSemitones,
                    song.RealGuitarDefaultTranspose);
            }

            PopAllMenus();
            Time.timeScale = 1f;

            // Always reload SceneIndex.Gameplay (even in Practice Mode) so audio stems and vocal chart
            // rebuild with the new transpose while preserving any Active Tour Gig / Promoter Wager session!
            YARG.Tour.TourSessionManager.ExecutePreservingActiveGigRestart(() =>
            {
                GlobalVariables.Instance.LoadScene(SceneIndex.Gameplay);
            });
        }

        public void PopAllMenus()
        {
            if (this == null)
            {
                return;
            }

            Deactivate10FtOverlay();

            foreach (var menu in _openMenus)
            {
                if (_menus.TryGetValue(menu, out var menuObject) && menuObject != null)
                {
                    menuObject.gameObject.SetActive(false);
                }
            }

            _openMenus.Clear();
            SetLegacyPauseVisualsVisible(true);

            if (this != null)
            {
                gameObject.SetActive(false);
            }
        }

        public void Quit()
        {
            GameManager.ForceQuitSong();
        }

        public void Restart()
        {
            if (YARG.Online.OnlineSessionManager.IsOnline)
            {
                if (YARG.Online.OnlineSessionManager.IsHost && GlobalVariables.State.CurrentSong != null)
                {
                    int transpose = YARG.Online.OnlineSessionManager.GetActiveTransposeOrDefault(GlobalVariables.State.CurrentSong);
                    if (YARG.Online.OnlineSessionManager.TryHostLaunchGameplay(
                        GlobalVariables.State.CurrentSong,
                        GlobalVariables.State.SongSpeed,
                        transpose,
                        out _))
                    {
                        PopAllMenus();
                        Time.timeScale = 1f;
                        YARG.Tour.TourSessionManager.ExecutePreservingActiveGigRestart(() =>
                        {
                            GlobalVariables.Instance.LoadScene(SceneIndex.Gameplay);
                        });
                    }
                }
                else
                {
                    YARG.Menu.Persistent.ToastManager.ToastInformation("Only the Online Host can restart the song.");
                }
                return;
            }

            if (GameManager.IsPractice && GlobalVariables.State.IsPractice)
            {
                PopMenu();
                GameManager.PracticeManager.ResetPractice();
                return;
            }

            YARG.Tour.TourSessionManager.ExecutePreservingActiveGigRestart(() =>
            {
                GlobalVariables.Instance.LoadScene(SceneIndex.Gameplay);
            });
        }

        public void Skip()
        {
            if (YARG.Online.OnlineSessionManager.IsOnline)
            {
                YARG.Menu.Persistent.ToastManager.ToastWarning("Skip Song is disabled during Online Co-Op.");
                return;
            }

            if (YARG.Tour.TourSessionManager.HasActiveGig)
            {
                YARG.Menu.Persistent.ToastManager.ToastWarning("You must finish every song in an active Tour Gig.");
                return;
            }

            if (!Setlist.IsPlaying)
            {
                // We should not be called in this case, so do nothing
                return;
            }

            if (!Setlist.TryAdvance(out var nextSong))
            {
                // There is no next song, so again we shouldn't have been called, but we
                // can do something this time
                Quit();
                return;
            }

            GlobalVariables.State.SetPlaybackSong(nextSong);
            GlobalVariables.Instance.LoadScene(SceneIndex.Gameplay);
        }

        private void Deactivate10FtOverlay()
        {
            if (_overlay10Ft != null && _overlay10Ft.gameObject.activeSelf)
            {
                _overlay10Ft.gameObject.SetActive(false);
            }

            if (_practiceStudioOverlay10Ft != null && _practiceStudioOverlay10Ft.gameObject.activeSelf)
            {
                _practiceStudioOverlay10Ft.gameObject.SetActive(false);
            }

            if (_songFailedOverlay10Ft != null && _songFailedOverlay10Ft.gameObject.activeSelf)
            {
                _songFailedOverlay10Ft.gameObject.SetActive(false);
            }
        }

        private CanvasGroup EnsureLegacyCanvasGroup()
        {
            if (_legacyCanvasGroup == null && !TryGetComponent(out _legacyCanvasGroup))
            {
                _legacyCanvasGroup = gameObject.AddComponent<CanvasGroup>();
            }

            return _legacyCanvasGroup;
        }

        /// <summary>
        /// Hides or restores the legacy YARG pause visual tree while keeping the active
        /// <see cref="PauseMenuObject"/> GameObject enabled underneath so <see cref="GenericPause"/>
        /// NavigationScheme push/pop ordering stays LIFO-clean.
        /// </summary>
        public void SetLegacyPauseVisualsVisible(bool visible)
        {
            var rootGroup = EnsureLegacyCanvasGroup();
            rootGroup.alpha = visible ? 1f : 0f;
            rootGroup.interactable = visible;
            rootGroup.blocksRaycasts = visible;
            AreLegacyPauseVisualsVisible = visible;

            if (!visible)
            {
                var childGroups = GetComponentsInChildren<CanvasGroup>(true);
                for (int i = 0; i < childGroups.Length; i++)
                {
                    var cg = childGroups[i];
                    if (cg != null && cg != rootGroup && cg.ignoreParentGroups)
                    {
                        cg.ignoreParentGroups = false;
                        if (!_suppressedIgnoreParentGroups.Contains(cg))
                        {
                            _suppressedIgnoreParentGroups.Add(cg);
                        }
                    }
                }

                var childCanvases = GetComponentsInChildren<Canvas>(true);
                for (int i = 0; i < childCanvases.Length; i++)
                {
                    var c = childCanvases[i];
                    if (c != null && c.gameObject != gameObject && c.enabled)
                    {
                        c.enabled = false;
                        if (!_suppressedChildCanvases.Contains(c))
                        {
                            _suppressedChildCanvases.Add(c);
                        }
                    }
                }
            }
            else
            {
                for (int i = 0; i < _suppressedIgnoreParentGroups.Count; i++)
                {
                    var cg = _suppressedIgnoreParentGroups[i];
                    if (cg != null)
                    {
                        cg.ignoreParentGroups = true;
                    }
                }
                _suppressedIgnoreParentGroups.Clear();

                for (int i = 0; i < _suppressedChildCanvases.Count; i++)
                {
                    var c = _suppressedChildCanvases[i];
                    if (c != null)
                    {
                        c.enabled = true;
                    }
                }
                _suppressedChildCanvases.Clear();
            }
        }

        private void Sync10FtOverlay()
        {
            var top = _openMenus.Count > 0 ? _openMenus.Peek() : Menu.None;
            SetLegacyPauseVisualsVisible(GameplayOvershellRules.ShouldShowLegacyPauseVisuals((int) top));

            if (top == Menu.FailPause)
            {
                if (_overlay10Ft != null && _overlay10Ft.gameObject.activeSelf)
                {
                    _overlay10Ft.gameObject.SetActive(false);
                }
                if (_practiceStudioOverlay10Ft != null && _practiceStudioOverlay10Ft.gameObject.activeSelf)
                {
                    _practiceStudioOverlay10Ft.gameObject.SetActive(false);
                }

                if (_songFailedOverlay10Ft == null)
                {
                    var fGo = new GameObject("SongFailed10FtOverlay", typeof(RectTransform));
                    fGo.layer = 5;
                    fGo.SetActive(false);
                    _songFailedOverlay10Ft = fGo.AddComponent<SongFailed10FtOverlay>();
                    _songFailedOverlay10Ft.Manager = this;
                    _songFailedOverlay10Ft.GameplayManager = GameManager;
                }

                _songFailedOverlay10Ft.gameObject.SetActive(true);
                return;
            }

            if (_songFailedOverlay10Ft != null && _songFailedOverlay10Ft.gameObject.activeSelf)
            {
                _songFailedOverlay10Ft.gameObject.SetActive(false);
            }

            if (top == Menu.SelectSections)
            {
                if (_overlay10Ft != null && _overlay10Ft.gameObject.activeSelf)
                {
                    _overlay10Ft.gameObject.SetActive(false);
                }

                if (_practiceStudioOverlay10Ft == null)
                {
                    var pGo = new GameObject("PracticeStudio10FtOverlay", typeof(RectTransform));
                    pGo.layer = 5;
                    pGo.SetActive(false);
                    _practiceStudioOverlay10Ft = pGo.AddComponent<PracticeStudio10FtOverlay>();
                    _practiceStudioOverlay10Ft.Manager = this;
                    _practiceStudioOverlay10Ft.GameplayManager = GameManager;
                }

                _practiceStudioOverlay10Ft.gameObject.SetActive(true);
                return;
            }

            bool show10Ft = top is Menu.QuickPlayPause or Menu.PracticePause or Menu.SetlistPause;
            if (!show10Ft)
            {
                Deactivate10FtOverlay();
                return;
            }

            if (_practiceStudioOverlay10Ft != null && _practiceStudioOverlay10Ft.gameObject.activeSelf)
            {
                _practiceStudioOverlay10Ft.gameObject.SetActive(false);
            }

            if (_overlay10Ft == null)
            {
                // Root-level ScreenSpaceOverlay canvas so gameplay pause always covers 100% of screen cleanly
                var go = new GameObject("PauseHud10FtOverlay", typeof(RectTransform));
                go.layer = 5;
                go.SetActive(false);
                _overlay10Ft = go.AddComponent<PauseHud10FtOverlay>();
                _overlay10Ft.Manager = this;
                _overlay10Ft.GameplayManager = GameManager;
            }

            _overlay10Ft.gameObject.SetActive(true);
        }
    }
}
