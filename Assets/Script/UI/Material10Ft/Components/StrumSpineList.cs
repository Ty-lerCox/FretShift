#nullable enable
using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using YARG.Helpers.Extensions;

namespace YARG.UI.Material10Ft
{
    public enum SpineFocusStyle
    {
        /// <summary>Solid #00D3FF cyan pill with dark text and expanded height (01b Game Modes, 07 Main Menu, 11 Settings).</summary>
        SolidCyanPill,
        /// <summary>5px left cyan accent bar + cyan-tinted gradient + halo, unfocused dimmed to 0.68 alpha (02b Band Select, 03b Tour Hub, 05 Gear Shop, 08 Library).</summary>
        CyanLeftBarHalo,
    }

    public sealed class SpineRowProps
    {
        public string Id = string.Empty;
        public string Title = string.Empty;
        public string Subtitle = string.Empty;

        // Optional left emblem box (e.g., Band Monogram "MS", "VB", "+")
        public string? EmblemText;
        public Color EmblemBg = MaterialTokens.WithAlpha(MaterialTokens.Cyan, 0.20f);
        public Color EmblemTextColor = MaterialTokens.Cyan;

        // Optional right cue (text, pill, or dot + text)
        public string? RightCueText;
        public string? FocusedRightCueText;
        public Color RightCueColor = MaterialTokens.TextMuted;
        public Color? RightCueBg;
        public Color? RightCueDotColor;

        // Optional dashed/subtle create-row styling
        public bool IsCreateActionRow;
    }

    public sealed class StrumSpineOptions
    {
        public SpineFocusStyle FocusStyle = SpineFocusStyle.CyanLeftBarHalo;
        public bool Scrollable = true;
        public float RowHeight = 90f;
        public float FocusedRowHeight = 122f; // Used by SolidCyanPill
        public float Spacing = 12f;
        public float TitleFontSize = 26f;
        public float FocusedTitleFontSize = 32f; // Used by SolidCyanPill
        public float SubtitleFontSize = 14.5f;
        public int RowRadius = 16;
        public int RowPadX = 22;
        public float UnfocusedAlpha = 0.70f;
    }

    /// <summary>
    /// Reusable 1D Strum Spine list component (Angular Material list rail equivalent).
    /// Supports both Stitch 10-Foot focus archetypes, optional scrolling, movement-gated hover,
    /// and zero-allocation in-place <see cref="SetFocusedIndex"/> updates.
    /// </summary>
    public sealed class StrumSpineList : UiComponent<IReadOnlyList<SpineRowProps>>
    {
        private sealed class MountedRow
        {
            public SpineRowProps Props = null!;
            public RectTransform Root = null!;
            public CanvasGroup Group = null!;
            public Image Bg = null!;
            public Image? GradientOverlay;
            public Image? LeftBar;
            public GameObject? FocusHalo;
            public Image? SubtleBorder;
            public TextMeshProUGUI TitleTxt = null!;
            public TextMeshProUGUI SubTxt = null!;
            public RectTransform? CueWrap;
            public Image? CueBg;
            public Image? CueDot;
            public TextMeshProUGUI? CueTxt;
        }

        private readonly StrumSpineOptions _options;
        private readonly List<MountedRow> _rows = new();

        private ScrollRect? _scroll;
        private RectTransform _itemsHost = null!;
        private int _focusedIndex;

        public int FocusedIndex => _focusedIndex;
        public int Count => _rows.Count;

        public event Action<int>? SelectionChanged;
        public event Action<int>? ItemConfirmed;

        public StrumSpineList(StrumSpineOptions? options = null)
        {
            _options = options ?? new StrumSpineOptions();
        }

        protected override void OnMount(RectTransform root)
        {
            if (_options.Scrollable)
            {
                MaterialLayout.SetLayout(root, flexW: 1f, flexH: 1f, minH: 0f);
                MaterialLayout.AddVLayout(root, spacing: 0f, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: true);
                _scroll = MaterialLayout.CreateVerticalScrollView(root, "SpineScroll", spacing: _options.Spacing, padding: new RectOffset(4, 6, 4, 6));
                _itemsHost = _scroll.content;
            }
            else
            {
                MaterialLayout.SetLayout(root, flexW: 1f, flexH: 0f);
                MaterialLayout.AddVLayout(root, spacing: _options.Spacing, padding: new RectOffset(0, 6, 0, 0), align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);
                _itemsHost = root;
            }
        }

