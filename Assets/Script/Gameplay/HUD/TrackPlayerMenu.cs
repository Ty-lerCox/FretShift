using System;
using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.UI;
using YARG.Accounts;
using YARG.Core;
using YARG.Core.Audio;
using YARG.Core.Input;
using YARG.Core.Networking.Protocol;
using YARG.Menu.Persistent;
using YARG.Player;
using YARG.Settings;
using YARG.Tour;
using YARG.UI.Material10Ft;

namespace YARG.Gameplay.HUD
{
    public readonly struct PlayerMenuItem
    {
        public string       Label        { get; }
        public Func<string> LabelGetter  { get; }
        public Action       OnConfirm    { get; }
        public Action<int>  OnStep       { get; }
        public Func<bool>   IsEnabled    { get; }
        public bool         OpensSubMenu { get; }

        public string CurrentLabel => LabelGetter != null ? LabelGetter() : Label;

        public PlayerMenuItem(
            string label,
            Action onConfirm,
            Func<bool> isEnabled = null,
            Action<int> onStep = null,
            Func<string> labelGetter = null,
            bool opensSubMenu = false)
        {
            Label = label;
            LabelGetter = labelGetter;
            OnConfirm = onConfirm;
            OnStep = onStep;
            IsEnabled = isEnabled;
            OpensSubMenu = opensSubMenu;
        }
    }

    public class TrackPlayerMenu : MonoBehaviour
    {
        private const float OPEN_SECONDS         = 0.18f;
        private const float CLOSE_SECONDS        = 0.16f;
        private const float BOTTOM_MARGIN_PX     = 12f;
        private const float CLOSED_EXTRA_OFFSET  = 16f;
        private const float DOCKED_SLIDE_OFFSET  = 14f;
        private const float TRACK_WIDTH_FILL     = 0.94f;
        private const float DEFAULT_CARD_WIDTH   = 312f;
        private const float MAX_TRACK_CARD_WIDTH = 356f;
        private const float DISABLED_ALPHA       = 0.38f;
        private const int   MAX_TRACK_SLOTS      = 6;
        private const int   MAX_DOCKED_SLOTS     = 6;
        private const float ROW_HEIGHT           = 36f;
        private const float ROW_SPACING          = 4f;
        private const float CHROME_FIXED_HEIGHT  = 98f; // padding (22) + header (32) + 2 dividers (2) + footer (20) + gaps (22)

        // Kept serialized for TrackPlayerMenu.prefab compatibility
        [SerializeField]
        private TextMeshProUGUI _headingText;

        [SerializeField]
        private Image _icon;

        [SerializeField]
        private Color _normalColor = new(0f, 0.23f, 0.36f, 0f);

        [SerializeField]
        private Color _selectedColor = Color.white;

        [SerializeField]
        private MenuSlot[] _slots;

        private readonly struct SubMenuFrame
        {
            public readonly IReadOnlyList<PlayerMenuItem> Items;
            public readonly int SelectedIndex;
            public readonly int ScrollOffset;
            public readonly Func<string> BadgeTextGetter;

            public SubMenuFrame(
                IReadOnlyList<PlayerMenuItem> items,
                int selectedIndex,
                int scrollOffset,
                Func<string> badgeTextGetter)
            {
                Items = items;
                SelectedIndex = selectedIndex;
                ScrollOffset = scrollOffset;
                BadgeTextGetter = badgeTextGetter;
            }
        }

        private sealed class V3RowSlot
        {
            public GameObject Root;
            public SdfRoundedImage Pill;
            public TextMeshProUGUI Label;
            public TextMeshProUGUI Cue;
        }

        private static readonly Color StageNoirSurface    = MaterialTokens.Hex("#141316", 0.92f);
        private static readonly Color StageNoirOutline    = MaterialTokens.Hex("#FFFFFF", 0.12f);
        private static readonly Color StageNoirDivider    = MaterialTokens.Hex("#FFFFFF", 0.08f);
        private static readonly Color WarmAlabasterPill   = MaterialTokens.Hex("#F6F3EC", 1.00f);
        private static readonly Color DarkInk             = MaterialTokens.Hex("#141316", 1.00f);
        private static readonly Color DarkCueInk          = MaterialTokens.Hex("#4A453F", 1.00f);
        private static readonly Color UnfocusedInk        = MaterialTokens.Hex("#F6F3EC", 0.94f);
        private static readonly Color StudioGold          = MaterialTokens.Hex("#F5BC4E", 1.00f);
        private static readonly Color StudioGoldContainer = MaterialTokens.Hex("#3F2E0D", 0.92f);
        private static readonly Color MutedHintInk        = MaterialTokens.Hex("#B8B2A8", 0.90f);

        private Canvas                        _canvas;
        private CanvasGroup                   _canvasGroup;
        private float                         _defaultWidth = DEFAULT_CARD_WIDTH;
        private float                         _openY;
        private float                         _closedY;
        private float                         _lastBaseX = float.NaN;
        private float                         _lastTrackWidth = float.NaN;
        private float                         _lastPanelHeight = float.NaN;
        private RectTransform                 _panel;
        private YargPlayer                    _player;
        private PlayerCardHeader              _header;
        private IReadOnlyList<PlayerMenuItem> _items = Array.Empty<PlayerMenuItem>();
        private readonly Stack<SubMenuFrame>  _subMenuStack = new();
        private Func<string>                  _badgeTextGetter;
        private int                           _selectedIndex;
        private int                           _scrollOffset;
        private int                           _openedFrame = -1;

        private bool                          _isDockedMode;
        private bool                          _isDockedLeft;
        private float                         _dockedRightOffsetPx;
        private float                         _dockedOpenY;
        private float                         _dockedClosedY;

        private float DockedAnchoredX => _isDockedLeft ? _dockedRightOffsetPx : -_dockedRightOffsetPx;
        public RectTransform PanelRect => _panel;

        private bool                          _v3Built;
        private RectTransform                 _v3Host;
        private Image                         _v3IconImage;
        private TextMeshProUGUI               _v3HeadingLabel;
        private SdfRoundedImage               _v3HeaderBadgeBg;
        private TextMeshProUGUI               _v3HeaderBadgeLabel;
        private RectTransform                 _v3RowsContainer;
        private readonly V3RowSlot[]          _v3Slots = new V3RowSlot[MAX_TRACK_SLOTS];
        private TextMeshProUGUI               _v3FooterLabel;
        private AsyncOperationHandle<Sprite>  _v3IconHandle;
        private string                        _v3IconKey;

        public event Action<bool> Closed;

        public bool IsOpen      { get; private set; }
        public int  ClosedFrame { get; private set; } = -1;

        private Camera CanvasCamera =>
            _canvas == null || _canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : _canvas.worldCamera;

        private int MaxVisibleSlots => _isDockedMode ? MAX_DOCKED_SLOTS : MAX_TRACK_SLOTS;

