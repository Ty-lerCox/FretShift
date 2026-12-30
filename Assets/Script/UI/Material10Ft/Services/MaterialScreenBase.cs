#nullable enable
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using YARG.Core.Input;
using YARG.Menu;
using YARG.Menu.Navigation;
using YARG.Menu.Persistent;

namespace YARG.UI.Material10Ft
{
    /// <summary>
    /// Shared base MonoBehaviour for all FretShift Material10Ft / AAA UI v3 full-screen menus.
    /// Owns overlay Canvas configuration (supporting native 1920x1080 V3 scaling + 1440x810 Wave-2 bridge),
    /// legacy prefab hiding, the Locked 5-Fret NavigationScheme contract, shared mouse scroll wheel dispatch,
    /// reactive CouchSession subscriptions, and modal close refresh.
    /// </summary>
    public abstract class MaterialScreenBase : MonoBehaviour, IScrollHandler
    {
        private const float MOUSE_SCROLL_COOLDOWN = 1f / 60f;

        private NavigationScheme? _scheme;
        private RectTransform? _transitionBackdrop;
        private RectTransform? _screenHost;
        private CanvasGroup? _screenCanvasGroup;
        private bool _legacyHidden;
        private bool _built;
        private bool _wasDialogOpen;
        private bool _dirty;
        private float _nextScrollTime;

        protected virtual int SortingOrder => MaterialTokens.OVERLAY_SORTING_ORDER;
        protected virtual bool AllowsMusicPlayer => false;
        protected virtual bool SuppressHelpBar => true;
        protected virtual MenuManager.Menu? AutoConfigureMenuType => null;

        /// <summary>
        /// When <c>true</c>, mounts a stationary <see cref="MaterialTokens.Surface"/> base behind the
        /// upward-settling screen host so the top 14px never exposes clear edges during entrance motion.
        /// Overlays that dim live gameplay or underlying menus override this to <c>false</c>.
        /// </summary>
        protected virtual bool UseOpaqueTransitionBackdrop => true;

        /// <summary>
        /// Set <c>true</c> on screens migrated to native 1920x1080 AAA UI v3 reference dimensions
        /// (exact 2.0x integer scale on 4K 3840x2160 displays).
        /// </summary>
        protected virtual bool UseV3Native1080pCanvas => true;

        protected virtual void Awake()
        {
            if (AutoConfigureMenuType.HasValue && TryGetComponent<MenuObject>(out var menuObj))
            {
                menuObj.Configure(AutoConfigureMenuType.Value, hideBelow: true, supportsOvershell: false);
            }

            MaterialLayout.ConfigureOverlayCanvas(gameObject, SortingOrder, UseV3Native1080pCanvas);
            HideLegacyPrefabChildren();
        }

        protected virtual void OnEnable()
        {
            MaterialLayout.ConfigureOverlayCanvas(gameObject, SortingOrder, UseV3Native1080pCanvas);
            CouchSessionService.EnsureInitialized();
            HideLegacyPrefabChildren();
            MaterialLayout.ResetHoverGuardForNewScreen();

            EnsureBuilt();
            CouchSessionService.SessionChanged += HandleSessionChanged;
            PushNavigationScheme();

            OnScreenOpened();
            RefreshScreen();
            PlayScreenEntrance();
        }

        protected virtual void OnDisable()
        {
            ResetScreenEntrance();
            CouchSessionService.SessionChanged -= HandleSessionChanged;
            RemoveNavigationScheme();
            OnScreenClosed();
        }

        protected virtual void Update()
        {
            bool dialogNow = (DialogManager.Instance != null && DialogManager.Instance.IsDialogShowing) || V3ModalSheet.IsOpen;
            if (_wasDialogOpen && !dialogNow)
            {
                _dirty = true;
            }
            _wasDialogOpen = dialogNow;

            if (_dirty && !dialogNow)
            {
                _dirty = false;
                RefreshScreen();
            }
        }

        protected void MarkDirty() => _dirty = true;

        private void HandleSessionChanged()
        {
            if (isActiveAndEnabled)
            {
                _dirty = true;
            }
        }

        private void EnsureBuilt()
        {
            if (_built && _screenHost != null)
            {
                return;
            }

            if (UseOpaqueTransitionBackdrop && _transitionBackdrop == null)
            {
                _transitionBackdrop = MaterialLayout.CreateChild(transform, $"{GetType().Name}_TransitionBase");
                MaterialLayout.Stretch(_transitionBackdrop);
                var baseImg = _transitionBackdrop.gameObject.AddComponent<Image>();
                baseImg.color = MaterialTokens.Surface;
                baseImg.raycastTarget = false;
            }

            _screenHost = MaterialLayout.CreateChild(transform, $"{GetType().Name}_Material10FtHost");
            MaterialLayout.Stretch(_screenHost);
            _screenCanvasGroup = _screenHost.gameObject.AddComponent<CanvasGroup>();
            OnBuildScreen(_screenHost);
            _built = true;
        }

