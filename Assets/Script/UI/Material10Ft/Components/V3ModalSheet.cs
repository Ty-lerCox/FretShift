#nullable enable
using System;
using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using YARG.Core.Input;
using YARG.Helpers.Extensions;
using YARG.Menu.Navigation;

namespace YARG.UI.Material10Ft
{
    public sealed class V3ModalOption
    {
        public string Label = string.Empty;
        public string? Subtitle;
        public string? IconName;
        public string? BadgeText;
        public bool IsHighlighted;
        public bool IsDanger;
        public bool IsDisabled;
        public bool CloseOnSelect = true;
        public Action? OnSelect;

        public V3ModalOption() { }

        public V3ModalOption(
            string label,
            Action? onSelect = null,
            string? subtitle = null,
            string? iconName = null,
            string? badgeText = null,
            bool isHighlighted = false,
            bool isDanger = false,
            bool isDisabled = false,
            bool closeOnSelect = true)
        {
            Label = label;
            OnSelect = onSelect;
            Subtitle = subtitle;
            IconName = iconName;
            BadgeText = badgeText;
            IsHighlighted = isHighlighted;
            IsDanger = isDanger;
            IsDisabled = isDisabled;
            CloseOnSelect = closeOnSelect;
        }
    }

    /// <summary>
    /// Unified AAA UI v3 GPU-SDF Modal Sheet replacing legacy blue-grey DialogManager popups.
    /// Auto-spawns on its own native 1080p Canvas (SortingOrder = 220) with Stage Noir Warm Obsidian,
    /// Studio Gold accents, Warm Alabaster inverted focus pills, full keyboard/5-Fret/mouse navigation,
    /// and input isolation via NavigationScheme while open.
    /// </summary>
    public sealed class V3ModalSheet : MonoBehaviour, IScrollHandler
    {
        private enum ModalKind
        {
            None = 0,
            List = 1,
            Confirm = 2,
            TextInput = 3,
            Info = 4,
        }

        private const int MODAL_SORTING_ORDER = 220;

        private static V3ModalSheet? _instance;

        private ModalKind _kind = ModalKind.None;
        private RectTransform _root = null!;
        private CanvasGroup _rootGroup = null!;
        private CanvasGroup _scrimGroup = null!;
        private RectTransform _cardHost = null!;
        private RectTransform? _activeCard;
        private CanvasGroup? _activeCardGroup;
        private Sequence? _closeSequence;
        private NavigationScheme? _navScheme;

        private Action? _onCancel;
        private Action? _onConfirm;
        private Action<string>? _onTextSubmit;

        // List state
        private readonly List<V3ModalOption> _options = new();
        private readonly List<(SdfRoundedImage Bg, Image? Icon, TextMeshProUGUI Label, TextMeshProUGUI? Sub, SdfRoundedImage? BadgeBg, TextMeshProUGUI? BadgeTxt)> _listRows = new();
        private ScrollRect? _listScroll;
        private int _focusIdx;

        // Confirm state
        private bool _confirmFocusIsAccept = true;
        private SdfRoundedImage? _confirmCancelBg;
        private TextMeshProUGUI? _confirmCancelTxt;
        private SdfRoundedImage? _confirmAcceptBg;
        private TextMeshProUGUI? _confirmAcceptTxt;
        private bool _confirmIsDanger;

        // Text input state
        private TMP_InputField? _textInputField;
        private TextMeshProUGUI? _textErrorTxt;

        // Frame-level guard so opening a modal doesn't double-fire on the same keypress
        private int _openedFrame = -1;

        public static bool IsOpen => _instance != null && _instance._kind != ModalKind.None && _instance.gameObject.activeInHierarchy;

        public static event Action? StateChanged;

        private static V3ModalSheet EnsureInstance()
        {
            if (_instance != null)
            {
                return _instance;
            }

            var go = new GameObject("V3ModalSheet_Root", typeof(RectTransform));
            DontDestroyOnLoad(go);
            MaterialLayout.ConfigureOverlayCanvas(go, MODAL_SORTING_ORDER, useV3Native1080p: true);

            _instance = go.AddComponent<V3ModalSheet>();
            _instance.BuildShell();
            return _instance;
        }

        private void BuildShell()
        {
            _root = MaterialLayout.CreateChild(transform, "ModalRoot");
            MaterialLayout.Stretch(_root);
            _rootGroup = _root.gameObject.AddComponent<CanvasGroup>();

            var scrim = MaterialLayout.CreatePanel(
                _root,
                "ModalScrim",
                new Color(10f / 255f, 8f / 255f, 7f / 255f, 0.78f),
                radius: 0,
                raycastTarget: true);
            MaterialLayout.Stretch(scrim);
            _scrimGroup = scrim.gameObject.AddComponent<CanvasGroup>();
            MaterialLayout.MakeInteractive(scrim, Cancel, tactileFeedback: false);

            _cardHost = MaterialLayout.CreateChild(_root, "ModalCardHost");
            MaterialLayout.Stretch(_cardHost);

            gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            RemoveNavScheme();
            if (_instance == this)
            {
                _instance = null;
            }
        }