        private int ActiveSlotCount =>
            Mathf.Clamp(_items != null && _items.Count > 0 ? _items.Count : 1, 1, MaxVisibleSlots);

        private GameManager _gameManager;

        private void Awake()
        {
            _panel = (RectTransform) transform;
            _canvas = GetComponentInParent<Canvas>();
            if (_panel.sizeDelta.x > 40f)
            {
                _defaultWidth = DEFAULT_CARD_WIDTH;
            }
            EnsureV3ChromeBuilt();
        }

        private void OnDisable()
        {
            _panel?.DOKill();
            _canvasGroup?.DOKill();
            MarkClosed(immediate: true);
        }

        private void OnDestroy()
        {
            if (_player != null)
            {
                _player.MenuInput -= OnMenuInput;
            }

            _panel?.DOKill();
            _canvasGroup?.DOKill();
            _header?.ReleaseIcon();
            ReleaseV3Icon();
        }

        public void Initialize(YargPlayer player, GameManager gameManager)
        {
            _panel = (RectTransform) transform;
            _canvas = GetComponentInParent<Canvas>();
            EnsureV3ChromeBuilt();

            if (_player != null)
            {
                _player.MenuInput -= OnMenuInput;
            }

            _player = player;
            _player.MenuInput += OnMenuInput;
            _gameManager = gameManager;

            RefreshHeaderIdentity();
            LoadV3InstrumentIcon(player.GetInstrumentSprite());
        }

        /// <summary>
        /// Initializes a compact docked Stage Noir V3 Overshell anchored at the top-right corner
        /// of its parent HUD container (used by <see cref="VocalsPlayerHUD"/> so it never covers
        /// the 3D instrument highways below).
        /// </summary>
        public void InitializeDockedTopRight(
            YargPlayer player,
            GameManager gameManager,
            float rightOffsetPx = 20f,
            float topOffsetPx = 10f,
            float widthPx = 268f)
        {
            _isDockedMode = true;
            _isDockedLeft = false;
            _defaultWidth = widthPx;
            _dockedRightOffsetPx = rightOffsetPx;
            _dockedOpenY = -topOffsetPx;
            _dockedClosedY = -topOffsetPx + DOCKED_SLIDE_OFFSET;

            Initialize(player, gameManager);

            _panel.anchorMin = new Vector2(1f, 1f);
            _panel.anchorMax = new Vector2(1f, 1f);
            _panel.pivot = new Vector2(1f, 1f);
            _panel.localScale = Vector3.one;
            _panel.sizeDelta = new Vector2(widthPx, ComputePanelHeightForSlots(3));
            _panel.anchoredPosition = new Vector2(DockedAnchoredX, _dockedClosedY);
            if (_canvasGroup != null)
            {
                _canvasGroup.alpha = 0f;
            }

            HideImmediate();
        }

        /// <summary>
        /// Initializes a compact docked Stage Noir V3 Overshell anchored at the top-left corner
        /// of its parent HUD container (used for Singer 1 when 2 simultaneous vocalists are active
        /// so Singer 1 and Singer 2 overshells never overlap each other or the 3D highways below).
        /// </summary>
        public void InitializeDockedTopLeft(
            YargPlayer player,
            GameManager gameManager,
            float leftOffsetPx = 20f,
            float topOffsetPx = 10f,
            float widthPx = 268f)
        {
            _isDockedMode = true;
            _isDockedLeft = true;
            _defaultWidth = widthPx;
            _dockedRightOffsetPx = leftOffsetPx;
            _dockedOpenY = -topOffsetPx;
            _dockedClosedY = -topOffsetPx + DOCKED_SLIDE_OFFSET;

            Initialize(player, gameManager);

            _panel.anchorMin = new Vector2(0f, 1f);
            _panel.anchorMax = new Vector2(0f, 1f);
            _panel.pivot = new Vector2(0f, 1f);
            _panel.localScale = Vector3.one;
            _panel.sizeDelta = new Vector2(widthPx, ComputePanelHeightForSlots(3));
            _panel.anchoredPosition = new Vector2(DockedAnchoredX, _dockedClosedY);
            if (_canvasGroup != null)
            {
                _canvasGroup.alpha = 0f;
            }

            HideImmediate();
        }

