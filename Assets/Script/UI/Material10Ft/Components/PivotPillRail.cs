#nullable enable
using System;
using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace YARG.UI.Material10Ft
{
    public readonly struct PivotPillItem
    {
        public readonly string Id;
        public readonly string Label;
        public readonly string? CountText;
        public readonly Color? LeadingDotColor;

        public PivotPillItem(string id, string label, string? countText = null, Color? leadingDotColor = null)
        {
            Id = id;
            Label = label;
            CountText = countText;
            LeadingDotColor = leadingDotColor;
        }
    }

    public sealed class PivotPillRailProps
    {
        public IReadOnlyList<PivotPillItem> Items = Array.Empty<PivotPillItem>();
        public string ActiveId = string.Empty;
        public bool ShowBlueFretIndicator = true;
        public bool InvertedActiveFill = false;
        public string? RightHintText;
    }

    /// <summary>
    /// M3 Expressive Connected Button Group category / filter pivot strip (<c>9999px 8px 8px 9999px</c>).
    /// Shared across Quickplay Filters, Band Tour Hub Era/Category tabs, Account Hub, and Gear Shop Studio.
    /// </summary>
    public sealed class PivotPillRail : UiComponent<PivotPillRailProps>
    {
        private sealed class PillSlot
        {
            public RectTransform Root = null!;
            public SdfRoundedImage Bg = null!;
            public RectTransform DotRt = null!;
            public Image DotImg = null!;
            public TextMeshProUGUI LabelTxt = null!;
            public string CapturedId = string.Empty;
        }

        private readonly int _padX;
        private readonly float _pillHeight;
        private readonly List<PillSlot> _pillPool = new();
        private RectTransform _tabsHost = null!;
        private RectTransform _blueDotWrap = null!;
        private TextMeshProUGUI _rightHint = null!;
        private string? _lastActiveId;
        private bool _hasBoundOnce;

        public event Action<string>? TabSelected;

        public PivotPillRail(int padX = 36, float pillHeight = 42f)
        {
            _padX = padX;
            _pillHeight = pillHeight;
        }

        protected override void OnMount(RectTransform root)
        {
            MaterialLayout.SetLayout(root, flexW: 1f, flexH: 1f);
            MaterialLayout.AddHLayout(
                root,
                spacing: 12f,
                padding: new RectOffset(_padX, _padX, 0, 0),
                align: TextAnchor.MiddleLeft);

            _blueDotWrap = MaterialLayout.CreateChild(root, "BlueIndicator");
            MaterialLayout.SetLayout(_blueDotWrap, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(_blueDotWrap, padding: new RectOffset(0, 4, 0, 0), align: TextAnchor.MiddleCenter);
            MaterialLayout.CreateFretPromptBadge(_blueDotWrap, FretPromptKind.Blue, size: 24f);

            _tabsHost = MaterialLayout.CreateChild(root, "ConnectedTabsHost");
            MaterialLayout.SetLayout(_tabsHost, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(_tabsHost, spacing: 4f, align: TextAnchor.MiddleLeft);

            MaterialLayout.CreateSpacer(root, flexW: true);

            _rightHint = MaterialLayout.CreateText(
                root,
                string.Empty,
                14f,
                MaterialTokens.OnSurfaceVariant,
                FontWeight.Medium,
                TextAlignmentOptions.MidlineRight,
                uppercase: false,
                allowOverflow: true);
            MaterialLayout.SetLayout(_rightHint, height: 22f, flexW: 0f, flexH: 0f);
        }

        protected override void OnBind(PivotPillRailProps props)
        {
            if (_blueDotWrap.gameObject.activeSelf != props.ShowBlueFretIndicator)
            {
                _blueDotWrap.gameObject.SetActive(props.ShowBlueFretIndicator);
            }

            int count = props.Items.Count;
            while (_pillPool.Count < count)
            {
                int slotIdx = _pillPool.Count;
                var sdf = MaterialLayout.CreateSdfSurface(
                    _tabsHost,
                    $"Tab_{slotIdx}",
                    MaterialTokens.SurfaceContainer,
                    radius: MaterialTokens.RadiusFullPill,
                    raycastTarget: true);
                var pill = sdf.rectTransform;
                MaterialLayout.SetLayout(pill, height: _pillHeight, flexW: 0f, flexH: 0f);
                MaterialLayout.AddHLayout(pill, spacing: 8f, padding: new RectOffset(20, 20, 0, 0), align: TextAnchor.MiddleCenter);

                var dotRt = MaterialLayout.CreateStatusDot(pill, MaterialTokens.Primary, size: 7f);
                var lbl = MaterialLayout.CreateText(
                    pill,
                    string.Empty,
                    15f,
                    MaterialTokens.OnSurfaceVariant,
                    FontWeight.SemiBold,
                    TextAlignmentOptions.Center,
                    allowOverflow: true);
                MaterialLayout.SetLayout(lbl, height: 22f, flexW: 0f, flexH: 0f);

                var slot = new PillSlot
                {
                    Root = pill,
                    Bg = sdf,
                    DotRt = dotRt,
                    DotImg = dotRt.GetComponent<Image>(),
                    LabelTxt = lbl,
                };
                MaterialLayout.MakeInteractive(pill, () => TabSelected?.Invoke(slot.CapturedId));
                _pillPool.Add(slot);
            }

            bool animateSwitch = _hasBoundOnce &&
                !string.Equals(_lastActiveId, props.ActiveId, StringComparison.OrdinalIgnoreCase) &&
                _tabsHost.gameObject.activeInHierarchy &&
                !MaterialMotion.ReducedMotion;
            _hasBoundOnce = true;
            _lastActiveId = props.ActiveId;
            float fadeDur = animateSwitch ? MaterialMotion.TabCrossfadeSeconds : 0f;

            for (int i = 0; i < _pillPool.Count; i++)
            {
                var slot = _pillPool[i];
                if (i < count)
                {
                    var item = props.Items[i];
                    bool active = string.Equals(item.Id, props.ActiveId, StringComparison.OrdinalIgnoreCase);

                    ConnectedSegment seg = count == 1
                        ? ConnectedSegment.Single
                        : i == 0
                            ? ConnectedSegment.Left
                            : i == count - 1
                                ? ConnectedSegment.Right
                                : ConnectedSegment.Middle;
                    slot.Bg.SetConnectedSegmentRadius(seg, MaterialTokens.RadiusConnectedInner, 9999f);

                    Color bg = active
                        ? (props.InvertedActiveFill ? MaterialTokens.FocusSurface : MaterialTokens.PrimaryContainer)
                        : MaterialTokens.SurfaceContainer;
                    Color labelColor = active
                        ? (props.InvertedActiveFill ? MaterialTokens.OnFocusSurface : MaterialTokens.OnPrimaryContainer)
                        : MaterialTokens.OnSurfaceVariant;
                    string countHex = active
                        ? (props.InvertedActiveFill ? "#4A453F" : "#F5BC4E")
                        : "#8E887E";

                    if (!slot.Root.gameObject.activeSelf) slot.Root.gameObject.SetActive(true);
                    slot.CapturedId = item.Id;
                    MaterialMotion.TweenSdfColor(slot.Bg, bg, fadeDur, Ease.OutQuad);

                    bool hasDot = item.LeadingDotColor.HasValue;
                    if (slot.DotRt.gameObject.activeSelf != hasDot) slot.DotRt.gameObject.SetActive(hasDot);
                    if (hasDot)
                    {
                        Color dotCol = active
                            ? (props.InvertedActiveFill ? MaterialTokens.OnFocusSurface : MaterialTokens.Primary)
                            : item.LeadingDotColor!.Value;
                        MaterialMotion.TweenGraphicColor(slot.DotImg, dotCol, fadeDur, Ease.OutQuad);
                    }

                    string text = !string.IsNullOrWhiteSpace(item.CountText)
                        ? $"{item.Label}  <size=92%><color={countHex}>{item.CountText}</color></size>"
                        : item.Label;
                    if (!string.Equals(slot.LabelTxt.text, text, StringComparison.Ordinal))
                    {
                        slot.LabelTxt.text = text;
                    }
                    MaterialMotion.TweenGraphicColor(slot.LabelTxt, labelColor, fadeDur, Ease.OutQuad);
                    slot.LabelTxt.fontWeight = active ? FontWeight.Heavy : FontWeight.SemiBold;

                    if (animateSwitch && active)
                    {
                        MaterialMotion.PulsePill(slot.Root);
                    }
                }
                else if (slot.Root.gameObject.activeSelf)
                {
                    slot.Bg.DOKill();
                    slot.LabelTxt.DOKill();
                    slot.Root.DOKill();
                    slot.Root.localScale = Vector3.one;
                    slot.Root.gameObject.SetActive(false);
                }
            }

            bool hasHint = !string.IsNullOrWhiteSpace(props.RightHintText);
            if (_rightHint.gameObject.activeSelf != hasHint)
            {
                _rightHint.gameObject.SetActive(hasHint);
            }
            if (hasHint && !string.Equals(_rightHint.text, props.RightHintText, StringComparison.Ordinal))
            {
                _rightHint.text = props.RightHintText!;
            }
        }
    }
}