        protected override void OnBind(IReadOnlyList<SpineRowProps> items)
        {
            _itemsHost.DestroyChildren();
            _rows.Clear();

            for (int i = 0; i < items.Count; i++)
            {
                var row = MountRow(_itemsHost, items[i], i);
                _rows.Add(row);
            }

            _focusedIndex = _rows.Count > 0 ? Mathf.Clamp(_focusedIndex, 0, _rows.Count - 1) : 0;
            ApplyFocusVisuals(scrollToFocused: false);
        }

        public void SetFocusedIndex(int index, bool notify = false, bool scrollToFocused = true)
        {
            if (_rows.Count == 0)
            {
                _focusedIndex = 0;
                return;
            }

            int clamped = ((index % _rows.Count) + _rows.Count) % _rows.Count;
            bool changed = clamped != _focusedIndex;
            _focusedIndex = clamped;
            ApplyFocusVisuals(scrollToFocused);

            if (notify && changed)
            {
                SelectionChanged?.Invoke(_focusedIndex);
            }
        }

        public void MoveFocus(int delta)
        {
            if (_rows.Count == 0)
            {
                return;
            }

            SetFocusedIndex(_focusedIndex + delta, notify: true, scrollToFocused: true);
        }

        public void ConfirmFocused()
        {
            if (_focusedIndex >= 0 && _focusedIndex < _rows.Count)
            {
                ItemConfirmed?.Invoke(_focusedIndex);
            }
        }

        public string? FocusedId =>
            _focusedIndex >= 0 && _focusedIndex < _rows.Count
                ? _rows[_focusedIndex].Props.Id
                : null;