        public void UpdateDockedOffsets(float horizontalOffsetPx, float topOffsetPx, float widthPx)
        {
            if (!_isDockedMode || _panel == null)
            {
                return;
            }

            _defaultWidth = widthPx;
            _dockedRightOffsetPx = horizontalOffsetPx;
            _dockedOpenY = -topOffsetPx;
            _dockedClosedY = -topOffsetPx + DOCKED_SLIDE_OFFSET;

            _panel.DOKill();
            _panel.sizeDelta = new Vector2(widthPx, ComputePanelHeightForSlots(ActiveSlotCount));
            _panel.anchoredPosition = new Vector2(DockedAnchoredX, IsOpen ? _dockedOpenY : _dockedClosedY);
        }

#if UNITY_EDITOR || YARG_DEV_BUILD
        public bool QaSelectItemContaining(string substring)
        {
            if (_items == null || string.IsNullOrEmpty(substring))
            {
                return false;
            }

            for (int i = 0; i < _items.Count; i++)
            {
                string label = _items[i].CurrentLabel ?? _items[i].Label ?? string.Empty;
                if (_items[i].IsUsable() && label.IndexOf(substring, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    _selectedIndex = i;
                    EnsureSelectionVisible();
                    RefreshSelection();
                    return true;
                }
            }

            return false;
        }

        public void QaConfirmSelectedItem() => ConfirmSelection();

        public void QaStepSelectedItem(int direction) => StepSelection(direction);
#endif

        public void SetItems(IReadOnlyList<PlayerMenuItem> items)
        {
            _subMenuStack.Clear();
            _badgeTextGetter = null;
            BindItemsInternal(items ?? Array.Empty<PlayerMenuItem>(), preferredIndex: null, preferredScroll: 0);
        }

        public void PushSubMenu(IReadOnlyList<PlayerMenuItem> subItems, Func<string> badgeTextGetter = null)
        {
            if (subItems == null || subItems.Count == 0)
            {
                return;
            }

            _subMenuStack.Push(new SubMenuFrame(_items, _selectedIndex, _scrollOffset, _badgeTextGetter));
            _badgeTextGetter = badgeTextGetter;
            BindItemsInternal(subItems, preferredIndex: null, preferredScroll: 0);
        }

        public bool PopSubMenu()
        {
            if (_subMenuStack.Count == 0)
            {
                return false;
            }

            var prev = _subMenuStack.Pop();
            _badgeTextGetter = prev.BadgeTextGetter;
            BindItemsInternal(prev.Items, preferredIndex: prev.SelectedIndex, preferredScroll: prev.ScrollOffset);
            return true;
        }

        private void BindItemsInternal(
            IReadOnlyList<PlayerMenuItem> items,
            int? preferredIndex,
            int preferredScroll)
        {
            EnsureV3ChromeBuilt();
            _items = items;

            if (preferredIndex.HasValue &&
                preferredIndex.Value >= 0 &&
                preferredIndex.Value < _items.Count &&
                _items[preferredIndex.Value].IsUsable())
            {
                _selectedIndex = preferredIndex.Value;
            }
            else
            {
                _selectedIndex = _items.FirstUsableIndex();
            }

            _scrollOffset = Mathf.Max(0, preferredScroll);
            UpdatePanelHeightForCurrentItems();
            EnsureSelectionVisible();
            RefreshSelection();
        }

        public void Open()
        {
            if (IsOpen)
            {
                return;
            }

            EnsureV3ChromeBuilt();
            RefreshHeaderIdentity();
            RefreshSelection();

            IsOpen = true;
            _openedFrame = Time.frameCount;

            _panel.DOKill();
            _canvasGroup?.DOKill();

            if (_isDockedMode)
            {
                _panel.anchoredPosition = new Vector2(DockedAnchoredX, _dockedClosedY);
                if (_canvasGroup != null)
                {
                    _canvasGroup.alpha = 0f;
                    _canvasGroup.DOFade(1f, OPEN_SECONDS).SetEase(Ease.OutQuad).SetUpdate(true);
                }
                gameObject.SetActive(true);
                _panel.DOAnchorPosY(_dockedOpenY, OPEN_SECONDS).SetEase(Ease.OutCubic).SetUpdate(true);
            }
            else
            {
                if (_canvasGroup != null)
                {
                    _canvasGroup.alpha = 1f;
                }
                _panel.localPosition = new Vector3(_panel.localPosition.x, _closedY, 0f);
                gameObject.SetActive(true);
                SlideTo(targetY: _openY, duration: OPEN_SECONDS, ease: Ease.OutCubic);
            }
        }

        public void Close()
        {
            if (!IsOpen)
            {
                return;
            }

            MarkClosed(immediate: false);
            _panel.DOKill();
            _canvasGroup?.DOKill();

            if (_isDockedMode)
            {
                if (_canvasGroup != null)
                {
                    _canvasGroup.DOFade(0f, CLOSE_SECONDS).SetEase(Ease.InQuad).SetUpdate(true);
                }
                _panel.DOAnchorPosY(_dockedClosedY, CLOSE_SECONDS)
                    .SetEase(Ease.InCubic)
                    .SetUpdate(true)
                    .OnComplete(() =>
                    {
                        if (!IsOpen)
                        {
                            gameObject.SetActive(false);
                        }
                    });
            }
            else
            {
                SlideTo(targetY: _closedY, duration: CLOSE_SECONDS, ease: Ease.InCubic)
                    .OnComplete(() =>
                    {
                        if (!IsOpen)
                        {
                            gameObject.SetActive(false);
                        }
                    });
            }
        }

        private void MarkClosed(bool immediate)
        {
            if (!IsOpen)
            {
                return;
            }

            IsOpen = false;
            ClosedFrame = Time.frameCount;
            _subMenuStack.Clear();
            _badgeTextGetter = null;
            Closed?.Invoke(immediate);
        }

        private Tweener SlideTo(float targetY, float duration, Ease ease)
        {
            _panel.DOKill();
            return _panel.DOLocalMoveY(endValue: targetY, duration: duration)
                .SetEase(ease)
                .SetUpdate(isIndependentUpdate: true);
        }

        public void SetLayout(float baseScreenX, float trackWidth)
        {
            if (_isDockedMode)
            {
                return;
            }

            EnsureV3ChromeBuilt();
            if (_canvas == null)
            {
                _canvas = GetComponentInParent<Canvas>();
            }
            if (_canvas == null)
            {
                return;
            }

            float currentHeight = _panel.sizeDelta.y;
            if (Mathf.Approximately(baseScreenX, _lastBaseX) &&
                Mathf.Approximately(trackWidth, _lastTrackWidth) &&
                Mathf.Approximately(currentHeight, _lastPanelHeight))
            {
                return;
            }

            _lastBaseX = baseScreenX;
            _lastTrackWidth = trackWidth;
            _lastPanelHeight = currentHeight;

            var parent = (RectTransform) transform.parent;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(
                rect: parent,
                screenPoint: new Vector2(baseScreenX, 0f),
                cam: CanvasCamera,
                localPoint: out var screenBottom);

            float scaleFactor = Mathf.Max(0.01f, _canvas.scaleFactor);
            float usableCanvasWidth = (trackWidth * TRACK_WIDTH_FILL) / scaleFactor;
            float trackScale = Mathf.Min(1f, usableCanvasWidth / _defaultWidth);
            float cardWidth = Mathf.Clamp(usableCanvasWidth, _defaultWidth, MAX_TRACK_CARD_WIDTH);

            _panel.sizeDelta = new Vector2(x: cardWidth, y: currentHeight);
            _panel.localScale = Vector3.one * trackScale;

            float panelHalfHeight = (currentHeight * trackScale) * 0.5f;
            _closedY = screenBottom.y - panelHalfHeight - (CLOSED_EXTRA_OFFSET * trackScale);
            _openY = screenBottom.y + panelHalfHeight + (BOTTOM_MARGIN_PX * trackScale);

            float currentY = DOTween.IsTweening(_panel) ? _panel.localPosition.y : (IsOpen ? _openY : _closedY);
            _panel.localPosition = new Vector3(x: screenBottom.x, y: currentY, z: 0f);
        }

        public void HideImmediate()
        {
            MarkClosed(immediate: true);
            _panel?.DOKill();
            _canvasGroup?.DOKill();
            if (_isDockedMode && _panel != null)
            {
                _panel.anchoredPosition = new Vector2(DockedAnchoredX, _dockedClosedY);
                if (_canvasGroup != null)
                {
                    _canvasGroup.alpha = 0f;
                }
            }
            gameObject.SetActive(false);
        }

        public void Refresh()
        {
            if (IsOpen)
            {
                RefreshHeaderIdentity();
                RefreshSelection();
            }
        }

        private void ConfirmSelection()
        {
            if (_items == null || _items.Count == 0 || _selectedIndex < 0 || _selectedIndex >= _items.Count)
            {
                return;
            }

            var item = _items[_selectedIndex];
            if (item.IsUsable())
            {
                item.OnConfirm?.Invoke();
                if (IsOpen)
                {
                    RefreshSelection();
                }
            }
            else
            {
                RefreshSelection();
            }
        }

        private void StepSelection(int direction)
        {
            if (_items == null || _items.Count == 0 || _selectedIndex < 0 || _selectedIndex >= _items.Count)
            {
                return;
            }

            var item = _items[_selectedIndex];
            if (item.IsUsable() && item.OnStep != null)
            {
                item.OnStep.Invoke(direction);
                RefreshSelection();
            }
        }

        private void MoveSelection(int direction)
        {
            if (_items == null || _items.Count == 0)
            {
                return;
            }

            var nextIndex = _items.NextUsableIndex(_selectedIndex, direction);
            if (nextIndex.HasValue)
            {
                _selectedIndex = nextIndex.Value;
                EnsureSelectionVisible();
                RefreshSelection();
            }
        }

        private void OnMenuInput(YargPlayer _, ref GameInput input)
        {
            if (!IsOpen || !input.Button || Time.frameCount == _openedFrame)
            {
                return;
            }

            if (_gameManager != null && _gameManager.Paused && !_gameManager.IsPausedByTrackOvershell)
            {
                return;
            }

            if (DialogManager.Instance != null && DialogManager.Instance.IsDialogShowing)
            {
                return;
            }

            bool isLefty = _player != null && _player.Profile.LeftyFlip;
            var action = ((MenuAction) input.Action).AdjustForLeftyFlip(isLefty);
            switch (action)
            {
                case MenuAction.Up:
                    MoveSelection(direction: -1);
                    break;
                case MenuAction.Down:
                    MoveSelection(direction: 1);
                    break;
                case MenuAction.Left:
                    StepSelection(direction: -1);
                    break;
                case MenuAction.Right:
                    StepSelection(direction: 1);
                    break;
                case MenuAction.Green:
                    ConfirmSelection();
                    break;
                case MenuAction.Red:
                    if (!PopSubMenu())
                    {
                        Close();
                    }
                    break;
                case MenuAction.Start:
                    Close();
                    break;
            }
        }

        private void EnsureSelectionVisible()
        {
            int visibleRows = ActiveSlotCount;
            if (_selectedIndex < _scrollOffset)
            {
                _scrollOffset = _selectedIndex;
            }
            else if (_selectedIndex >= _scrollOffset + visibleRows)
            {
                _scrollOffset = _selectedIndex - visibleRows + 1;
            }

            int maxOffset = Mathf.Max(0, (_items?.Count ?? 0) - visibleRows);
            _scrollOffset = Mathf.Clamp(_scrollOffset, 0, maxOffset);
        }

        private void RefreshSelection()
        {
            EnsureV3ChromeBuilt();

            int visibleRows = ActiveSlotCount;
            for (int i = 0; i < MAX_TRACK_SLOTS; i++)
            {
                int itemIndex = _scrollOffset + i;
                if (i < visibleRows && _items != null && itemIndex < _items.Count)
                {
                    var item = _items[itemIndex];
                    bool isSelected = itemIndex == _selectedIndex;
                    bool isEnabled = item.IsUsable();
                    string cue = item.OnStep != null
                        ? "< >"
                        : (item.OpensSubMenu ? ">" : string.Empty);

                    BindV3Slot(_v3Slots[i], item.CurrentLabel, cue, isSelected, isEnabled);
                }
                else
                {
                    _v3Slots[i].Root.SetActive(false);
                }
            }

            if (_v3HeaderBadgeBg != null && _v3HeaderBadgeLabel != null)
            {
                string badgeText = _badgeTextGetter?.Invoke();
                bool hasBadge = !string.IsNullOrWhiteSpace(badgeText);
                _v3HeaderBadgeBg.gameObject.SetActive(hasBadge);
                if (hasBadge)
                {
                    _v3HeaderBadgeLabel.text = badgeText;
                }
            }

            if (_v3FooterLabel != null)
            {
                string dot = MaterialTokens.MidDot();
                _v3FooterLabel.text = _subMenuStack.Count > 0
                    ? $"G Select {dot} R Back"
                    : $"G Select {dot} R Close";
            }
        }

        private static void BindV3Slot(V3RowSlot slot, string label, string cue, bool isSelected, bool isEnabled)
        {
            slot.Root.SetActive(true);
            slot.Pill.color = isSelected ? WarmAlabasterPill : Color.clear;

            Color baseInk = isSelected ? DarkInk : UnfocusedInk;
            if (!isEnabled)
            {
                baseInk.a *= DISABLED_ALPHA;
            }

            slot.Label.text = label;
            slot.Label.color = baseInk;
            slot.Label.fontWeight = isSelected ? FontWeight.Heavy : FontWeight.SemiBold;

            bool showCue = !string.IsNullOrEmpty(cue) && isEnabled;
            slot.Cue.gameObject.SetActive(showCue);
            if (showCue)
            {
                slot.Cue.text = cue;
                slot.Cue.color = isSelected ? DarkCueInk : StudioGold;
            }
        }

        private static float ComputePanelHeightForSlots(int slotCount)
        {
            int clamped = Mathf.Clamp(slotCount, 1, MAX_TRACK_SLOTS);
            float rowsHeight = (clamped * ROW_HEIGHT) + (Mathf.Max(0, clamped - 1) * ROW_SPACING);
            return CHROME_FIXED_HEIGHT + rowsHeight;
        }

        private void UpdatePanelHeightForCurrentItems()
        {
            if (_panel == null)
            {
                return;
            }

            int slots = ActiveSlotCount;
            float rowsHeight = (slots * ROW_HEIGHT) + (Mathf.Max(0, slots - 1) * ROW_SPACING);
            if (_v3RowsContainer != null)
            {
                MaterialLayout.SetLayout(_v3RowsContainer, height: rowsHeight, flexW: 1f, flexH: 0f);
            }

            float targetHeight = CHROME_FIXED_HEIGHT + rowsHeight;
            if (Mathf.Approximately(_panel.sizeDelta.y, targetHeight))
            {
                return;
            }

            _panel.sizeDelta = new Vector2(
                _panel.sizeDelta.x > 40f ? _panel.sizeDelta.x : _defaultWidth,
                targetHeight);

            if (!_isDockedMode && !float.IsNaN(_lastBaseX) && !float.IsNaN(_lastTrackWidth))
            {
                float prevBaseX = _lastBaseX;
                float prevTrackW = _lastTrackWidth;
                _lastPanelHeight = float.NaN;
                SetLayout(prevBaseX, prevTrackW);
            }
        }

        private void RefreshHeaderIdentity()
        {
            if (_v3HeadingLabel == null || _player == null)
            {
                return;
            }

            _v3HeadingLabel.text = ResolvePlayerDisplayName(_player);
        }

        private static string ResolvePlayerDisplayName(YargPlayer player)
        {
            if (player?.Profile == null)
            {
                return "Player";
            }

            if (!player.Profile.IsBot && !player.IsReplay && !player.IsRemote && AccountContainer.IsInitialized)
            {
                var account = AccountContainer.GetActiveAccount(player.Profile.Id);
                if (account != null && !string.IsNullOrWhiteSpace(account.DisplayName))
                {
                    return account.DisplayName;
                }
            }

            return string.IsNullOrWhiteSpace(player.Profile.Name) ? "Player" : player.Profile.Name;
        }

        private void LoadV3InstrumentIcon(string iconKey)
        {
            if (_v3IconImage == null)
            {
                return;
            }

            if (string.Equals(iconKey, _v3IconKey, StringComparison.Ordinal))
            {
                return;
            }

            ReleaseV3Icon();
            _v3IconKey = iconKey;

            if (string.IsNullOrWhiteSpace(iconKey))
            {
                _v3IconImage.gameObject.SetActive(false);
                return;
            }

            try
            {
                _v3IconHandle = Addressables.LoadAssetAsync<Sprite>(iconKey);
                var sprite = _v3IconHandle.WaitForCompletion();
                _v3IconImage.sprite = sprite;
                _v3IconImage.gameObject.SetActive(sprite != null);
            }
            catch
            {
                _v3IconImage.gameObject.SetActive(false);
            }
        }

        private void ReleaseV3Icon()
        {
            if (_v3IconImage != null)
            {
                _v3IconImage.sprite = null;
            }

            _v3IconKey = null;
            if (_v3IconHandle.IsValid())
            {
                Addressables.Release(_v3IconHandle);
            }
        }

        private void EnsureV3ChromeBuilt()
        {
            if (_v3Built && _v3Host != null)
            {
                return;
            }

            _panel = (RectTransform) transform;
            if (_canvas == null)
            {
                _canvas = GetComponentInParent<Canvas>();
            }
            FretShiftSdfMaterialCache.EnsureCanvasChannels(_canvas);

            if (!TryGetComponent(out _canvasGroup))
            {
                _canvasGroup = gameObject.AddComponent<CanvasGroup>();
            }

            // Hide legacy blue PlayerCard and legacy slot elements if instantiated from TrackPlayerMenu.prefab
            for (int i = 0; i < transform.childCount; i++)
            {
                var child = transform.GetChild(i);
                if (child != null && child != _v3Host)
                {
                    child.gameObject.SetActive(false);
                }
            }

            if (_panel.sizeDelta.x < 40f || _panel.sizeDelta.y < 40f)
            {
                _panel.sizeDelta = new Vector2(_defaultWidth, ComputePanelHeightForSlots(4));
            }

            var cardSdf = MaterialLayout.CreateSdfSurface(
                _panel,
                "V3StageNoirOvershell",
                StageNoirSurface,
                radius: 20f,
                borderColor: StageNoirOutline,
                borderThickness: 1f,
                shadowSoftness: 22f,
                shadowOffsetY: -8f,
                shadowAlpha: 0.56f,
                raycastTarget: false);
            _v3Host = cardSdf.rectTransform;
            MaterialLayout.Stretch(_v3Host);
            MaterialLayout.AddVLayout(
                _v3Host,
                spacing: 5.5f,
                padding: new RectOffset(12, 12, 11, 10),
                align: TextAnchor.UpperLeft,
                expandWidth: true,
                expandHeight: false);

            // 1. Header Row (Instrument Icon + Active Player Account Display Name + Optional Live Sub-Pill)
            var headerRow = MaterialLayout.CreateChild(_v3Host, "HeaderRow");
            MaterialLayout.SetLayout(headerRow, height: 30f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(headerRow, spacing: 8f, padding: new RectOffset(4, 4, 0, 0), align: TextAnchor.MiddleLeft);

            var iconRt = MaterialLayout.CreateChild(headerRow, "InstrumentIcon");
            MaterialLayout.SetLayout(iconRt, width: 22f, height: 22f, flexW: 0f, flexH: 0f);
            _v3IconImage = iconRt.gameObject.AddComponent<Image>();
            _v3IconImage.preserveAspect = true;
            _v3IconImage.color = StudioGold;
            _v3IconImage.raycastTarget = false;
            _v3IconImage.gameObject.SetActive(false);

            _v3HeadingLabel = MaterialLayout.CreateText(
                headerRow,
                "Player",
                16.5f,
                MaterialTokens.OnSurface,
                FontWeight.Bold,
                TextAlignmentOptions.MidlineLeft);
            MaterialLayout.SetLayout(_v3HeadingLabel, height: 26f, flexW: 1f, flexH: 0f, minW: 0f);

            _v3HeaderBadgeBg = MaterialLayout.CreateSdfPill(
                headerRow,
                "SubValueBadge",
                StudioGoldContainer,
                borderColor: MaterialTokens.WithAlpha(StudioGold, 0.35f),
                borderThickness: 1f);
            MaterialLayout.SetLayout(_v3HeaderBadgeBg, height: 24f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(_v3HeaderBadgeBg, padding: new RectOffset(10, 10, 0, 0), align: TextAnchor.MiddleCenter);
            _v3HeaderBadgeLabel = MaterialLayout.CreateText(
                _v3HeaderBadgeBg.rectTransform,
                string.Empty,
                12.5f,
                StudioGold,
                FontWeight.Bold,
                TextAlignmentOptions.Center,
                allowOverflow: true);
            MaterialLayout.SetLayout(_v3HeaderBadgeLabel, height: 18f, flexW: 0f, flexH: 0f);
            _v3HeaderBadgeBg.gameObject.SetActive(false);

            // 2. Top Divider
            CreateHairlineDivider(_v3Host, "TopDivider");

            // 3. Menu Rows Container
            _v3RowsContainer = MaterialLayout.CreateChild(_v3Host, "RowsContainer");
            MaterialLayout.SetLayout(_v3RowsContainer, height: (4 * ROW_HEIGHT) + (3 * ROW_SPACING), flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(_v3RowsContainer, spacing: ROW_SPACING, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            for (int i = 0; i < MAX_TRACK_SLOTS; i++)
            {
                var pill = MaterialLayout.CreateSdfSurface(
                    _v3RowsContainer,
                    $"Row_{i}",
                    Color.clear,
                    radius: 14f,
                    raycastTarget: false);
                MaterialLayout.SetLayout(pill, height: ROW_HEIGHT, flexW: 1f, flexH: 0f);
                MaterialLayout.AddHLayout(pill, spacing: 6f, padding: new RectOffset(12, 12, 0, 0), align: TextAnchor.MiddleLeft);

                var lbl = MaterialLayout.CreateText(
                    pill.rectTransform,
                    string.Empty,
                    15f,
                    UnfocusedInk,
                    FontWeight.SemiBold,
                    TextAlignmentOptions.MidlineLeft);
                MaterialLayout.SetLayout(lbl, height: 24f, flexW: 1f, flexH: 0f, minW: 0f);

                var cue = MaterialLayout.CreateText(
                    pill.rectTransform,
                    string.Empty,
                    13.5f,
                    StudioGold,
                    FontWeight.Bold,
                    TextAlignmentOptions.MidlineRight,
                    allowOverflow: true);
                MaterialLayout.SetLayout(cue, height: 22f, flexW: 0f, flexH: 0f);
                cue.gameObject.SetActive(false);

                _v3Slots[i] = new V3RowSlot
                {
                    Root = pill.gameObject,
                    Pill = pill,
                    Label = lbl,
                    Cue = cue,
                };
            }

            // 4. Bottom Divider
            CreateHairlineDivider(_v3Host, "BottomDivider");

            // 5. Muted Secondary Hint Footer
            string dot = MaterialTokens.MidDot();
            _v3FooterLabel = MaterialLayout.CreateText(
                _v3Host,
                $"G Select {dot} R Close",
                12.5f,
                MutedHintInk,
                FontWeight.SemiBold,
                TextAlignmentOptions.Center,
                allowOverflow: true);
            MaterialLayout.SetLayout(_v3FooterLabel, height: 19f, flexW: 1f, flexH: 0f);

            _v3Built = true;
        }

        private static void CreateHairlineDivider(Transform parent, string name)
        {
            var div = MaterialLayout.CreateChild(parent, name);
            MaterialLayout.SetLayout(div, height: 1f, flexW: 1f, flexH: 0f);
            var img = div.gameObject.AddComponent<Image>();
            img.color = StageNoirDivider;
            img.raycastTarget = false;
        }

        [Serializable]
        public struct MenuSlot
        {
            [SerializeField]
            private GameObject _root;

            [SerializeField]
            private Image _background;

            [SerializeField]
            private TextMeshProUGUI _label;

            public void Bind(string label, Color backgroundColor, float textAlpha)
            {
                _label.text = label;
                _label.alpha = textAlpha;
                _background.color = backgroundColor;
                _root.SetActive(true);
            }

            public void Hide() => _root.SetActive(false);
        }
    }

    internal static class TrackPlayerMenuExtensions
    {
        public static MenuAction AdjustForLeftyFlip(this MenuAction action, bool isLeftyFlip)
        {
            if (!isLeftyFlip)
            {
                return action;
            }

            return action switch
            {
                MenuAction.Up    => MenuAction.Down,
                MenuAction.Down  => MenuAction.Up,
                MenuAction.Left  => MenuAction.Right,
                MenuAction.Right => MenuAction.Left,
                _                => action
            };
        }

        public static bool IsUsable(this PlayerMenuItem item) => item.IsEnabled?.Invoke() ?? true;

        public static bool HasUsable(this IReadOnlyList<PlayerMenuItem> items)
        {
            for (var i = 0; i < items.Count; i++)
            {
                if (items[i].IsUsable())
                {
                    return true;
                }
            }

            return false;
        }

        public static int FirstUsableIndex(this IReadOnlyList<PlayerMenuItem> items)
        {
            for (var i = 0; i < items.Count; i++)
            {
                if (items[i].IsUsable())
                {
                    return i;
                }
            }

            return 0;
        }

        public static int? NextUsableIndex(this IReadOnlyList<PlayerMenuItem> items, int startIndex, int direction)
        {
            var count = items.Count;
            if (count == 0)
            {
                return null;
            }

            var index = startIndex;
            for (var i = 0; i < count; i++)
            {
                index = (index + direction + count) % count;
                if (items[index].IsUsable())
                {
                    return index;
                }
            }

            return null;
        }
    }

    /// <summary>
    /// Shared RB3/RB3DX overshell menu builder used by both highway <c>TrackPlayer</c>
    /// and docked <c>VocalsPlayer</c> so Local (Paused or Live) and Online (Host or Guest)
    /// root items, Options, System Settings, and 2-step confirmation sub-menus stay 100% consistent.
    /// </summary>
    internal static class GameplayOvershellMenuBuilder
    {
        public static IReadOnlyList<PlayerMenuItem> BuildRootMenu(
            GameManager gameManager,
            YargPlayer player,
            bool canChangeDifficulty,
            bool canDropOutLocal,
            Action closeMenu,
            Action pauseSongLocal,
            Action showDifficulties,
            Action<IReadOnlyList<PlayerMenuItem>, Func<string>> pushSubMenu,
            Action popSubMenu,
            Func<Action, IReadOnlyList<PlayerMenuItem>> buildInstrumentOptions,
            Action dropOutLocal,
            Action leaveOnlineBand)
        {
            bool isOnline = YARG.Online.OnlineSessionManager.IsOnline;
            bool isOnlineHost = YARG.Online.OnlineSessionManager.IsHost;
            bool isOnlineClient = YARG.Online.OnlineSessionManager.IsClient;
            bool pauseOnOpen = SettingsManager.Settings?.PauseOnMenuOpen?.Value ?? true;
            bool isReplay = gameManager.IsReplay;

            var actionIds = GameplayOvershellRules.GetRootActionIds(
                isOnline: isOnline,
                isOnlineHost: isOnlineHost,
                isOnlineClient: isOnlineClient,
                pauseOnMenuOpenSetting: pauseOnOpen,
                isReplay: isReplay,
                canChangeDifficulty: canChangeDifficulty,
                canDropOutLocal: canDropOutLocal);

            var items = new List<PlayerMenuItem>(actionIds.Count);
            bool needsBandConfirm = GameplayOvershellRules.RequiresBandActionConfirm(isOnline, isOnlineHost);

            for (int i = 0; i < actionIds.Count; i++)
            {
                switch (actionIds[i])
                {
                    case "resume":
                        items.Add(new PlayerMenuItem(
                            label: "Resume",
                            onConfirm: closeMenu));
                        break;

                    case "pause_song":
                        items.Add(new PlayerMenuItem(
                            label: GameplayOvershellRules.ResolvePauseActionLabel(isOnlineClient),
                            onConfirm: pauseSongLocal));
                        break;

                    case "restart":
                    {
                        string restartLabel = GameplayOvershellRules.ResolveRestartLabel(isOnline, isOnlineHost);
                        if (needsBandConfirm)
                        {
                            items.Add(new PlayerMenuItem(
                                label: restartLabel,
                                onConfirm: () => pushSubMenu(
                                    BuildConfirmSubMenu(
                                        confirmLabel: "Confirm Restart Band",
                                        onConfirm: () => gameManager.RequestRestartFromOvershell(),
                                        onCancel: popSubMenu),
                                    () => "Confirm"),
                                opensSubMenu: true));
                        }
                        else
                        {
                            items.Add(new PlayerMenuItem(
                                label: restartLabel,
                                onConfirm: () => gameManager.RequestRestartFromOvershell()));
                        }
                        break;
                    }

                    case "change_difficulty":
                        items.Add(new PlayerMenuItem(
                            label: "Change Difficulty",
                            onConfirm: showDifficulties,
                            opensSubMenu: true));
                        break;

                    case "options":
                        items.Add(new PlayerMenuItem(
                            label: "Options",
                            onConfirm: () => pushSubMenu(
                                BuildOptionsSubMenu(
                                    gameManager,
                                    player,
                                    pushSubMenu,
                                    popSubMenu,
                                    buildInstrumentOptions),
                                () => "Options"),
                            opensSubMenu: true));
                        break;

                    case "exit_library":
                    {
                        string exitLabel = GameplayOvershellRules.ResolveExitToLibraryLabel(isOnline, isOnlineHost);
                        if (needsBandConfirm)
                        {
                            items.Add(new PlayerMenuItem(
                                label: exitLabel,
                                onConfirm: () => pushSubMenu(
                                    BuildConfirmSubMenu(
                                        confirmLabel: "Confirm Return to Lobby",
                                        onConfirm: () => gameManager.RequestQuitToMenuFromOvershell(),
                                        onCancel: popSubMenu),
                                    () => "Confirm"),
                                opensSubMenu: true));
                        }
                        else
                        {
                            items.Add(new PlayerMenuItem(
                                label: exitLabel,
                                onConfirm: () => gameManager.RequestQuitToMenuFromOvershell()));
                        }
                        break;
                    }

                    case "drop_or_leave":
                    {
                        string dropLabel = GameplayOvershellRules.ResolveDropOutOrLeaveLabel(
                            canDropOutLocal,
                            isOnlineClient);
                        if (!string.IsNullOrEmpty(dropLabel))
                        {
                            items.Add(new PlayerMenuItem(
                                label: dropLabel,
                                onConfirm: isOnlineClient ? leaveOnlineBand : dropOutLocal));
                        }
                        break;
                    }
                }
            }

            return items;
        }

        private static IReadOnlyList<PlayerMenuItem> BuildConfirmSubMenu(
            string confirmLabel,
            Action onConfirm,
            Action onCancel)
        {
            return new List<PlayerMenuItem>(2)
            {
                new(label: confirmLabel, onConfirm: onConfirm),
                new(label: "Cancel", onConfirm: onCancel),
            };
        }

        private static IReadOnlyList<PlayerMenuItem> BuildOptionsSubMenu(
            GameManager gameManager,
            YargPlayer player,
            Action<IReadOnlyList<PlayerMenuItem>, Func<string>> pushSubMenu,
            Action popSubMenu,
            Func<Action, IReadOnlyList<PlayerMenuItem>> buildInstrumentOptions)
        {
            bool isOnline = YARG.Online.OnlineSessionManager.IsOnline;
            bool isReplay = gameManager.IsReplay;
            bool isPractice = gameManager.IsPractice;
            string instLabel = GameplayOvershellRules.ResolveInstrumentOptionsLabel(
                player.Profile.GameMode,
                player.Profile.CurrentInstrument);

            var items = new List<PlayerMenuItem>(4);

            // 1. No-Fail (RB3 classic crowd meter toggle; locked cleanly during Wagers or Online Co-Op)
            items.Add(new PlayerMenuItem(
                label: "No-Fail",
                onConfirm: () => StepNoFailLive(gameManager, 1),
                isEnabled: () => GameplayOvershellRules.CanToggleNoFailInOvershell(
                    isOnline,
                    isReplay,
                    isPractice,
                    TourSessionManager.IsActiveGigForcingFail),
                onStep: delta => StepNoFailLive(gameManager, delta),
                labelGetter: () => FormatLiveNoFailLabel(isOnline)));

            // 2. [Instrument] Options
            items.Add(new PlayerMenuItem(
                label: instLabel,
                onConfirm: () => pushSubMenu(
                    buildInstrumentOptions(popSubMenu),
                    () => instLabel),
                opensSubMenu: true));

            // 3. System Settings (Audio/Video calibration, Song Offset, Master Volume, Pause toggle, Studio bridge)
            items.Add(new PlayerMenuItem(
                label: "System Settings",
                onConfirm: () => pushSubMenu(
                    BuildSystemSettingsSubMenu(gameManager, popSubMenu),
                    () => "System"),
                opensSubMenu: true));

            // 4. Back
            items.Add(new PlayerMenuItem(
                label: "Back",
                onConfirm: popSubMenu));

            return items;
        }

        private static IReadOnlyList<PlayerMenuItem> BuildSystemSettingsSubMenu(
            GameManager gameManager,
            Action popSubMenu)
        {
            bool isOnline = YARG.Online.OnlineSessionManager.IsOnline;
            var items = new List<PlayerMenuItem>(7)
            {
                new(
                    label: "Audio Offset",
                    onConfirm: () => StepAudioCalibration(gameManager, 1),
                    onStep: delta => StepAudioCalibration(gameManager, delta),
                    labelGetter: () => $"Audio Offset: {GameplayOvershellRules.FormatOffsetMs(SettingsManager.Settings?.AudioCalibration?.Value ?? 0)}"),
                new(
                    label: "Video Offset",
                    onConfirm: () => StepVideoCalibration(gameManager, 1),
                    onStep: delta => StepVideoCalibration(gameManager, delta),
                    labelGetter: () => $"Video Offset: {GameplayOvershellRules.FormatOffsetMs(SettingsManager.Settings?.VideoCalibration?.Value ?? 0)}"),
                new(
                    label: "Song Offset",
                    onConfirm: () => StepSongOffset(gameManager, 1),
                    isEnabled: () => gameManager.SongOffsetOverride != null,
                    onStep: delta => StepSongOffset(gameManager, delta),
                    labelGetter: () => $"Song Offset: {GameplayOvershellRules.FormatOffsetMs(gameManager.SongOffsetOverride?.Value ?? 0)}"),
                new(
                    label: "Master Volume",
                    onConfirm: () => StepMasterVolume(1),
                    onStep: StepMasterVolume,
                    labelGetter: () => $"Master Volume: {GameplayOvershellRules.FormatPercent(SettingsManager.Settings?.MasterMusicVolume?.Value ?? 0.75f)}"),
            };

            if (isOnline)
            {
                items.Add(new PlayerMenuItem(
                    label: "Bandmate Audio",
                    onConfirm: () => StepOnlineLiveAudioMode(gameManager, 1),
                    onStep: delta => StepOnlineLiveAudioMode(gameManager, delta),
                    labelGetter: () => $"Bandmate Audio: {FormatOnlineLiveAudioMode()}"));
            }
            else
            {
                items.Add(new PlayerMenuItem(
                    label: "Pause on Menu",
                    onConfirm: () => TogglePauseOnMenuOpen(gameManager),
                    onStep: _ => TogglePauseOnMenuOpen(gameManager),
                    labelGetter: () => $"Pause on Open: {((SettingsManager.Settings?.PauseOnMenuOpen?.Value ?? true) ? "On" : "Off")}"));

                if (GameplayOvershellRules.CanEscalateToStudioPause(isOnline: false, gameManager.IsReplay))
                {
                    items.Add(new PlayerMenuItem(
                        label: "Studio Key Shift & Mix...",
                        onConfirm: () => gameManager.EscalateOvershellToStudioPause()));
                }
            }

            items.Add(new PlayerMenuItem(
                label: "Back",
                onConfirm: popSubMenu));

            return items;
        }

        public static PlayerMenuItem BuildIsolatedStemVolumeItem(
            GameManager gameManager,
            SongStem stem,
            string title)
        {
            return new PlayerMenuItem(
                label: title,
                onConfirm: () => StepStemVolume(gameManager, stem, 1),
                isEnabled: () => gameManager.HasIsolatedStem(stem),
                onStep: delta => StepStemVolume(gameManager, stem, delta),
                labelGetter: () =>
                {
                    if (!gameManager.HasIsolatedStem(stem))
                    {
                        return $"{title}: In Mix";
                    }

                    float vol = GetStemVolumeSetting(stem);
                    return $"{title}: {GameplayOvershellRules.FormatPercent(vol)}";
                });
        }

        public static void StepNoFailLive(GameManager gameManager, int delta)
        {
            if (SettingsManager.Settings == null)
            {
                return;
            }

            bool isOnline = YARG.Online.OnlineSessionManager.IsOnline;
            if (!GameplayOvershellRules.CanToggleNoFailInOvershell(
                isOnline,
                gameManager.IsReplay,
                gameManager.IsPractice,
                TourSessionManager.IsActiveGigForcingFail))
            {
                return;
            }

            int cur = (int) SettingsManager.Settings.NoFail.Value;
            int next = GameplayOvershellRules.StepNoFailMode(cur, delta);
            SettingsManager.Settings.NoFail.Value = (NoFailMode) next;
            SettingsManager.SaveSettings();
        }

        public static string FormatLiveNoFailLabel(bool isOnline)
        {
            int mode = isOnline && YARG.Online.OnlineSessionManager.ActiveRunCommand != null
                ? YARG.Online.OnlineSessionManager.ActiveRunCommand.NoFailMode
                : (int) (SettingsManager.Settings?.NoFail?.Value ?? NoFailMode.Off);

            return GameplayOvershellRules.FormatNoFailLabel(
                mode,
                lockedByTour: TourSessionManager.IsActiveGigForcingFail,
                lockedByOnline: isOnline);
        }

        public static void StepAudioCalibration(GameManager gameManager, int delta)
        {
            if (SettingsManager.Settings == null || delta == 0)
            {
                return;
            }

            int next = GameplayOvershellRules.StepCalibrationMs(SettingsManager.Settings.AudioCalibration.Value, delta);
            SettingsManager.Settings.AudioCalibration.Value = next;
            gameManager.UpdateCalibration();
            SettingsManager.SaveSettings();
        }

        public static void StepVideoCalibration(GameManager gameManager, int delta)
        {
            if (SettingsManager.Settings == null || delta == 0)
            {
                return;
            }

            int next = GameplayOvershellRules.StepCalibrationMs(SettingsManager.Settings.VideoCalibration.Value, delta);
            SettingsManager.Settings.VideoCalibration.Value = next;
            gameManager.UpdateCalibration();
            SettingsManager.SaveSettings();
        }

        private static void StepSongOffset(GameManager gameManager, int delta)
        {
            if (gameManager.SongOffsetOverride == null || delta == 0)
            {
                return;
            }

            int next = GameplayOvershellRules.StepCalibrationMs(gameManager.SongOffsetOverride.Value, delta);
            gameManager.SongOffsetOverride.Value = next;
        }

        private static void StepMasterVolume(int delta)
        {
            if (SettingsManager.Settings == null || delta == 0)
            {
                return;
            }

            float next = GameplayOvershellRules.StepVolume(SettingsManager.Settings.MasterMusicVolume.Value, delta);
            SettingsManager.Settings.MasterMusicVolume.Value = next;
            GlobalAudioHandler.SetMasterVolume(next);
            SettingsManager.SaveSettings();
        }

        private static void TogglePauseOnMenuOpen(GameManager gameManager)
        {
            if (SettingsManager.Settings == null)
            {
                return;
            }

            bool next = !SettingsManager.Settings.PauseOnMenuOpen.Value;
            SettingsManager.Settings.PauseOnMenuOpen.Value = next;
            SettingsManager.SaveSettings();

            if (next)
            {
                gameManager.PauseForTrackOvershell();
            }
        }

        private static void StepOnlineLiveAudioMode(GameManager gameManager, int delta)
        {
            if (SettingsManager.Settings == null || delta == 0)
            {
                return;
            }

            var cur = SettingsManager.Settings.OnlineLiveAudioListenDefault.Value;
            int idx = cur switch
            {
                LiveAudioListenMode.Mix50   => 1,
                LiveAudioListenMode.Live100 => 2,
                _                           => 0,
            };
            int nextIdx = (idx + (delta < 0 ? -1 : 1) + 3) % 3;
            var next = nextIdx switch
            {
                1 => LiveAudioListenMode.Mix50,
                2 => LiveAudioListenMode.Live100,
                _ => LiveAudioListenMode.Off,
            };

            SettingsManager.Settings.OnlineLiveAudioListenDefault.Value = next;
            SettingsManager.SaveSettings();
            gameManager.OnlineCoordinator?.ApplyLiveAudioListenModeToAllRemoteSeats(next);
        }

        private static string FormatOnlineLiveAudioMode()
        {
            var cur = SettingsManager.Settings?.OnlineLiveAudioListenDefault?.Value ?? LiveAudioListenMode.Off;
            return cur switch
            {
                LiveAudioListenMode.Mix50   => "Mix 50%",
                LiveAudioListenMode.Live100 => "Live 100%",
                _                           => "Stems Only",
            };
        }

        public static float GetStemVolumeSetting(SongStem stem)
        {
            var s = SettingsManager.Settings;
            if (s == null)
            {
                return 1f;
            }

            return stem switch
            {
                SongStem.Guitar => s.GuitarVolume.Value,
                SongStem.Rhythm => s.RhythmVolume.Value,
                SongStem.Bass   => s.BassVolume.Value,
                SongStem.Keys   => s.KeysVolume.Value,
                SongStem.Vocals => s.VocalsVolume.Value,
                _               => s.SongVolume.Value,
            };
        }

        public static void StepStemVolume(GameManager gameManager, SongStem stem, int delta)
        {
            if (SettingsManager.Settings == null || delta == 0 || !gameManager.HasIsolatedStem(stem))
            {
                return;
            }

            float cur = GetStemVolumeSetting(stem);
            float next = GameplayOvershellRules.StepVolume(cur, delta);

            switch (stem)
            {
                case SongStem.Guitar:
                    SettingsManager.Settings.GuitarVolume.Value = next;
                    break;
                case SongStem.Rhythm:
                    SettingsManager.Settings.RhythmVolume.Value = next;
                    break;
                case SongStem.Bass:
                    SettingsManager.Settings.BassVolume.Value = next;
                    break;
                case SongStem.Keys:
                    SettingsManager.Settings.KeysVolume.Value = next;
                    break;
                case SongStem.Vocals:
                    SettingsManager.Settings.VocalsVolume.Value = next;
                    break;
                default:
                    SettingsManager.Settings.SongVolume.Value = next;
                    break;
            }

            GlobalAudioHandler.SetVolumeSetting(stem, next);
            SettingsManager.SaveSettings();
        }
    }
}
