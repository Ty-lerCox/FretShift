#nullable enable
using System;
using System.Collections.Generic;
using System.Threading;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using YARG.Core.Song;
using YARG.Helpers.Extensions;

namespace YARG.UI.Material10Ft
{
    public enum SpineFocusStyle
    {
        /// <summary>Primary Navigation Pill: expands height, shows Studio Gold circular arrow CTA on focus (V3-01 Main Menu, V3-13 Pause).</summary>
        SolidCyanPill,
        /// <summary>M3 Expressive Inverted Warm Alabaster (#F6F3EC) Focus Pill with dark ink &amp; lift shadow (V3-04 Quickplay, V3-03C Tour, V3-05B Shop).</summary>
        CyanLeftBarHalo,
    }

    public sealed class SpineRowProps
    {
        public string Id = string.Empty;
        public string Title = string.Empty;
        public string Subtitle = string.Empty;

        // Optional leading Material Symbols Rounded icon (e.g. "stadium", "library_music", "groups")
        public string? IconName;

        // Optional live SongEntry album art thumbnail (74x74 SDF rounded cover in V3-04 Quickplay)
        public SongEntry? AlbumSong;
        public int FallbackAlbumSeed;

        // Optional left emblem box (e.g. Gig Number "1", "✓", "🔒", Band Monogram)
        public string? EmblemText;
        public Color EmblemBg = MaterialTokens.SurfaceContainerHigh;
        public Color EmblemTextColor = MaterialTokens.OnSurface;

        // Optional middle metadata pill (e.g. "Capo 4 · Shift -6 st", "Curated", "Drop D")
        public string? MiddlePillText;
        public bool MiddlePillHighlighted;

        // Optional right cue (text, pill, stars, or price)
        public string? RightCueText;
        public string? RightSubCueText;
        public string? FocusedRightCueText;
        public Color RightCueColor = MaterialTokens.OnSurfaceVariant;
        public Color? RightCueBg;
        public Color? RightCueDotColor;

        // Optional subtle create/action row styling or locked dimming
        public bool IsCreateActionRow;
        public bool IsLockedRow;
    }

    public sealed class StrumSpineOptions
    {
        public SpineFocusStyle FocusStyle = SpineFocusStyle.CyanLeftBarHalo;
        public bool Scrollable = true;
        public float RowHeight = 86f;
        public float FocusedRowHeight = 96f;
        public float Spacing = 11f;
        public float TitleFontSize = 23f;
        public float FocusedTitleFontSize = 26f;
        public float SubtitleFontSize = 14.5f;
        public int RowRadius = 26;
        public int FocusedRowRadius = 30;
        public int RowPadX = 24;
        public float UnfocusedAlpha = 0.94f;
        public bool UppercaseTitle = false;
        public bool TransparentUnfocusedRows = false;
        public float AlbumThumbSize = 68f;
        public bool ShowFocusGoldArrowCta = false;
    }

    /// <summary>
    /// AAA UI v3 M3 Expressive 1D Strum List component.
    /// Renders unmistakable 10-foot Warm Alabaster (<c>#F6F3EC</c>) inverted focus pills with <c>#151417</c> ink,
    /// soft SDF elevation shadows, optional high-DPI Material Symbols icons, optional async SDF-rounded album art
    /// thumbnails, and zero-allocation in-place focus updates.
    /// </summary>
    public sealed class StrumSpineList : UiComponent<IReadOnlyList<SpineRowProps>>
    {
        private sealed class MountedRow
        {
            public SpineRowProps Props = null!;
            public RectTransform Root = null!;
            public CanvasGroup Group = null!;
            public SdfRoundedImage Bg = null!;

            public RectTransform? LeadIconWrap;
            public Image? LeadIconImg;

            public RectTransform? AlbumWrap;
            public SdfRoundedRawImage? AlbumRaw;
            public HashWrapper? LoadedAlbumHash;

            public RectTransform? EmblemRt;
            public SdfRoundedImage? EmblemBg;
            public TextMeshProUGUI? EmblemTxt;

            public TextMeshProUGUI TitleTxt = null!;
            public TextMeshProUGUI SubTxt = null!;

            public RectTransform? MidPillRt;
            public SdfRoundedImage? MidPillBg;
            public TextMeshProUGUI? MidPillTxt;

            public RectTransform? CueWrap;
            public SdfRoundedImage? CueBg;
            public Image? CueDot;
            public TextMeshProUGUI? CueTxt;
            public TextMeshProUGUI? CueSubTxt;