        private MountedRow MountRow(RectTransform parent, SpineRowProps props, int index)
        {
            var card = MaterialLayout.CreatePanel(
                parent,
                $"SpineRow_{index}_{props.Id}",
                MaterialTokens.BgTonalSoft,
                radius: _options.RowRadius,
                raycastTarget: true);
            MaterialLayout.SetLayout(card, height: _options.RowHeight, flexW: 1f, flexH: 0f);

            var group = card.gameObject.AddComponent<CanvasGroup>();
            var bg = card.GetComponent<Image>();

            Image? leftBar = null;
            GameObject? halo = null;
            Image? subtleBorder = null;

            if (_options.FocusStyle == SpineFocusStyle.CyanLeftBarHalo)
            {
                var barRt = MaterialLayout.CreatePanel(card, "FocusLeftBar", MaterialTokens.Cyan, radius: 3);
                barRt.anchorMin = new Vector2(0f, 0f);
                barRt.anchorMax = new Vector2(0f, 1f);
                barRt.offsetMin = new Vector2(0f, 10f);
                barRt.offsetMax = new Vector2(5f, -10f);
                MaterialLayout.SetLayout(barRt, ignoreLayout: true);
                leftBar = barRt.GetComponent<Image>();
                leftBar.gameObject.SetActive(false);

                halo = MaterialLayout.AddFocusHalo(card, radius: _options.RowRadius, MaterialTokens.Cyan);
            }
            else
            {
                // Soft outer cyan glow only (no inner ring gap on solid cyan pill)
                var glowRt = MaterialLayout.CreateChild(card, "SolidPillGlow");
                MaterialLayout.Stretch(glowRt, -3f, -3f, -3f, -3f);
                MaterialLayout.SetLayout(glowRt, ignoreLayout: true);
                MaterialLayout.AddBorderOverlay(glowRt, _options.RowRadius + 4, 6, MaterialTokens.WithAlpha(MaterialTokens.Cyan, 0.24f), "OuterGlow", expand: 1f);
                glowRt.gameObject.SetActive(false);
                halo = glowRt.gameObject;
            }

            if (props.IsCreateActionRow)
            {
                subtleBorder = MaterialLayout.AddBorderOverlay(card, _options.RowRadius, 2, MaterialTokens.HairlineStrong, "CreateOutline");
            }

            MaterialLayout.AddHLayout(
                card,
                spacing: 14f,
                padding: new RectOffset(_options.RowPadX, _options.RowPadX, 0, 0),
                align: TextAnchor.MiddleLeft);

            // Optional Left Monogram Emblem (e.g., Band Select 02b / Music Library 08 source badge)
            if (!string.IsNullOrWhiteSpace(props.EmblemText))
            {
                bool compactBadge = !props.IsCreateActionRow && props.EmblemText!.Length > 2;
                var emb = MaterialLayout.CreatePanel(card, "Emblem", props.EmblemBg, radius: 12);
                MaterialLayout.SetLayout(emb, width: compactBadge ? 60f : 50f, height: 50f, flexW: 0f, flexH: 0f);
                MaterialLayout.AddHLayout(emb, padding: new RectOffset(4, 4, 0, 0), align: TextAnchor.MiddleCenter, expandWidth: true, expandHeight: true);
                var embTxt = MaterialLayout.CreateText(
                    emb,
                    props.EmblemText!,
                    props.IsCreateActionRow ? 30f : compactBadge ? 15f : 23f,
                    props.EmblemTextColor,
                    FontWeight.Heavy,
                    TextAlignmentOptions.Center,
                    allowOverflow: false);
                embTxt.enableAutoSizing = compactBadge;
                if (compactBadge)
                {
                    embTxt.fontSizeMin = 10f;
                    embTxt.fontSizeMax = 15f;
                }
                MaterialLayout.SetLayout(embTxt, flexW: 1f, flexH: 1f);
            }

            // Main Title + Subtitle Column
            var textCol = MaterialLayout.CreateChild(card, "TextCol");
            MaterialLayout.SetLayout(textCol, flexW: 1f, flexH: 0f, minW: 0f);
            MaterialLayout.AddVLayout(textCol, spacing: 3f, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: false);

            var titleTxt = MaterialLayout.CreateText(
                textCol,
                props.Title,
                _options.TitleFontSize,
                MaterialTokens.TextPrimary,
                FontWeight.Heavy,
                TextAlignmentOptions.MidlineLeft,
                uppercase: true);
            titleTxt.characterSpacing = 1.2f;
            MaterialLayout.SetLayout(titleTxt, height: MaterialLayout.SafeLineHeight(_options.TitleFontSize), flexW: 1f, flexH: 0f);

            var subTxt = MaterialLayout.CreateText(
                textCol,
                props.Subtitle,
                _options.SubtitleFontSize,
                MaterialTokens.TextSecondary,
                FontWeight.Regular,
                TextAlignmentOptions.MidlineLeft);
            MaterialLayout.SetLayout(subTxt, height: MaterialLayout.SafeLineHeight(_options.SubtitleFontSize), flexW: 1f, flexH: 0f);
            subTxt.gameObject.SetActive(!string.IsNullOrWhiteSpace(props.Subtitle));

            // Optional Right Status Cue (single quiet cue or pill)
            RectTransform? cueWrap = null;
            Image? cueBg = null;
            Image? cueDot = null;
            TextMeshProUGUI? cueTxt = null;

            bool hasCue = !string.IsNullOrWhiteSpace(props.RightCueText) || !string.IsNullOrWhiteSpace(props.FocusedRightCueText);
            if (hasCue)
            {
                bool hasPillBg = props.RightCueBg.HasValue;
                cueWrap = MaterialLayout.CreatePanel(
                    card,
                    "RightCue",
                    props.RightCueBg ?? Color.clear,
                    radius: hasPillBg ? 8 : 0);
                cueBg = cueWrap.GetComponent<Image>();
                MaterialLayout.SetLayout(cueWrap, flexW: 0f, flexH: 0f);
                MaterialLayout.AddHLayout(
                    cueWrap,
                    spacing: 7f,
                    padding: hasPillBg ? new RectOffset(10, 10, 5, 5) : new RectOffset(4, 2, 2, 2),
                    align: TextAnchor.MiddleRight);

                if (props.RightCueDotColor.HasValue)
                {
                    var dot = MaterialLayout.CreateStatusDot(cueWrap, props.RightCueDotColor.Value, size: 8f);
                    cueDot = dot.GetComponent<Image>();
                }

                cueTxt = MaterialLayout.CreateText(
                    cueWrap,
                    props.RightCueText ?? string.Empty,
                    13.5f,
                    props.RightCueColor,
                    FontWeight.Bold,
                    TextAlignmentOptions.MidlineRight,
                    allowOverflow: true);
                cueTxt.characterSpacing = 1.0f;
                MaterialLayout.SetLayout(cueTxt, height: 22f, flexW: 0f, flexH: 0f);
            }

            int capturedIdx = index;
            MaterialLayout.MakeInteractive(
                card,
                onClick: () =>
                {
                    SetFocusedIndex(capturedIdx, notify: true, scrollToFocused: false);
                    ItemConfirmed?.Invoke(capturedIdx);
                },
                onHover: () =>
                {
                    if (_focusedIndex != capturedIdx)
                    {
                        SetFocusedIndex(capturedIdx, notify: true, scrollToFocused: false);
                    }
                });

            return new MountedRow
            {
                Props = props,
                Root = card,
                Group = group,
                Bg = bg,
                GradientOverlay = null,
                LeftBar = leftBar,
                FocusHalo = halo,
                SubtleBorder = subtleBorder,
                TitleTxt = titleTxt,
                SubTxt = subTxt,
                CueWrap = cueWrap,
                CueBg = cueBg,
                CueDot = cueDot,
                CueTxt = cueTxt,
            };
        }