        // =========================================================================
        // PUBLIC STATIC API
        // =========================================================================

        public static void ShowList(
            string title,
            string? subtitle,
            IReadOnlyList<V3ModalOption> options,
            Action? onCancel = null,
            string? emptyMessage = null)
        {
            var inst = EnsureInstance();
            inst.OpenInternal(ModalKind.List, onCancel);
            inst.RenderListSheet(title, subtitle, options, emptyMessage);
        }

        public static void ShowConfirm(
            string title,
            string body,
            string confirmLabel,
            Action onConfirm,
            string cancelLabel = "Cancel",
            bool isDanger = false,
            Action? onCancel = null)
        {
            var inst = EnsureInstance();
            inst.OpenInternal(ModalKind.Confirm, onCancel);
            inst._onConfirm = onConfirm;
            inst._confirmIsDanger = isDanger;
            inst._confirmFocusIsAccept = !isDanger;
            inst.RenderConfirmSheet(title, body, confirmLabel, cancelLabel, isDanger);
        }

        public static void ShowTextInput(
            string title,
            string? subtitle,
            string placeholder,
            string? initialValue,
            string submitLabel,
            Action<string> onSubmit,
            int maxLength = 32,
            Action? onCancel = null)
        {
            var inst = EnsureInstance();
            inst.OpenInternal(ModalKind.TextInput, onCancel);
            inst._onTextSubmit = onSubmit;
            inst.RenderTextInputSheet(title, subtitle, placeholder, initialValue ?? string.Empty, submitLabel, maxLength);
        }

        public static void ShowInfo(
            string title,
            string body,
            string okLabel = "Got It",
            Action? onClose = null)
        {
            var inst = EnsureInstance();
            inst.OpenInternal(ModalKind.Info, onClose);
            inst._onConfirm = onClose;
            inst.RenderInfoSheet(title, body, okLabel);
        }

        public static void Close()
        {
            if (_instance == null || _instance._kind == ModalKind.None)
            {
                return;
            }
            _instance.CloseInternal(notifyCancel: false);
        }

        private void OpenInternal(ModalKind kind, Action? onCancel)
        {
            _closeSequence?.Kill();
            _closeSequence = null;
            _rootGroup.DOKill();
            _scrimGroup.DOKill();
            _rootGroup.alpha = 1f;
            _rootGroup.interactable = true;
            _rootGroup.blocksRaycasts = true;

            _kind = kind;
            _onCancel = onCancel;
            _onConfirm = null;
            _onTextSubmit = null;
            _options.Clear();
            _listRows.Clear();
            _listScroll = null;
            _textInputField = null;
            _textErrorTxt = null;
            _confirmCancelBg = null;
            _confirmAcceptBg = null;
            _activeCard = null;
            _activeCardGroup = null;
            _openedFrame = Time.frameCount;

            _cardHost.DestroyChildren();
            MaterialLayout.ResetHoverGuardForNewScreen();

            if (!gameObject.activeSelf)
            {
                gameObject.SetActive(true);
            }
            transform.SetAsLastSibling();

            PushNavScheme();
            StateChanged?.Invoke();
        }

        private void CloseInternal(bool notifyCancel)
        {
            if (_kind == ModalKind.None)
            {
                return;
            }

            var cancelCb = notifyCancel ? _onCancel : null;
            _kind = ModalKind.None;
            _onCancel = null;
            _onConfirm = null;
            _onTextSubmit = null;
            _options.Clear();
            _listRows.Clear();
            _listScroll = null;
            _textInputField = null;
            _textErrorTxt = null;

            // Block double-clicks and restore parent navigation immediately
            _rootGroup.interactable = false;
            _rootGroup.blocksRaycasts = false;
            RemoveNavScheme();
            StateChanged?.Invoke();

            _closeSequence?.Kill();
            _closeSequence = null;

            if (MaterialMotion.ReducedMotion || !gameObject.activeInHierarchy)
            {
                _activeCard = null;
                _activeCardGroup = null;
                _cardHost.DestroyChildren();
                gameObject.SetActive(false);
                cancelCb?.Invoke();
                return;
            }

            var closingCard = _activeCard;
            _activeCard = null;
            _activeCardGroup = null;

            _closeSequence = DOTween.Sequence();
            _closeSequence.Join(_rootGroup.DOFade(0f, MaterialMotion.ModalOutSeconds).SetEase(Ease.OutQuad));
            if (closingCard != null)
            {
                closingCard.DOKill();
                _closeSequence.Join(closingCard.DOScale(0.96f, MaterialMotion.ModalOutSeconds).SetEase(Ease.OutQuad));
            }
            _closeSequence
                .SetUpdate(true)
                .SetLink(gameObject)
                .OnComplete(() =>
                {
                    _closeSequence = null;
                    if (_kind == ModalKind.None)
                    {
                        _cardHost.DestroyChildren();
                        _rootGroup.alpha = 1f;
                        gameObject.SetActive(false);
                    }
                });

            cancelCb?.Invoke();
        }

        private void Cancel()
        {
            if (_kind == ModalKind.None) return;
            CloseInternal(notifyCancel: true);
        }