        /// <summary>
        /// Plays a crisp 140 ms <c>OutCubic</c> CanvasGroup fade and subtle 14px upward settle on screen open.
        /// Overlays with custom scrim + floating sheet entrances can override this hook.
        /// </summary>
        protected virtual void PlayScreenEntrance()
        {
            if (_screenHost == null || _screenCanvasGroup == null)
            {
                return;
            }

            _screenHost.DOKill();
            _screenCanvasGroup.DOKill();

            if (MaterialMotion.ReducedMotion || !isActiveAndEnabled)
            {
                _screenCanvasGroup.alpha = 1f;
                _screenHost.anchoredPosition = Vector2.zero;
                return;
            }

            _screenCanvasGroup.alpha = 0f;
            _screenHost.anchoredPosition = new Vector2(0f, -14f);

            _screenCanvasGroup.DOFade(1f, MaterialMotion.ScreenEnterSeconds)
                .SetEase(Ease.OutCubic)
                .SetUpdate(true)
                .SetLink(gameObject)
                .SetTarget(_screenCanvasGroup);

            DOTween.To(
                    () => _screenHost.anchoredPosition,
                    pos => _screenHost.anchoredPosition = pos,
                    Vector2.zero,
                    MaterialMotion.ScreenEnterSeconds)
                .SetEase(Ease.OutCubic)
                .SetUpdate(true)
                .SetLink(gameObject)
                .SetTarget(_screenHost);
        }

        /// <summary>
        /// Kills any in-flight entrance tweens and restores canonical transform/alpha so reopened screens never drift.
        /// </summary>
        protected virtual void ResetScreenEntrance()
        {
            if (_screenHost != null)
            {
                _screenHost.DOKill();
                _screenHost.anchoredPosition = Vector2.zero;
                _screenHost.localScale = Vector3.one;
            }

            if (_screenCanvasGroup != null)
            {
                _screenCanvasGroup.DOKill();
                _screenCanvasGroup.alpha = 1f;
            }
        }

        private void HideLegacyPrefabChildren()
        {
            if (_legacyHidden)
            {
                return;
            }

            for (int i = 0; i < transform.childCount; i++)
            {
                var child = transform.GetChild(i);
                if (child != null && child != _screenHost && child != _transitionBackdrop)
                {
                    child.gameObject.SetActive(false);
                }
            }

            _legacyHidden = true;
        }

        private void PushNavigationScheme()
        {
            if (Navigator.Instance == null)
            {
                return;
            }

            RemoveNavigationScheme();

            _scheme = new NavigationScheme(new List<NavigationScheme.Entry>
            {
                new(MenuAction.Green, "Menu.Common.Confirm", OnFretGreen),
                new(MenuAction.Red, "Menu.Common.Back", OnFretRed),
                new(MenuAction.Yellow, "Menu.Common.Select", OnFretYellow),
                new(MenuAction.Blue, "Menu.Common.Select", OnFretBlue),
                new(MenuAction.Orange, "Menu.Common.Select", OnFretOrange),
                new(MenuAction.Select, "Menu.Common.Select", OnFretSelect),
                new(MenuAction.Up, "Menu.Common.Up", _ => OnNavigateVertical(-1)),
                new(MenuAction.Down, "Menu.Common.Down", _ => OnNavigateVertical(1)),
                new(MenuAction.Left, "Menu.Common.Left", _ => OnNavigateHorizontal(-1)),
                new(MenuAction.Right, "Menu.Common.Right", _ => OnNavigateHorizontal(1)),
            }, allowsMusicPlayer: AllowsMusicPlayer, suppressHelpBar: SuppressHelpBar);

            Navigator.Instance.PushSchemeImmediate(_scheme);
        }

        private void RemoveNavigationScheme()
        {
            if (_scheme != null && Navigator.Instance != null)
            {
                Navigator.Instance.RemoveScheme(_scheme);
                _scheme = null;
            }
        }

        /// <summary>Called once to mount reusable Material10Ft shell, layouts, and child components.</summary>
        protected abstract void OnBuildScreen(RectTransform host);

        /// <summary>Called on enable and whenever data changes to re-bind live state into mounted components.</summary>
        protected abstract void RefreshScreen();

        /// <summary>Optional hook invoked right before RefreshScreen() when the menu opens.</summary>
        protected virtual void OnScreenOpened() { }

        /// <summary>Optional hook invoked on OnDisable.</summary>
        protected virtual void OnScreenClosed() { }

        // Locked 5-Fret Semantic Contract
        protected virtual void OnFretGreen() { }
        protected virtual void OnFretRed()
        {
            if (MenuManager.Instance != null)
            {
                MenuManager.Instance.PopMenu();
            }
        }
        protected virtual void OnFretYellow() { }
        protected virtual void OnFretBlue() { }
        protected virtual void OnFretOrange() { }
        protected virtual void OnFretSelect() { }
        protected virtual void OnNavigateVertical(int delta) { }
        protected virtual void OnNavigateHorizontal(int delta) { }

        /// <summary>
        /// Handles mouse scroll wheel input when not already consumed by a child ScrollRect.
        /// <paramref name="direction"/> is -1 for wheel up (previous) and +1 for wheel down (next).
        /// Return true if consumed.
        /// </summary>
        protected virtual bool OnMouseWheelScroll(int direction, bool fastModifier) => false;

        public void OnScroll(PointerEventData eventData)
        {
            if ((DialogManager.Instance != null && DialogManager.Instance.IsDialogShowing) || V3ModalSheet.IsOpen)
            {
                return;
            }

            float y = eventData.scrollDelta.y;
            if (Mathf.Abs(y) < 0.01f || Time.unscaledTime < _nextScrollTime)
            {
                return;
            }

            int direction = y > 0f ? -1 : 1;
            var kb = Keyboard.current;
            bool fast = kb != null && (kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed);
            if (OnMouseWheelScroll(direction, fast))
            {
                _nextScrollTime = Time.unscaledTime + MOUSE_SCROLL_COOLDOWN;
                eventData.Use();
            }
        }
    }
}
