using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using YARG.Menu.Filters;
using YARG.Menu.Overshell;
using YARG.Menu.Persistent;
using YARG.Menu.Settings;
using YARG.Playlists;
using YARG.Accounts.UI;
using YARG.Tour;
using YARG.Tour.UI;

namespace YARG.Menu
{
    public class MenuManager : MonoSingleton<MenuManager>
    {
        public enum Menu
        {
            None,
            MainMenu,
            MusicLibrary,
            DifficultySelect,
            Credits,
            ProfileList,
            ProfileInfo,
            History,
            Content,
            CareerList,
            Career,
            GameModes,
            VenueSelect,
            InstrumentSelect,
            BandSelect,
            TourHub,
            AccountHub,
            GearShop,
            OnlineLobby,
        }

        /// <summary>
        /// The values that <see cref="_lastOpenMenu"/> is allowed to be set to
        /// (not including <see cref="Menu.None"/>.
        /// </summary>
        private static readonly HashSet<Menu> _allowedLastOpenMenus = new()
        {
            Menu.MusicLibrary,
            Menu.History,
            Menu.Content,
            Menu.Career,
            Menu.VenueSelect,
            Menu.InstrumentSelect,
            Menu.TourHub,
        };

        /// <summary>
        /// The menu that was last open when the menu scene gets disabled.
        /// </summary>
        private static Menu _lastOpenMenu = Menu.None;

        [SerializeField]
        private OvershellStrip _overshell;

        private Dictionary<Menu, MenuObject> _menus;
        private bool _isSettingsOpen;
        private bool _isFiltersOpen;

        private readonly Stack<Menu> _openMenus = new();
        private Coroutine _reactivateCoroutine;

        public OvershellStrip Overshell => _overshell;

        protected override void SingletonAwake()
        {
            EnsureRuntimeTourMenus();

            // Convert to dictionary with "Menu" as key
            var children = GetComponentsInChildren<MenuObject>(true);
            _menus = children.ToDictionary(i => i.Menu, i => i);
        }

        private void EnsureRuntimeTourMenus()
        {
            var existing = GetComponentsInChildren<MenuObject>(true);
            if (!existing.Any(m => m.Menu == Menu.BandSelect))
            {
                var bandGo = new GameObject("BandSelectMenu", typeof(RectTransform));
                bandGo.SetActive(false);
                bandGo.transform.SetParent(transform, false);
                YARG.UI.Material10Ft.MaterialLayout.ConfigureOverlayCanvas(bandGo);
                var menuObj = bandGo.AddComponent<MenuObject>();
                menuObj.Configure(Menu.BandSelect, hideBelow: true, supportsOvershell: false);
                bandGo.AddComponent<BandSelectMenu>();
            }

            if (!existing.Any(m => m.Menu == Menu.TourHub))
            {
                var tourGo = new GameObject("TourHubMenu", typeof(RectTransform));
                tourGo.SetActive(false);
                tourGo.transform.SetParent(transform, false);
                YARG.UI.Material10Ft.MaterialLayout.ConfigureOverlayCanvas(tourGo);
                var menuObj = tourGo.AddComponent<MenuObject>();
                menuObj.Configure(Menu.TourHub, hideBelow: true, supportsOvershell: false);
                tourGo.AddComponent<TourHubMenu>();
            }

            if (!existing.Any(m => m.Menu == Menu.AccountHub))
            {
                var accGo = new GameObject("AccountHubMenu", typeof(RectTransform));
                accGo.SetActive(false);
                accGo.transform.SetParent(transform, false);
                YARG.UI.Material10Ft.MaterialLayout.ConfigureOverlayCanvas(accGo);
                var menuObj = accGo.AddComponent<MenuObject>();
                menuObj.Configure(Menu.AccountHub, hideBelow: true, supportsOvershell: false);
                accGo.AddComponent<AccountHubMenu>();
            }

            if (!existing.Any(m => m.Menu == Menu.GearShop))
            {
                var shopGo = new GameObject("GearShopMenu", typeof(RectTransform));
                shopGo.SetActive(false);
                shopGo.transform.SetParent(transform, false);
                YARG.UI.Material10Ft.MaterialLayout.ConfigureOverlayCanvas(shopGo);
                var menuObj = shopGo.AddComponent<MenuObject>();
                menuObj.Configure(Menu.GearShop, hideBelow: true, supportsOvershell: false);
                shopGo.AddComponent<GearShopMenu>();
            }

            if (!existing.Any(m => m.Menu == Menu.OnlineLobby))
            {
                var onlineGo = new GameObject("OnlineLobbyMenu", typeof(RectTransform));
                onlineGo.SetActive(false);
                onlineGo.transform.SetParent(transform, false);
                YARG.UI.Material10Ft.MaterialLayout.ConfigureOverlayCanvas(onlineGo);
                var menuObj = onlineGo.AddComponent<MenuObject>();
                menuObj.Configure(Menu.OnlineLobby, hideBelow: true, supportsOvershell: false);
                onlineGo.AddComponent<YARG.Online.UI.OnlineLobbyMenu>();
            }
        }