        private void PushNavScheme()
        {
            RemoveNavScheme();
            if (Navigator.Instance == null)
            {
                return;
            }

            _navScheme = new NavigationScheme(new List<NavigationScheme.Entry>
            {
                new(MenuAction.Green, "Menu.Common.Confirm", OnConfirmInput),
                new(MenuAction.Red, "Menu.Common.Back", Cancel),
                new(MenuAction.Up, "Menu.Common.Up", _ => OnVerticalInput(-1)),
                new(MenuAction.Down, "Menu.Common.Down", _ => OnVerticalInput(1)),
                new(MenuAction.Left, "Menu.Common.Left", _ => OnHorizontalInput(-1)),
                new(MenuAction.Right, "Menu.Common.Right", _ => OnHorizontalInput(1)),
            }, allowsMusicPlayer: true, suppressHelpBar: true);

            Navigator.Instance.PushSchemeImmediate(_navScheme);
        }

        private void RemoveNavScheme()
        {
            if (_navScheme != null && Navigator.Instance != null)
            {
                Navigator.Instance.RemoveScheme(_navScheme);
                _navScheme = null;
            }
        }

        // =========================================================================
        // RENDERERS
        // =========================================================================

        private RectTransform CreateCenteredCard(float width, float maxHeight, float minHeight = 0f, bool autoHeight = false)
        {
            var card = MaterialLayout.CreateSdfSurface(
                _cardHost,
                "ModalCard",
                MaterialTokens.SurfaceContainerLow,
                radius: 32f,
                borderColor: MaterialTokens.WithAlpha(MaterialTokens.OutlineVariant, 0.72f),
                borderThickness: 1f,
                shadowSoftness: 28f,
                shadowOffsetY: -10f,
                shadowAlpha: 0.56f,
                raycastTarget: true).rectTransform;
            card.anchorMin = new Vector2(0.5f, 0.5f);
            card.anchorMax = new Vector2(0.5f, 0.5f);
            card.pivot = new Vector2(0.5f, 0.5f);
            card.anchoredPosition = Vector2.zero;
            card.sizeDelta = new Vector2(width, autoHeight ? Mathf.Max(minHeight, 220f) : maxHeight);

            MaterialLayout.AddVLayout(card, spacing: 16f, padding: new RectOffset(30, 30, 26, 26), align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            if (autoHeight)
            {
                var csf = card.gameObject.AddComponent<ContentSizeFitter>();
                csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
                csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            }

            _activeCard = card;
            _activeCardGroup = card.gameObject.AddComponent<CanvasGroup>();
            MaterialMotion.PlayModalEntrance(_scrimGroup, _activeCard, _activeCardGroup);

            return card;
        }

        private void MountModalHeader(RectTransform card, string title, string? subtitle, bool showClosePill)
        {
            var head = MaterialLayout.CreateChild(card, "ModalHeader");
            MaterialLayout.SetLayout(head, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(head, spacing: 14f, align: TextAnchor.MiddleLeft);

            var col = MaterialLayout.CreateChild(head, "TitleCol");
            MaterialLayout.SetLayout(col, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(col, spacing: 4f, expandWidth: true, expandHeight: false);

            var t = MaterialLayout.CreateDisplayText(col, title, 28f, MaterialTokens.OnSurface, FontWeight.Heavy);
            MaterialLayout.SetLayout(t, height: MaterialLayout.SafeLineHeight(28f), flexW: 1f, flexH: 0f);

            if (!string.IsNullOrWhiteSpace(subtitle))
            {
                var st = MaterialLayout.CreateText(col, subtitle!, 14f, MaterialTokens.OnSurfaceVariant, FontWeight.Medium, wrap: true);
                MaterialLayout.SetLayout(st, flexW: 1f, flexH: 0f, minH: 20f);
            }

            if (showClosePill)
            {
                var closePill = MaterialLayout.CreateSdfPill(
                    head,
                    "ClosePill",
                    MaterialTokens.SurfaceContainerHigh,
                    borderColor: MaterialTokens.WithAlpha(MaterialTokens.OutlineVariant, 0.55f),
                    borderThickness: 1f,
                    raycastTarget: true).rectTransform;
                MaterialLayout.SetLayout(closePill, height: 36f, flexW: 0f, flexH: 0f);
                MaterialLayout.AddHLayout(closePill, spacing: 6f, padding: new RectOffset(14, 14, 0, 0), align: TextAnchor.MiddleCenter);
                MaterialLayout.CreateFretPromptBadge(closePill, FretPromptKind.Red, 18f);
                MaterialLayout.SetLayout(MaterialLayout.CreateText(closePill, "Esc", 13f, MaterialTokens.OnSurface, FontWeight.Bold, allowOverflow: true), height: 18f);
                MaterialLayout.MakeInteractive(closePill, Cancel);
            }
        }

        private void RenderListSheet(string title, string? subtitle, IReadOnlyList<V3ModalOption> options, string? emptyMessage)
        {
            // Dynamic height clamped nicely between 280 and 760 so short pickers stay snug
            float estRowsHeight = options.Count == 0 ? 96f : options.Count * 76f;
            float cardHeight = Mathf.Clamp(164f + estRowsHeight, 290f, 760f);
            var card = CreateCenteredCard(width: 720f, maxHeight: cardHeight);

            MountModalHeader(card, title, subtitle, showClosePill: true);

            _options.AddRange(options);
            _focusIdx = 0;
            for (int i = 0; i < _options.Count; i++)
            {
                if (!_options[i].IsDisabled && _options[i].IsHighlighted)
                {
                    _focusIdx = i;
                    break;
                }
            }
            if (_options.Count > 0 && _options[_focusIdx].IsDisabled)
            {
                int firstEnabled = _options.FindIndex(o => !o.IsDisabled);
                if (firstEnabled >= 0) _focusIdx = firstEnabled;
            }

            _listScroll = MaterialLayout.CreateVerticalScrollView(card, "ModalOptionsScroll", spacing: 10f, padding: new RectOffset(2, 10, 4, 8));
            MaterialLayout.SetLayout(_listScroll.GetComponent<RectTransform>(), flexW: 1f, flexH: 1f, minH: 100f);
            var listHost = _listScroll.content;

            if (_options.Count == 0)
            {
                var emptyBox = MaterialLayout.CreateSdfSurface(listHost, "EmptyOptions", MaterialTokens.SurfaceContainer, radius: 22f).rectTransform;
                MaterialLayout.SetLayout(emptyBox, height: 84f, flexW: 1f, flexH: 0f);
                MaterialLayout.AddHLayout(emptyBox, padding: new RectOffset(22, 22, 0, 0), align: TextAnchor.MiddleCenter);
                MaterialLayout.SetLayout(
                    MaterialLayout.CreateText(emptyBox, emptyMessage ?? "No options available.", 15f, MaterialTokens.OnSurfaceVariant, FontWeight.Medium, TextAlignmentOptions.Center, wrap: true),
                    flexW: 1f, flexH: 0f, height: 24f);
                return;
            }

            for (int i = 0; i < _options.Count; i++)
            {
                var opt = _options[i];
                bool hasSub = !string.IsNullOrWhiteSpace(opt.Subtitle);
                var rowBg = MaterialLayout.CreateSdfSurface(
                    listHost,
                    $"ModalOpt_{i}",
                    MaterialTokens.SurfaceContainer,
                    radius: 22f,
                    raycastTarget: !opt.IsDisabled);
                var rowRt = rowBg.rectTransform;
                MaterialLayout.SetLayout(rowRt, height: hasSub ? 72f : 58f, flexW: 1f, flexH: 0f);
                MaterialLayout.AddHLayout(rowRt, spacing: 14f, padding: new RectOffset(20, 18, 0, 0), align: TextAnchor.MiddleLeft);

                if (opt.IsDisabled)
                {
                    rowRt.gameObject.AddComponent<CanvasGroup>().alpha = 0.55f;
                }

                Image? icon = null;
                if (!string.IsNullOrWhiteSpace(opt.IconName))
                {
                    icon = MaterialLayout.CreateIcon(rowRt, opt.IconName!, 21f, MaterialTokens.OnSurfaceVariant);
                }

                var textCol = MaterialLayout.CreateChild(rowRt, "TextCol");
                MaterialLayout.SetLayout(textCol, flexW: 1f, flexH: 0f, minW: 0f);
                MaterialLayout.AddVLayout(textCol, spacing: 2f, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: false);

                var lbl = MaterialLayout.CreateText(textCol, opt.Label, 17f, MaterialTokens.OnSurface, FontWeight.Bold);
                MaterialLayout.SetLayout(lbl, height: 22f, flexW: 1f, flexH: 0f);

                TextMeshProUGUI? subTxt = null;
                if (hasSub)
                {
                    subTxt = MaterialLayout.CreateText(textCol, opt.Subtitle!, 13f, MaterialTokens.OnSurfaceVariant, FontWeight.Medium);
                    MaterialLayout.SetLayout(subTxt, height: 18f, flexW: 1f, flexH: 0f);
                }

                SdfRoundedImage? badgeBg = null;
                TextMeshProUGUI? badgeTxt = null;
                if (!string.IsNullOrWhiteSpace(opt.BadgeText))
                {
                    badgeBg = MaterialLayout.CreateSdfPill(rowRt, "OptBadge", MaterialTokens.SurfaceContainerHigh);
                    MaterialLayout.SetLayout(badgeBg, height: 28f, flexW: 0f, flexH: 0f);
                    MaterialLayout.AddHLayout(badgeBg.rectTransform, padding: new RectOffset(13, 13, 0, 0), align: TextAnchor.MiddleCenter);
                    badgeTxt = MaterialLayout.CreateText(badgeBg.rectTransform, opt.BadgeText!, 12.5f, MaterialTokens.OnSurfaceVariant, FontWeight.Bold, allowOverflow: true);
                    MaterialLayout.SetLayout(badgeTxt, height: 18f);
                }

                _listRows.Add((rowBg, icon, lbl, subTxt, badgeBg, badgeTxt));

                if (!opt.IsDisabled)
                {
                    int capturedIdx = i;
                    MaterialLayout.MakeInteractive(
                        rowRt,
                        onClick: () =>
                        {
                            _focusIdx = capturedIdx;
                            InvokeOptionAt(capturedIdx);
                        },
                        onHover: () =>
                        {
                            if (_focusIdx != capturedIdx)
                            {
                                _focusIdx = capturedIdx;
                                ApplyListFocusVisuals(animate: true);
                            }
                        });
                }
            }

            ApplyListFocusVisuals(animate: false);
            if (_listScroll != null && _focusIdx >= 0 && _focusIdx < _listRows.Count)
            {
                MaterialLayout.ScrollIntoView(_listScroll, _listRows[_focusIdx].Bg.rectTransform, instant: true);
            }
        }

        private void ApplyListFocusVisuals(bool animate = false)
        {
            float dur = animate ? MaterialMotion.FocusTransitionSeconds : 0f;
            for (int i = 0; i < _listRows.Count; i++)
            {
                var opt = _options[i];
                var (bg, icon, lbl, sub, badgeBg, badgeTxt) = _listRows[i];
                bool focused = !opt.IsDisabled && i == _focusIdx;

                if (focused)
                {
                    MaterialMotion.TweenSdfColor(bg, MaterialTokens.FocusSurface, dur);
                    bg.SetBorder(0f, Color.clear);
                    bg.SetElevationShadow(10f, -4f, 0.24f, goldGlow: false);
                    MaterialMotion.TweenGraphicColor(lbl, opt.IsDanger ? MaterialTokens.Hex("#9D2016") : MaterialTokens.OnFocusSurface, dur);
                    lbl.fontWeight = FontWeight.Heavy;
                    if (sub != null) MaterialMotion.TweenGraphicColor(sub, MaterialTokens.OnFocusSubtext, dur);
                    if (icon != null) MaterialMotion.TweenGraphicColor(icon, opt.IsDanger ? MaterialTokens.Hex("#9D2016") : MaterialTokens.OnPrimary, dur);
                    if (badgeBg != null && badgeTxt != null)
                    {
                        MaterialMotion.TweenSdfColor(badgeBg, opt.IsHighlighted ? MaterialTokens.Primary : MaterialTokens.WithAlpha(MaterialTokens.OnFocusSurface, 0.12f), dur);
                        MaterialMotion.TweenGraphicColor(badgeTxt, opt.IsHighlighted ? MaterialTokens.OnPrimary : MaterialTokens.OnFocusSurface, dur);
                    }
                }
                else
                {
                    Color targetBg = opt.IsHighlighted
                        ? MaterialTokens.PrimaryContainer
                        : opt.IsDanger
                            ? MaterialTokens.WithAlpha(MaterialTokens.ErrorWarmCrimson, 0.14f)
                            : MaterialTokens.SurfaceContainer;
                    MaterialMotion.TweenSdfColor(bg, targetBg, dur);
                    bg.SetBorder(
                        opt.IsHighlighted ? 1f : opt.IsDanger ? 1f : 0f,
                        opt.IsHighlighted ? MaterialTokens.PrimarySubtleRing : opt.IsDanger ? MaterialTokens.WithAlpha(MaterialTokens.ErrorWarmCrimson, 0.42f) : Color.clear);
                    bg.ClearShadow();
                    MaterialMotion.TweenGraphicColor(lbl, opt.IsDanger ? MaterialTokens.ErrorWarmCrimson : MaterialTokens.OnSurface, dur);
                    lbl.fontWeight = opt.IsHighlighted ? FontWeight.Heavy : FontWeight.Bold;
                    if (sub != null) MaterialMotion.TweenGraphicColor(sub, opt.IsHighlighted ? MaterialTokens.OnPrimaryContainer : MaterialTokens.OnSurfaceVariant, dur);
                    if (icon != null) MaterialMotion.TweenGraphicColor(icon, opt.IsDanger ? MaterialTokens.ErrorWarmCrimson : opt.IsHighlighted ? MaterialTokens.Primary : MaterialTokens.OnSurfaceVariant, dur);
                    if (badgeBg != null && badgeTxt != null)
                    {
                        MaterialMotion.TweenSdfColor(badgeBg, opt.IsHighlighted ? MaterialTokens.TertiaryContainer : MaterialTokens.SurfaceContainerHigh, dur);
                        MaterialMotion.TweenGraphicColor(badgeTxt, opt.IsHighlighted ? MaterialTokens.StageSage : MaterialTokens.OnSurfaceVariant, dur);
                    }
                }
            }
        }

        private void RenderConfirmSheet(string title, string body, string confirmLabel, string cancelLabel, bool isDanger)
        {
            var card = CreateCenteredCard(width: 620f, maxHeight: 360f, minHeight: 240f, autoHeight: true);
            MountModalHeader(card, title, null, showClosePill: true);

            var bodyTxt = MaterialLayout.CreateText(card, body, 15.5f, MaterialTokens.OnSurfaceVariant, FontWeight.Medium, wrap: true);
            MaterialLayout.SetLayout(bodyTxt, flexW: 1f, flexH: 0f, minH: 28f);

            var btnRow = MaterialLayout.CreateChild(card, "ConfirmBtnRow");
            MaterialLayout.SetLayout(btnRow, height: 52f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(btnRow, spacing: 14f, align: TextAnchor.MiddleRight, expandWidth: false, expandHeight: false);

            _confirmCancelBg = MaterialLayout.CreateSdfPill(btnRow, "CancelBtn", MaterialTokens.SurfaceContainerHigh, raycastTarget: true);
            MaterialLayout.SetLayout(_confirmCancelBg, height: 50f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(_confirmCancelBg.rectTransform, padding: new RectOffset(26, 26, 0, 0), align: TextAnchor.MiddleCenter);
            _confirmCancelTxt = MaterialLayout.CreateDisplayText(_confirmCancelBg.rectTransform, cancelLabel, 16f, MaterialTokens.OnSurface, FontWeight.Bold, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.SetLayout(_confirmCancelTxt, height: 22f);
            MaterialLayout.MakeInteractive(_confirmCancelBg.rectTransform, Cancel, onHover: () =>
            {
                _confirmFocusIsAccept = false;
                ApplyConfirmFocusVisuals();
            });

            _confirmAcceptBg = MaterialLayout.CreateSdfPill(btnRow, "AcceptBtn", isDanger ? MaterialTokens.ErrorWarmCrimson : MaterialTokens.Primary, raycastTarget: true);
            MaterialLayout.SetLayout(_confirmAcceptBg, height: 50f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(_confirmAcceptBg.rectTransform, padding: new RectOffset(28, 28, 0, 0), align: TextAnchor.MiddleCenter);
            _confirmAcceptTxt = MaterialLayout.CreateDisplayText(_confirmAcceptBg.rectTransform, confirmLabel, 16f, isDanger ? Color.white : MaterialTokens.OnPrimary, FontWeight.Heavy, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.SetLayout(_confirmAcceptTxt, height: 22f);
            MaterialLayout.MakeInteractive(_confirmAcceptBg.rectTransform, TriggerConfirmAccept, onHover: () =>
            {
                _confirmFocusIsAccept = true;
                ApplyConfirmFocusVisuals();
            });

            ApplyConfirmFocusVisuals();
        }

        private void ApplyConfirmFocusVisuals()
        {
            if (_confirmCancelBg == null || _confirmCancelTxt == null || _confirmAcceptBg == null || _confirmAcceptTxt == null)
            {
                return;
            }

            if (_confirmFocusIsAccept)
            {
                _confirmCancelBg.ClearGradient();
                _confirmCancelBg.color = MaterialTokens.SurfaceContainerHigh;
                _confirmCancelBg.SetBorder(0f, Color.clear);
                _confirmCancelBg.ClearShadow();
                _confirmCancelTxt.color = MaterialTokens.OnSurface;

                if (_confirmIsDanger)
                {
                    _confirmAcceptBg.ClearGradient();
                    _confirmAcceptBg.color = MaterialTokens.ErrorWarmCrimson;
                    _confirmAcceptTxt.color = Color.white;
                }
                else
                {
                    _confirmAcceptBg.SetGradient(MaterialTokens.Primary, MaterialTokens.PrimaryGradientEnd, horizontal: false);
                    _confirmAcceptTxt.color = MaterialTokens.OnPrimary;
                }
                _confirmAcceptBg.SetBorder(1.5f, MaterialTokens.WithAlpha(Color.white, 0.30f));
                _confirmAcceptBg.SetElevationShadow(10f, -4f, 0.24f, goldGlow: false);
            }
            else
            {
                _confirmCancelBg.ClearGradient();
                _confirmCancelBg.color = MaterialTokens.FocusSurface;
                _confirmCancelBg.SetBorder(0f, Color.clear);
                _confirmCancelBg.SetElevationShadow(10f, -4f, 0.24f, goldGlow: false);
                _confirmCancelTxt.color = MaterialTokens.OnFocusSurface;

                _confirmAcceptBg.ClearGradient();
                _confirmAcceptBg.color = _confirmIsDanger
                    ? MaterialTokens.WithAlpha(MaterialTokens.ErrorWarmCrimson, 0.22f)
                    : MaterialTokens.PrimaryContainer;
                _confirmAcceptBg.SetBorder(1f, _confirmIsDanger
                    ? MaterialTokens.WithAlpha(MaterialTokens.ErrorWarmCrimson, 0.55f)
                    : MaterialTokens.PrimarySubtleRing);
                _confirmAcceptBg.ClearShadow();
                _confirmAcceptTxt.color = _confirmIsDanger ? MaterialTokens.ErrorWarmCrimson : MaterialTokens.Primary;
            }
        }

        private void RenderTextInputSheet(string title, string? subtitle, string placeholder, string initialValue, string submitLabel, int maxLength)
        {
            var card = CreateCenteredCard(width: 620f, maxHeight: 330f, minHeight: 280f, autoHeight: true);
            MountModalHeader(card, title, subtitle ?? $"Type 1 to {maxLength} characters. Press Enter to save or Esc to cancel.", showClosePill: true);

            var inputBg = MaterialLayout.CreateSdfSurface(
                card,
                "ModalInputFrame",
                MaterialTokens.SurfaceContainerLowest,
                radius: 18f,
                borderColor: MaterialTokens.OutlineVariant,
                borderThickness: 1.2f,
                raycastTarget: true).rectTransform;
            MaterialLayout.SetLayout(inputBg, height: 56f, flexW: 1f, flexH: 0f);

            var textArea = MaterialLayout.CreateChild(inputBg, "TextArea");
            textArea.anchorMin = Vector2.zero;
            textArea.anchorMax = Vector2.one;
            textArea.offsetMin = new Vector2(18f, 6f);
            textArea.offsetMax = new Vector2(-18f, -6f);
            textArea.gameObject.AddComponent<RectMask2D>();

            var uiFont = MaterialTokens.GetUiFont();

            var phGo = MaterialLayout.CreateChild(textArea, "Placeholder");
            MaterialLayout.Stretch(phGo);
            var phTxt = phGo.gameObject.AddComponent<TextMeshProUGUI>();
            if (uiFont != null) phTxt.font = uiFont;
            phTxt.text = placeholder;
            phTxt.fontSize = 20f;
            phTxt.fontWeight = FontWeight.Medium;
            phTxt.color = MaterialTokens.OnSurfaceMuted;
            phTxt.alignment = TextAlignmentOptions.MidlineLeft;
            phTxt.raycastTarget = false;

            var txtGo = MaterialLayout.CreateChild(textArea, "Text");
            MaterialLayout.Stretch(txtGo);
            var valTxt = txtGo.gameObject.AddComponent<TextMeshProUGUI>();
            if (uiFont != null) valTxt.font = uiFont;
            valTxt.text = string.Empty;
            valTxt.fontSize = 20f;
            valTxt.fontWeight = FontWeight.SemiBold;
            valTxt.color = MaterialTokens.OnSurface;
            valTxt.alignment = TextAlignmentOptions.MidlineLeft;
            valTxt.textWrappingMode = TextWrappingModes.NoWrap;
            valTxt.raycastTarget = false;

            _textInputField = inputBg.gameObject.AddComponent<TMP_InputField>();
            _textInputField.textViewport = textArea;
            _textInputField.textComponent = valTxt;
            _textInputField.placeholder = phTxt;
            _textInputField.characterLimit = maxLength;
            _textInputField.lineType = TMP_InputField.LineType.SingleLine;
            _textInputField.customCaretColor = true;
            _textInputField.caretColor = MaterialTokens.Primary;
            _textInputField.caretWidth = 3;
            _textInputField.selectionColor = MaterialTokens.WithAlpha(MaterialTokens.Primary, 0.35f);
            _textInputField.SetTextWithoutNotify(initialValue);
            _textInputField.onSubmit.AddListener(_ => SubmitTextInput());
            _textInputField.onValueChanged.AddListener(_ =>
            {
                if (_textErrorTxt != null) _textErrorTxt.text = string.Empty;
            });

            _textErrorTxt = MaterialLayout.CreateText(card, string.Empty, 13f, MaterialTokens.ErrorWarmCrimson, FontWeight.SemiBold);
            MaterialLayout.SetLayout(_textErrorTxt, height: 18f, flexW: 1f, flexH: 0f);

            var btnRow = MaterialLayout.CreateChild(card, "TextBtnRow");
            MaterialLayout.SetLayout(btnRow, height: 50f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(btnRow, spacing: 14f, align: TextAnchor.MiddleRight, expandWidth: false, expandHeight: false);

            var cancelBtn = new FretActionButton(height: 48f, fontSize: 15.5f, padX: 24, expandWidth: false);
            cancelBtn.Mount(btnRow);
            cancelBtn.Bind(new FretActionButtonProps("Cancel", FretButtonVariant.SecondaryTonal, null, Cancel));

            var saveBtn = new FretActionButton(height: 48f, fontSize: 15.5f, padX: 28, expandWidth: false);
            saveBtn.Mount(btnRow);
            saveBtn.Bind(new FretActionButtonProps(submitLabel, FretButtonVariant.PrimaryCyan, null, SubmitTextInput, "check"));

            _textInputField.Select();
            _textInputField.ActivateInputField();
            _textInputField.caretPosition = initialValue.Length;
        }

        private void RenderInfoSheet(string title, string body, string okLabel)
        {
            var card = CreateCenteredCard(width: 600f, maxHeight: 340f, minHeight: 220f, autoHeight: true);
            MountModalHeader(card, title, null, showClosePill: false);

            var bodyTxt = MaterialLayout.CreateText(card, body, 15.5f, MaterialTokens.OnSurfaceVariant, FontWeight.Medium, wrap: true);
            MaterialLayout.SetLayout(bodyTxt, flexW: 1f, flexH: 0f, minH: 28f);

            var btnRow = MaterialLayout.CreateChild(card, "InfoBtnRow");
            MaterialLayout.SetLayout(btnRow, height: 50f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(btnRow, align: TextAnchor.MiddleRight, expandWidth: false, expandHeight: false);

            var okBtn = new FretActionButton(height: 48f, fontSize: 16f, padX: 28, expandWidth: false);
            okBtn.Mount(btnRow);
            okBtn.Bind(new FretActionButtonProps(okLabel, FretButtonVariant.PrimaryCyan, null, TriggerConfirmAccept, "check"));
        }

        // =========================================================================
        // INPUT HANDLING
        // =========================================================================

        private void Update()
        {
            if (_kind == ModalKind.None || Time.frameCount == _openedFrame)
            {
                return;
            }

            var kb = Keyboard.current;
            if (kb == null)
            {
                return;
            }

            if (kb.escapeKey.wasPressedThisFrame)
            {
                Cancel();
                return;
            }

            if (_kind == ModalKind.TextInput)
            {
                if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)
                {
                    SubmitTextInput();
                }
                return;
            }

            if (_kind == ModalKind.List)
            {
                if (kb.upArrowKey.wasPressedThisFrame) OnVerticalInput(-1);
                else if (kb.downArrowKey.wasPressedThisFrame) OnVerticalInput(1);
                else if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame) OnConfirmInput();
            }
            else if (_kind == ModalKind.Confirm)
            {
                if (kb.leftArrowKey.wasPressedThisFrame) OnHorizontalInput(-1);
                else if (kb.rightArrowKey.wasPressedThisFrame) OnHorizontalInput(1);
                else if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame) OnConfirmInput();
            }
            else if (_kind == ModalKind.Info)
            {
                if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame)
                {
                    TriggerConfirmAccept();
                }
            }
        }

        private void OnVerticalInput(int delta)
        {
            if (_kind != ModalKind.List || _options.Count == 0 || delta == 0)
            {
                return;
            }

            int next = _focusIdx;
            for (int step = 0; step < _options.Count; step++)
            {
                next = ((next + delta) % _options.Count + _options.Count) % _options.Count;
                if (!_options[next].IsDisabled)
                {
                    break;
                }
            }

            _focusIdx = next;
            ApplyListFocusVisuals(animate: true);
            if (_listScroll != null && _focusIdx >= 0 && _focusIdx < _listRows.Count)
            {
                MaterialLayout.ScrollIntoView(_listScroll, _listRows[_focusIdx].Bg.rectTransform);
            }
        }

        private void OnHorizontalInput(int delta)
        {
            if (_kind != ModalKind.Confirm || delta == 0)
            {
                return;
            }

            _confirmFocusIsAccept = delta > 0;
            ApplyConfirmFocusVisuals();
        }

        private void OnConfirmInput()
        {
            if (Time.frameCount == _openedFrame) return;

            switch (_kind)
            {
                case ModalKind.List:
                    if (_focusIdx >= 0 && _focusIdx < _listRows.Count)
                    {
                        MaterialInteractiveFeedback.PulseConfirm(_listRows[_focusIdx].Bg.rectTransform);
                    }
                    InvokeOptionAt(_focusIdx);
                    break;
                case ModalKind.Confirm:
                    if (_confirmFocusIsAccept)
                    {
                        if (_confirmAcceptBg != null) MaterialInteractiveFeedback.PulseConfirm(_confirmAcceptBg.rectTransform);
                        TriggerConfirmAccept();
                    }
                    else
                    {
                        if (_confirmCancelBg != null) MaterialInteractiveFeedback.PulseConfirm(_confirmCancelBg.rectTransform);
                        Cancel();
                    }
                    break;
                case ModalKind.TextInput:
                    SubmitTextInput();
                    break;
                case ModalKind.Info:
                    TriggerConfirmAccept();
                    break;
            }
        }

        private void InvokeOptionAt(int index)
        {
            if (index < 0 || index >= _options.Count) return;
            var opt = _options[index];
            if (opt.IsDisabled) return;

            var cb = opt.OnSelect;
            bool close = opt.CloseOnSelect;
            if (close)
            {
                CloseInternal(notifyCancel: false);
            }
            cb?.Invoke();
        }

        private void TriggerConfirmAccept()
        {
            var cb = _onConfirm;
            CloseInternal(notifyCancel: false);
            cb?.Invoke();
        }

        private void SubmitTextInput()
        {
            if (_textInputField == null) return;
            string trimmed = (_textInputField.text ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(trimmed))
            {
                if (_textErrorTxt != null) _textErrorTxt.text = "Please enter a name.";
                _textInputField.ActivateInputField();
                return;
            }

            var cb = _onTextSubmit;
            CloseInternal(notifyCancel: false);
            cb?.Invoke(trimmed);
        }

        public void OnScroll(PointerEventData eventData)
        {
            if (_kind != ModalKind.List || _listScroll == null)
            {
                return;
            }

            float y = eventData.scrollDelta.y;
            if (Mathf.Abs(y) < 0.01f) return;

            MaterialLayout.StepScrollRect(_listScroll, y > 0f ? -1 : 1);
            eventData.Use();
        }
    }
}