        private void ApplyFocusVisuals(bool scrollToFocused)
        {
            for (int i = 0; i < _rows.Count; i++)
            {
                bool focused = i == _focusedIndex;
                var row = _rows[i];

                if (_options.FocusStyle == SpineFocusStyle.SolidCyanPill)
                {
                    row.Group.alpha = focused ? 1f : _options.UnfocusedAlpha;
                    row.Bg.color = focused ? MaterialTokens.Cyan : MaterialTokens.BgTonalSoft;
                    if (row.FocusHalo != null) row.FocusHalo.SetActive(focused);

                    float targetHeight = focused ? _options.FocusedRowHeight : _options.RowHeight;
                    MaterialLayout.SetLayout(row.Root, height: targetHeight, flexW: 1f, flexH: 0f);

                    float titleSize = focused ? _options.FocusedTitleFontSize : _options.TitleFontSize;
                    row.TitleTxt.fontSize = titleSize;
                    row.TitleTxt.color = focused ? MaterialTokens.CyanDarkText : MaterialTokens.TextPrimary;
                    MaterialLayout.SetLayout(row.TitleTxt, height: MaterialLayout.SafeLineHeight(titleSize), flexW: 1f, flexH: 0f);

                    row.SubTxt.color = focused ? MaterialTokens.WithAlpha(MaterialTokens.CyanDarkText, 0.84f) : MaterialTokens.TextSecondary;
                    row.SubTxt.fontWeight = focused ? FontWeight.SemiBold : FontWeight.Regular;

                    if (row.CueTxt != null)
                    {
                        row.CueTxt.text = focused && !string.IsNullOrWhiteSpace(row.Props.FocusedRightCueText)
                            ? row.Props.FocusedRightCueText!
                            : row.Props.RightCueText ?? string.Empty;
                        row.CueTxt.fontSize = focused ? 22f : 13.5f;
                        row.CueTxt.color = focused ? MaterialTokens.CyanDarkText : row.Props.RightCueColor;
                    }
                }
                else
                {
                    float idleAlpha = row.Props.IsCreateActionRow ? 0.86f : _options.UnfocusedAlpha;
                    row.Group.alpha = focused ? 1f : idleAlpha;
                    row.Bg.color = focused
                        ? MaterialTokens.Hex("#16314A", 0.98f)
                        : row.Props.IsCreateActionRow
                            ? MaterialTokens.WithAlpha(MaterialTokens.BgTonal, 0.52f)
                            : MaterialTokens.BgTonalSoft;

                    if (row.LeftBar != null) row.LeftBar.gameObject.SetActive(focused);
                    if (row.FocusHalo != null) row.FocusHalo.SetActive(focused);
                    if (row.SubtleBorder != null) row.SubtleBorder.gameObject.SetActive(!focused);

                    row.TitleTxt.color = focused ? MaterialTokens.TextBright : MaterialTokens.TextPrimary;
                    row.SubTxt.color = focused ? MaterialTokens.TextLight : MaterialTokens.TextSecondary;
                }
            }

            if (scrollToFocused && _scroll != null && _focusedIndex >= 0 && _focusedIndex < _rows.Count)
            {
                MaterialLayout.ScrollIntoView(_scroll, _rows[_focusedIndex].Root);
            }
        }
    }
}