            public RectTransform? FocusArrowCta;
            public int BoundIndex;
            public bool? WasFocused;
            public Tweener? FocusTween;
        }

        private readonly StrumSpineOptions _options;
        private readonly List<MountedRow> _rows = new();
        private readonly List<MountedRow> _rowPool = new();
        private CancellationTokenSource? _albumCts;

        private ScrollRect? _scroll;
        private RectTransform _itemsHost = null!;
        private int _focusedIndex;
        private bool _focusHighlightActive = true;

        public int FocusedIndex => _focusedIndex;
        public int Count => _rows.Count;

        public event Action<int>? SelectionChanged;
        public event Action<int>? ItemConfirmed;
        public event Action<int>? RowHovered;

        public StrumSpineList(StrumSpineOptions? options = null)
        {
            _options = options ?? new StrumSpineOptions();
        }

        public override void Dispose()
        {
            _albumCts?.Cancel();
            _albumCts?.Dispose();
            _albumCts = null;
            base.Dispose();
        }

        protected override void OnMount(RectTransform root)
        {
            _albumCts = new CancellationTokenSource();

            if (_options.Scrollable)
            {
                MaterialLayout.SetLayout(root, flexW: 1f, flexH: 1f, minH: 0f);
                MaterialLayout.AddVLayout(root, spacing: 0f, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: true);
                _scroll = MaterialLayout.CreateVerticalScrollView(root, "SpineScroll", spacing: _options.Spacing, padding: new RectOffset(6, 10, 6, 14));
                _itemsHost = _scroll.content;
            }
            else
            {
                MaterialLayout.SetLayout(root, flexW: 1f, flexH: 0f);
                MaterialLayout.AddVLayout(root, spacing: _options.Spacing, padding: new RectOffset(0, 6, 0, 0), align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);
                _itemsHost = root;
            }
        }

        public void Prewarm(int count)
        {
            while (_rowPool.Count < count)
            {
                var row = CreatePooledRow(_itemsHost, _rowPool.Count);
                row.Root.gameObject.SetActive(false);
                _rowPool.Add(row);
            }
        }

        protected override void OnBind(IReadOnlyList<SpineRowProps> items)
        {
            _rows.Clear();

            while (_rowPool.Count < items.Count)
            {
                _rowPool.Add(CreatePooledRow(_itemsHost, _rowPool.Count));
            }

            for (int i = 0; i < _rowPool.Count; i++)
            {
                var row = _rowPool[i];
                if (i < items.Count)
                {
                    if (!row.Root.gameObject.activeSelf)
                    {
                        row.Root.gameObject.SetActive(true);
                    }
                    BindPooledRow(row, items[i], i);
                    _rows.Add(row);
                }
                else if (row.Root.gameObject.activeSelf)
                {
                    row.FocusTween?.Kill();
                    row.FocusTween = null;
                    row.WasFocused = null;
                    row.Root.gameObject.SetActive(false);
                }
            }

            _focusedIndex = _rows.Count > 0 ? Mathf.Clamp(_focusedIndex, 0, _rows.Count - 1) : 0;
            ApplyFocusVisuals(scrollToFocused: false, animate: false);
        }

        public void SetFocusHighlightVisible(bool visible)
        {
            if (_focusHighlightActive == visible)
            {
                return;
            }
            _focusHighlightActive = visible;
            ApplyFocusVisuals(scrollToFocused: false, animate: true);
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
            ApplyFocusVisuals(scrollToFocused, animate: changed);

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
                MaterialInteractiveFeedback.PulseConfirm(_rows[_focusedIndex].Root);
                ItemConfirmed?.Invoke(_focusedIndex);
            }
        }

        public string? FocusedId =>
            _focusedIndex >= 0 && _focusedIndex < _rows.Count
                ? _rows[_focusedIndex].Props.Id
                : null;