        private void Start()
        {
            // Always push the main menu
            PushMenu(Menu.MainMenu);

            if (Setlist.IsPlaying)
            {
                OpenNextSetlistSong();
            }
            else if (_lastOpenMenu != Menu.None)
            {
                PushMenu(_lastOpenMenu);
            }

#if UNITY_EDITOR || YARG_DEV_BUILD
            YARG.UI.Material10Ft.Testing.MaterialUiQaHarness.TryStartFromCommandLine();
#endif
        }

        private void OpenNextSetlistSong()
        {
            PushMenu(TourSessionManager.HasActiveGig ? Menu.TourHub : Menu.MusicLibrary, setActiveImmediate: false);
            PushMenu(Menu.DifficultySelect);
        }

        private void OnEnable()
        {
            SettingsMenu.OpenStateChanged += OnSettingsOpenStateChanged;
            FiltersMenu.OpenStateChanged += OnFiltersOpenStateChanged;
            if (_openMenus.Count > 0)
            {
                RefreshOvershell();
            }
        }

        private void OnDisable()
        {
            SettingsMenu.OpenStateChanged -= OnSettingsOpenStateChanged;
            FiltersMenu.OpenStateChanged -= OnFiltersOpenStateChanged;
            if (_overshell != null)
            {
                SetOvershellHost(null);
            }
            _lastOpenMenu = Menu.None;

            // Set the last open menu to the first instance of the allowed menu
            // Loops from top to bottom
            foreach (var menu in _openMenus)
            {
                if (_allowedLastOpenMenus.Contains(menu))
                {
                    _lastOpenMenu = menu;
                    break;
                }
            }
        }

        public MenuObject PushMenu(Menu menu, bool setActiveImmediate = true)
        {
            bool hideOther;

            // Get the new one
            if (_menus.TryGetValue(menu, out var newMenu))
            {
                hideOther = newMenu.HideBelow;
            }
            else
            {
                throw new InvalidOperationException($"Failed to open menu {menu}.");
            }

            // Close the currently open one
            if (hideOther && _openMenus.TryPeek(out var currentMenuEnum) &&
                _menus.TryGetValue(currentMenuEnum, out var currentMenu))
            {
                currentMenu.gameObject.SetActive(false);
            }

            // Push it onto the stack before showing it
            _openMenus.Push(menu);

            // Show the new one
            if (setActiveImmediate)
            {
                newMenu.gameObject.SetActive(true);
                RefreshOvershell();
            }

            return newMenu;
        }