        private MountedRow CreatePooledRow(RectTransform parent, int poolIndex)
        {
            var bgSdf = MaterialLayout.CreateSdfSurface(
                parent,
                $"SpineRow_{poolIndex}",
                _options.TransparentUnfocusedRows ? Color.clear : MaterialTokens.SurfaceContainerLow,
                radius: _options.RowRadius,
                raycastTarget: true);
            var card = bgSdf.rectTransform;
            MaterialLayout.SetLayout(card, height: _options.RowHeight, flexW: 1f, flexH: 0f);

            var group = card.gameObject.AddComponent<CanvasGroup>();

            MaterialLayout.AddHLayout(
                card,
                spacing: 18f,
                padding: new RectOffset(_options.RowPadX, _options.RowPadX, 0, 0),
                align: TextAnchor.MiddleLeft);

            // 1. Optional Leading Material Symbol Icon
            var iconWrap = MaterialLayout.CreateChild(card, "LeadIcon");
            MaterialLayout.SetLayout(iconWrap, width: 30f, height: 30f, flexW: 0f, flexH: 0f);
            var iconImg = iconWrap.gameObject.AddComponent<Image>();
            iconImg.preserveAspect = true;
            iconImg.raycastTarget = false;
            iconWrap.gameObject.SetActive(false);

            // 2. Optional SDF-Rounded Album Art Thumbnail
            float thumbSz = _options.AlbumThumbSize;
            var albumRaw = MaterialLayout.CreateSdfArt(
                card,
                "AlbumThumb",
                radius: MaterialTokens.RadiusAlbumThumb,
                shadowSoftness: 12f,
                shadowOffsetY: -4f,
                shadowAlpha: 0.34f);
            MaterialLayout.SetLayout(albumRaw, width: thumbSz, height: thumbSz, flexW: 0f, flexH: 0f);
            albumRaw.gameObject.SetActive(false);

            // 3. Optional Left Emblem / Gig Number Box
            var embSdf = MaterialLayout.CreateSdfSurface(card, "Emblem", MaterialTokens.SurfaceContainerHigh, radius: 15f);
            var emb = embSdf.rectTransform;
            MaterialLayout.SetLayout(emb, width: 48f, height: 48f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(emb, padding: new RectOffset(4, 4, 0, 0), align: TextAnchor.MiddleCenter, expandWidth: true, expandHeight: true);
            var embTxt = MaterialLayout.CreateDisplayText(emb, string.Empty, 20f, MaterialTokens.OnSurface, FontWeight.Bold, TextAlignmentOptions.Center, allowOverflow: false);
            MaterialLayout.SetLayout(embTxt, flexW: 1f, flexH: 1f);
            emb.gameObject.SetActive(false);

            // 4. Main Title + Subtitle Column
            var textCol = MaterialLayout.CreateChild(card, "TextCol");
            MaterialLayout.SetLayout(textCol, flexW: 1f, flexH: 0f, minW: 0f);
            MaterialLayout.AddVLayout(textCol, spacing: 3f, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: false);

            var titleTxt = MaterialLayout.CreateDisplayText(
                textCol,
                string.Empty,
                _options.TitleFontSize,
                MaterialTokens.OnSurface,
                FontWeight.Bold,
                TextAlignmentOptions.MidlineLeft,
                uppercase: _options.UppercaseTitle);
            titleTxt.characterSpacing = _options.UppercaseTitle ? 0.6f : -0.2f;
            MaterialLayout.SetLayout(titleTxt, height: MaterialLayout.SafeLineHeight(_options.TitleFontSize), flexW: 1f, flexH: 0f);

            var subTxt = MaterialLayout.CreateText(
                textCol,
                string.Empty,
                _options.SubtitleFontSize,
                MaterialTokens.OnSurfaceVariant,
                FontWeight.Medium,
                TextAlignmentOptions.MidlineLeft);
            MaterialLayout.SetLayout(subTxt, height: MaterialLayout.SafeLineHeight(_options.SubtitleFontSize), flexW: 1f, flexH: 0f);

            // 5. Optional Middle Metadata Pill (e.g. "Capo 4 · Shift -6 st" or "Curated")
            var midSdf = MaterialLayout.CreateSdfPill(card, "MiddleMetaPill", MaterialTokens.PrimaryContainer);
            var midRt = midSdf.rectTransform;
            MaterialLayout.SetLayout(midRt, height: 30f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(midRt, padding: new RectOffset(14, 14, 0, 0), align: TextAnchor.MiddleCenter);
            var midTxt = MaterialLayout.CreateText(midRt, string.Empty, 14f, MaterialTokens.OnPrimaryContainer, FontWeight.SemiBold, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.SetLayout(midTxt, height: 20f, flexW: 0f, flexH: 0f);
            midRt.gameObject.SetActive(false);

            // 6. Optional Right Status Cue (supports primary line + optional secondary percentage/sub-line)
            var cueSdf = MaterialLayout.CreateSdfPill(card, "RightCue", Color.clear);
            var cueWrap = cueSdf.rectTransform;
            MaterialLayout.SetLayout(cueWrap, flexW: 0f, flexH: 0f);
            MaterialLayout.AddVLayout(cueWrap, spacing: 2f, padding: new RectOffset(10, 10, 4, 4), align: TextAnchor.MiddleRight, expandWidth: false, expandHeight: false);

            var cueTopRow = MaterialLayout.CreateChild(cueWrap, "CueTopRow");
            MaterialLayout.SetLayout(cueTopRow, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(cueTopRow, spacing: 7f, align: TextAnchor.MiddleRight);

            var cueDotRt = MaterialLayout.CreateStatusDot(cueTopRow, MaterialTokens.Primary, size: 8f);
            var cueDot = cueDotRt.GetComponent<Image>();
            cueDotRt.gameObject.SetActive(false);

            var cueTxt = MaterialLayout.CreateText(cueTopRow, string.Empty, 15.5f, MaterialTokens.OnSurfaceVariant, FontWeight.Bold, TextAlignmentOptions.MidlineRight, allowOverflow: true);
            MaterialLayout.SetLayout(cueTxt, height: 22f, flexW: 0f, flexH: 0f);

            var cueSubTxt = MaterialLayout.CreateText(cueWrap, string.Empty, 14f, MaterialTokens.OnSurface, FontWeight.Bold, TextAlignmentOptions.MidlineRight, allowOverflow: true);
            MaterialLayout.SetLayout(cueSubTxt, height: 20f, flexW: 0f, flexH: 0f);
            cueSubTxt.gameObject.SetActive(false);
            cueWrap.gameObject.SetActive(false);

            // 7. Optional Circular Studio Gold Arrow CTA on Focus (V3-01 Main Menu nav rail)
            var focusCta = MaterialLayout.CreateSdfPill(card, "FocusGoldArrowCta", MaterialTokens.Primary).rectTransform;
            MaterialLayout.SetLayout(focusCta, width: 42f, height: 42f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(focusCta, align: TextAnchor.MiddleCenter);
            var arrowIcon = MaterialLayout.CreateIcon(focusCta, "arrow_forward", 20f, MaterialTokens.OnPrimary);
            if (arrowIcon == null)
            {
                var arrowTxt = MaterialLayout.CreateDisplayText(focusCta, MaterialTokens.ArrowRight(), 20f, MaterialTokens.OnPrimary, FontWeight.Heavy, TextAlignmentOptions.Center, allowOverflow: true);
                MaterialLayout.SetLayout(arrowTxt, width: 24f, height: 24f);
            }
            focusCta.gameObject.SetActive(false);

            var row = new MountedRow
            {
                Root = card,
                Group = group,
                Bg = bgSdf,
                LeadIconWrap = iconWrap,
                LeadIconImg = iconImg,
                AlbumWrap = albumRaw.rectTransform,
                AlbumRaw = albumRaw,
                EmblemRt = emb,
                EmblemBg = embSdf,
                EmblemTxt = embTxt,
                TitleTxt = titleTxt,
                SubTxt = subTxt,
                MidPillRt = midRt,
                MidPillBg = midSdf,
                MidPillTxt = midTxt,
                CueWrap = cueWrap,
                CueBg = cueSdf,
                CueDot = cueDot,
                CueTxt = cueTxt,
                CueSubTxt = cueSubTxt,
                FocusArrowCta = focusCta,
                BoundIndex = poolIndex,
            };

            MaterialLayout.MakeInteractive(
                card,
                onClick: () =>
                {
                    SetFocusedIndex(row.BoundIndex, notify: true, scrollToFocused: false);
                    ItemConfirmed?.Invoke(row.BoundIndex);
                },
                onHover: () =>
                {
                    RowHovered?.Invoke(row.BoundIndex);
                    if (_focusedIndex != row.BoundIndex)
                    {
                        SetFocusedIndex(row.BoundIndex, notify: true, scrollToFocused: false);
                    }
                });

            return row;
        }

        private void BindPooledRow(MountedRow row, SpineRowProps props, int index)
        {
            row.FocusTween?.Kill();
            row.FocusTween = null;
            row.WasFocused = null;
            row.Props = props;
            row.BoundIndex = index;

            // 1. Optional Leading Icon
            Sprite? iconSprite = !string.IsNullOrWhiteSpace(props.IconName)
                ? V3AssetCache.GetIconSprite(props.IconName)
                : null;
            if (row.LeadIconWrap != null && row.LeadIconImg != null)
            {
                bool showIcon = iconSprite != null;
                if (row.LeadIconWrap.gameObject.activeSelf != showIcon)
                {
                    row.LeadIconWrap.gameObject.SetActive(showIcon);
                }
                if (showIcon)
                {
                    row.LeadIconImg.sprite = iconSprite;
                }
            }

            // 2. Optional Album Thumbnail
            if (row.AlbumWrap != null && row.AlbumRaw != null)
            {
                bool showAlbum = props.AlbumSong != null;
                if (row.AlbumWrap.gameObject.activeSelf != showAlbum)
                {
                    row.AlbumWrap.gameObject.SetActive(showAlbum);
                }
                if (showAlbum && props.AlbumSong != null)
                {
                    var song = props.AlbumSong;
                    if (!row.LoadedAlbumHash.HasValue || !row.LoadedAlbumHash.Value.Equals(song.Hash))
                    {
                        row.LoadedAlbumHash = song.Hash;
                        var fallback = V3AssetCache.GetFallbackAlbumTexture(props.FallbackAlbumSeed);
                        if (fallback != null)
                        {
                            row.AlbumRaw.texture = fallback;
                            row.AlbumRaw.uvRect = new Rect(0f, 0f, 1f, 1f);
                            row.AlbumRaw.color = Color.white;
                        }
                        if (_albumCts != null)
                        {
                            row.AlbumRaw.LoadAlbumCover(song, _albumCts.Token, 1f, fallback);
                        }
                    }
                }
                else
                {
                    row.LoadedAlbumHash = null;
                }
            }

            // 3. Optional Emblem (suppressed when AlbumSong is shown so rows stay clean)
            bool hasEmblem = props.AlbumSong == null && !string.IsNullOrWhiteSpace(props.EmblemText);
            if (row.EmblemRt != null && row.EmblemBg != null && row.EmblemTxt != null)
            {
                if (row.EmblemRt.gameObject.activeSelf != hasEmblem)
                {
                    row.EmblemRt.gameObject.SetActive(hasEmblem);
                }
                if (hasEmblem)
                {
                    bool compactBadge = !props.IsCreateActionRow && props.EmblemText!.Length > 2;
                    MaterialLayout.SetLayout(row.EmblemRt, width: compactBadge ? 60f : 48f, height: 48f, flexW: 0f, flexH: 0f);
                    row.EmblemBg.color = props.EmblemBg;
                    row.EmblemTxt.text = props.EmblemText!;
                    row.EmblemTxt.color = props.EmblemTextColor;
                    row.EmblemTxt.enableAutoSizing = compactBadge;
                    if (compactBadge)
                    {
                        row.EmblemTxt.fontSizeMin = 11f;
                        row.EmblemTxt.fontSizeMax = 15f;
                    }
                    else
                    {
                        row.EmblemTxt.fontSize = props.IsCreateActionRow ? 28f : 20f;
                    }
                }
            }

            // 4. Title & Subtitle
            if (!string.Equals(row.TitleTxt.text, props.Title, StringComparison.Ordinal))
            {
                row.TitleTxt.text = props.Title;
            }
            bool hasSub = !string.IsNullOrWhiteSpace(props.Subtitle);
            if (row.SubTxt.gameObject.activeSelf != hasSub)
            {
                row.SubTxt.gameObject.SetActive(hasSub);
            }
            if (hasSub && !string.Equals(row.SubTxt.text, props.Subtitle, StringComparison.Ordinal))
            {
                row.SubTxt.text = props.Subtitle;
            }

            // 5. Optional Middle Metadata Pill
            bool hasMidPill = !string.IsNullOrWhiteSpace(props.MiddlePillText);
            if (row.MidPillRt != null && row.MidPillTxt != null)
            {
                if (row.MidPillRt.gameObject.activeSelf != hasMidPill)
                {
                    row.MidPillRt.gameObject.SetActive(hasMidPill);
                }
                if (hasMidPill)
                {
                    row.MidPillTxt.text = props.MiddlePillText!;
                }
            }

            // 6. Optional Right Cue
            bool hasCue = !string.IsNullOrWhiteSpace(props.RightCueText) ||
                !string.IsNullOrWhiteSpace(props.FocusedRightCueText) ||
                !string.IsNullOrWhiteSpace(props.RightSubCueText);
            if (row.CueWrap != null && row.CueBg != null && row.CueTxt != null && row.CueSubTxt != null)
            {
                if (row.CueWrap.gameObject.activeSelf != hasCue)
                {
                    row.CueWrap.gameObject.SetActive(hasCue);
                }
                if (hasCue)
                {
                    if (row.CueDot != null)
                    {
                        bool hasDot = props.RightCueDotColor.HasValue;
                        if (row.CueDot.gameObject.activeSelf != hasDot)
                        {
                            row.CueDot.gameObject.SetActive(hasDot);
                        }
                        if (hasDot) row.CueDot.color = props.RightCueDotColor!.Value;
                    }

                    row.CueTxt.text = props.RightCueText ?? string.Empty;
                    bool hasCueSub = !string.IsNullOrWhiteSpace(props.RightSubCueText);
                    row.CueSubTxt.gameObject.SetActive(hasCueSub);
                    if (hasCueSub)
                    {
                        row.CueSubTxt.text = props.RightSubCueText!;
                    }
                }
            }
        }

        private void ApplyFocusVisuals(bool scrollToFocused, bool animate = false)
        {
            bool allowTween = animate && !MaterialMotion.ReducedMotion;

            for (int i = 0; i < _rows.Count; i++)
            {
                bool focused = _focusHighlightActive && i == _focusedIndex;
                var row = _rows[i];

                if (allowTween && row.WasFocused.HasValue && row.WasFocused.Value == focused)
                {
                    continue;
                }

                bool rowTransition = allowTween && row.WasFocused.HasValue && row.WasFocused.Value != focused && row.Root.gameObject.activeInHierarchy;
                row.WasFocused = focused;
                row.FocusTween?.Kill();
                row.FocusTween = null;

                var props = row.Props;
                float targetAlpha = focused ? 1f : (props.IsLockedRow ? 0.56f : _options.UnfocusedAlpha);
                Color targetBgColor = focused
                    ? MaterialTokens.FocusSurface
                    : _options.TransparentUnfocusedRows
                        ? Color.clear
                        : props.IsCreateActionRow
                            ? MaterialTokens.WithAlpha(MaterialTokens.SurfaceContainerLow, 0.65f)
                            : MaterialTokens.SurfaceContainerLow;

                row.Bg.SetUniformRadius(focused ? _options.FocusedRowRadius : _options.RowRadius);
                if (focused)
                {
                    row.Bg.SetBorder(0f, Color.clear);
                }
                else
                {
                    row.Bg.SetBorder(
                        props.IsCreateActionRow ? 1.5f : 0f,
                        props.IsCreateActionRow ? MaterialTokens.EmptySeatDashedBorder : Color.clear);
                }

                float targetHeight = focused && (_options.FocusStyle == SpineFocusStyle.SolidCyanPill || _options.FocusedRowHeight > _options.RowHeight)
                    ? _options.FocusedRowHeight
                    : _options.RowHeight;
                MaterialLayout.SetLayout(row.Root, height: targetHeight, flexW: 1f, flexH: 0f);

                float titleSize = focused ? _options.FocusedTitleFontSize : _options.TitleFontSize;
                row.TitleTxt.fontSize = titleSize;
                row.TitleTxt.fontWeight = focused ? FontWeight.Heavy : FontWeight.Bold;
                Color targetTitleColor = focused
                    ? MaterialTokens.OnFocusSurface
                    : _options.TransparentUnfocusedRows
                        ? MaterialTokens.WithAlpha(MaterialTokens.OnSurface, 0.86f)
                        : MaterialTokens.OnSurface;
                MaterialLayout.SetLayout(row.TitleTxt, height: MaterialLayout.SafeLineHeight(titleSize), flexW: 1f, flexH: 0f);

                Color targetSubColor = focused ? MaterialTokens.OnFocusSubtext : MaterialTokens.OnSurfaceVariant;
                row.SubTxt.fontWeight = focused ? FontWeight.SemiBold : FontWeight.Medium;

                bool hasLeadIcon = row.LeadIconImg != null && row.LeadIconWrap != null && row.LeadIconWrap.gameObject.activeSelf;
                Color targetIconColor = focused ? MaterialTokens.OnPrimary : MaterialTokens.OnSurfaceVariant;

                bool hasEmblem = row.EmblemBg != null && row.EmblemTxt != null && row.EmblemRt != null && row.EmblemRt.gameObject.activeSelf;
                Color targetEmblemBg = focused ? MaterialTokens.Primary : props.EmblemBg;
                Color targetEmblemTxt = focused ? MaterialTokens.OnPrimary : props.EmblemTextColor;

                bool hasMidPill = row.MidPillBg != null && row.MidPillTxt != null && row.MidPillRt != null && row.MidPillRt.gameObject.activeSelf;
                Color targetMidBg = MaterialTokens.SurfaceContainerHigh;
                Color targetMidTxt = MaterialTokens.OnSurfaceVariant;
                if (hasMidPill)
                {
                    if (focused)
                    {
                        targetMidBg = MaterialTokens.OnPrimary;
                        targetMidTxt = MaterialTokens.OnPrimaryContainer;
                    }
                    else if (props.MiddlePillHighlighted)
                    {
                        targetMidBg = MaterialTokens.WithAlpha(MaterialTokens.PrimaryContainer, 0.82f);
                        targetMidTxt = MaterialTokens.OnPrimaryContainer;
                    }
                }

                bool showFocusArrow = focused && _options.ShowFocusGoldArrowCta;
                if (row.FocusArrowCta != null && row.FocusArrowCta.gameObject.activeSelf != showFocusArrow)
                {
                    row.FocusArrowCta.DOKill();
                    row.FocusArrowCta.gameObject.SetActive(showFocusArrow);
                    if (showFocusArrow && rowTransition)
                    {
                        row.FocusArrowCta.localScale = new Vector3(0.75f, 0.75f, 1f);
                        row.FocusArrowCta.DOScale(1f, 0.13f)
                            .SetEase(Ease.OutBack)
                            .SetUpdate(true)
                            .SetLink(row.FocusArrowCta.gameObject)
                            .SetTarget(row.FocusArrowCta);
                    }
                    else
                    {
                        row.FocusArrowCta.localScale = Vector3.one;
                    }
                }

                bool showCue = false;
                Color targetCueBg = Color.clear;
                Color targetCueTxt = props.RightCueColor;
                Color targetCueSubTxt = MaterialTokens.OnSurface;
                if (row.CueWrap != null && row.CueBg != null && row.CueTxt != null)
                {
                    if (showFocusArrow)
                    {
                        row.CueWrap.gameObject.SetActive(false);
                    }
                    else
                    {
                        bool hasCue = !string.IsNullOrWhiteSpace(props.RightCueText) ||
                            !string.IsNullOrWhiteSpace(props.FocusedRightCueText) ||
                            !string.IsNullOrWhiteSpace(props.RightSubCueText);
                        row.CueWrap.gameObject.SetActive(hasCue);
                        if (hasCue)
                        {
                            showCue = true;
                            string cueLabel = focused && !string.IsNullOrWhiteSpace(props.FocusedRightCueText)
                                ? props.FocusedRightCueText!
                                : props.RightCueText ?? string.Empty;
                            row.CueTxt.text = cueLabel;

                            if (focused)
                            {
                                bool hadPill = props.RightCueBg.HasValue && props.RightCueBg.Value.a > 0.02f;
                                targetCueBg = hadPill ? MaterialTokens.Primary : Color.clear;
                                targetCueTxt = hadPill ? MaterialTokens.OnPrimary : MaterialTokens.Hex("#8B5700");
                                targetCueSubTxt = MaterialTokens.OnFocusSurface;
                            }
                            else
                            {
                                targetCueBg = props.RightCueBg ?? Color.clear;
                                targetCueTxt = props.RightCueColor;
                                targetCueSubTxt = MaterialTokens.OnSurface;
                            }
                        }
                    }
                }

                if (!rowTransition)
                {
                    row.Group.alpha = targetAlpha;
                    row.Bg.color = targetBgColor;
                    if (row.Bg.UseGradient)
                    {
                        row.Bg.GradientColor = targetBgColor;
                    }
                    if (focused)
                    {
                        row.Bg.SetElevationShadow(28f, -12f, 0.52f, goldGlow: false);
                    }
                    else
                    {
                        row.Bg.ClearShadow();
                    }

                    row.TitleTxt.color = targetTitleColor;
                    row.SubTxt.color = targetSubColor;
                    if (hasLeadIcon) row.LeadIconImg!.color = targetIconColor;
                    if (hasEmblem)
                    {
                        row.EmblemBg!.color = targetEmblemBg;
                        row.EmblemTxt!.color = targetEmblemTxt;
                    }
                    if (hasMidPill)
                    {
                        row.MidPillBg!.color = targetMidBg;
                        row.MidPillTxt!.color = targetMidTxt;
                    }
                    if (showCue)
                    {
                        row.CueBg!.color = targetCueBg;
                        row.CueTxt!.color = targetCueTxt;
                        if (row.CueSubTxt != null) row.CueSubTxt.color = targetCueSubTxt;
                    }
                    continue;
                }

                // Cohesive single-tween 110 ms M3 focus transition (preserving SdfRoundedImage gradients cleanly)
                float startAlpha = row.Group.alpha;
                Color startBg1 = row.Bg.color;
                bool bgHadGradient = row.Bg.UseGradient;
                Color startBg2 = bgHadGradient ? row.Bg.GradientColor : startBg1;
                float startShadowAlpha = row.Bg.ShadowAlpha;
                float targetShadowAlpha = focused ? 0.52f : 0f;
                if (focused)
                {
                    row.Bg.SetElevationShadow(28f, -12f, startShadowAlpha, goldGlow: false);
                }

                Color startTitleCol = row.TitleTxt.color;
                Color startSubCol = row.SubTxt.color;
                Color startIconCol = hasLeadIcon ? row.LeadIconImg!.color : targetIconColor;
                Color startEmbBg = hasEmblem ? row.EmblemBg!.color : targetEmblemBg;
                Color startEmbTxt = hasEmblem ? row.EmblemTxt!.color : targetEmblemTxt;
                Color startMidBg = hasMidPill ? row.MidPillBg!.color : targetMidBg;
                Color startMidTxt = hasMidPill ? row.MidPillTxt!.color : targetMidTxt;
                Color startCueBg = showCue ? row.CueBg!.color : targetCueBg;
                Color startCueTxt = showCue ? row.CueTxt!.color : targetCueTxt;
                Color startCueSub = showCue && row.CueSubTxt != null ? row.CueSubTxt.color : targetCueSubTxt;

                row.FocusTween = DOTween.To(
                        () => 0f,
                        t =>
                        {
                            row.Group.alpha = Mathf.Lerp(startAlpha, targetAlpha, t);
                            row.Bg.color = Color.LerpUnclamped(startBg1, targetBgColor, t);
                            if (bgHadGradient)
                            {
                                row.Bg.GradientColor = Color.LerpUnclamped(startBg2, targetBgColor, t);
                            }
                            row.Bg.ShadowAlpha = Mathf.Lerp(startShadowAlpha, targetShadowAlpha, t);

                            row.TitleTxt.color = Color.LerpUnclamped(startTitleCol, targetTitleColor, t);
                            row.SubTxt.color = Color.LerpUnclamped(startSubCol, targetSubColor, t);
                            if (hasLeadIcon && row.LeadIconImg != null)
                            {
                                row.LeadIconImg.color = Color.LerpUnclamped(startIconCol, targetIconColor, t);
                            }
                            if (hasEmblem && row.EmblemBg != null && row.EmblemTxt != null)
                            {
                                row.EmblemBg.color = Color.LerpUnclamped(startEmbBg, targetEmblemBg, t);
                                row.EmblemTxt.color = Color.LerpUnclamped(startEmbTxt, targetEmblemTxt, t);
                            }
                            if (hasMidPill && row.MidPillBg != null && row.MidPillTxt != null)
                            {
                                row.MidPillBg.color = Color.LerpUnclamped(startMidBg, targetMidBg, t);
                                row.MidPillTxt.color = Color.LerpUnclamped(startMidTxt, targetMidTxt, t);
                            }
                            if (showCue && row.CueBg != null && row.CueTxt != null)
                            {
                                row.CueBg.color = Color.LerpUnclamped(startCueBg, targetCueBg, t);
                                row.CueTxt.color = Color.LerpUnclamped(startCueTxt, targetCueTxt, t);
                                if (row.CueSubTxt != null)
                                {
                                    row.CueSubTxt.color = Color.LerpUnclamped(startCueSub, targetCueSubTxt, t);
                                }
                            }
                        },
                        1f,
                        MaterialMotion.FocusTransitionSeconds)
                    .SetEase(Ease.OutCubic)
                    .SetUpdate(true)
                    .SetLink(row.Root.gameObject)
                    .OnComplete(() =>
                    {
                        row.FocusTween = null;
                        if (!focused && row.Bg != null)
                        {
                            row.Bg.ClearShadow();
                        }
                    })
                    .OnKill(() => row.FocusTween = null);
            }

            if (scrollToFocused && _scroll != null && _focusedIndex >= 0 && _focusedIndex < _rows.Count)
            {
                MaterialLayout.ScrollIntoView(_scroll, _rows[_focusedIndex].Root);
            }
        }
    }
}