        public MenuObject OpenOrFocusMenu(Menu menu)
        {
            if (_openMenus.TryPeek(out var top) && top == menu && _menus.TryGetValue(menu, out var existingTop))
            {
                if (!existingTop.gameObject.activeSelf)
                {
                    existingTop.gameObject.SetActive(true);
                    RefreshOvershell();
                }

                return existingTop;
            }

            if (_openMenus.Contains(menu))
            {
                while (_openMenus.Count > 1 && _openMenus.Peek() != menu)
                {
                    if (_openMenus.TryPop(out var poppedEnum) && _menus.TryGetValue(poppedEnum, out var poppedMenu))
                    {
                        poppedMenu.gameObject.SetActive(false);
                    }
                }

                if (_openMenus.TryPeek(out var targetEnum) && _menus.TryGetValue(targetEnum, out var targetMenu))
                {
                    targetMenu.gameObject.SetActive(true);
                    RefreshOvershell();
                    return targetMenu;
                }
            }

            return PushMenu(menu);
        }

        public void PopMenu()
        {
            //Don't pop the only remaining menu
            if (_openMenus.Count == 1)
            {
                return;
            }

            // Close the currently open one
            if (_openMenus.TryPop(out var currentMenuEnum) &&
                _menus.TryGetValue(currentMenuEnum, out var currentMenu))
            {
                currentMenu.gameObject.SetActive(false);
            }

            if (_openMenus.TryPeek(out var newMenuEnum) &&
                _menus.TryGetValue(newMenuEnum, out var newMenu))
            {
                newMenu.gameObject.SetActive(true);
            }
            else
            {
                throw new InvalidOperationException($"Failed to open menu {newMenuEnum}.");
            }

            RefreshOvershell();
        }

        private void OnSettingsOpenStateChanged(bool isOpen)
        {
            _isSettingsOpen = isOpen;
            RefreshOvershell();
        }

        private void OnFiltersOpenStateChanged(bool isOpen)
        {
            _isFiltersOpen = isOpen;
            RefreshOvershell();
        }

        public void RefreshOvershell()
        {
            SetOvershellHost(FindOvershellHost());
            if (_isSettingsOpen || _isFiltersOpen)
            {
                _overshell.Hide();
            }
            else
            {
                _overshell.Unhide();
            }
        }

        private MenuObject FindOvershellHost()
        {
            if (!_openMenus.TryPeek(out var top))
            {
                return null;
            }

            if (!_menus.TryGetValue(top, out var menu))
            {
                return null;
            }

            bool canHost = menu.SupportsOvershell && menu.gameObject.activeInHierarchy;
            return canHost ? menu : null;
        }

        private void SetOvershellHost(MenuObject host)
        {
            bool showStrip = host != null;
            if (showStrip == _overshell.IsEverywhere)
            {
                return;
            }

            if (showStrip)
            {
                _overshell.OpenMenuStrip();
            }
            else
            {
                _overshell.CloseStrip();
            }
        }

        // Disables the current menu without popping it from the stack
        public void DisableCurrentMenu()
        {
            if (_openMenus.TryPeek(out var currentMenuEnum) && _menus.TryGetValue(currentMenuEnum, out var currentMenu))
            {
                currentMenu.gameObject.SetActive(false);
            }

            RefreshOvershell();
        }

        public void ReactivateCurrentMenu(bool forceRefreshIfActive = true)
        {
            // Show the under one
            if (_openMenus.TryPeek(out var menu) && _menus.TryGetValue(menu, out var newMenu))
            {
                if (!forceRefreshIfActive && newMenu.gameObject.activeSelf)
                {
                    return;
                }

                if (_reactivateCoroutine != null)
                {
                    StopCoroutine(_reactivateCoroutine);
                    _reactivateCoroutine = null;
                }

                _reactivateCoroutine = StartCoroutine(ReactivateMenuCoroutine(newMenu.gameObject));
            }
            else
            {
                throw new InvalidOperationException($"Failed to activate menu {menu}.");
            }
        }

        private System.Collections.IEnumerator ReactivateMenuCoroutine(GameObject menuObject)
        {
            if (menuObject == null)
            {
                _reactivateCoroutine = null;
                yield break;
            }

            // Defer activation toggles to avoid SetActive during another object's OnEnable/OnDisable.
            yield return null;

            if (menuObject.activeSelf)
            {
                menuObject.SetActive(false);
                yield return null;
            }

            menuObject.SetActive(true);
            RefreshOvershell();
            _reactivateCoroutine = null;
        }
    }
}
