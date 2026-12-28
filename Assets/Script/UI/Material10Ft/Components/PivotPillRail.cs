#nullable enable
using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using YARG.Helpers.Extensions;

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
        public string? RightHintText;
    }

    /// <summary>
    /// Reusable horizontal [BLUE] category / campaign pivot pill strip (46px).
    /// Shared across Band Tour Hub (03b), Account Hub Mastery Tracks (04), and Gear Shop Categories (05).
    /// </summary>
    public sealed class PivotPillRail : UiComponent<PivotPillRailProps>
    {
        private sealed class PillSlot
        {
            public RectTransform Root = null!;
            public Image Bg = null!;
            public RectTransform DotRt = null!;
            public Image DotImg = null!;
            public TextMeshProUGUI LabelTxt = null!;
            public string CapturedId = string.Empty;
        }

        private readonly int _padX;
        private readonly List<PillSlot> _pillPool = new();
        private RectTransform _tabsHost = null!;
        private RectTransform _blueDotWrap = null!;
        private TextMeshProUGUI _rightHint = null!;

        public event Action<string>? TabSelected;

        public PivotPillRail(int padX = 36)
        {
            _padX = padX;
        }

        protected override void OnMount(RectTransform root)
        {
            MaterialLayout.SetLayout(root, flexW: 1f, flexH: 1f);
            MaterialLayout.AddHLayout(
                root,
                spacing: 10f,
                padding: new RectOffset(_padX, _padX, 0, 0),
                align: TextAnchor.MiddleLeft);

            _tabsHost = MaterialLayout.CreateChild(root, "TabsHost");
            MaterialLayout.SetLayout(_tabsHost, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(_tabsHost, spacing: 8f, align: TextAnchor.MiddleLeft);

            _blueDotWrap = MaterialLayout.CreateChild(_tabsHost, "BlueIndicator");
            MaterialLayout.SetLayout(_blueDotWrap, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(_blueDotWrap, padding: new RectOffset(0, 6, 0, 0), align: TextAnchor.MiddleCenter);
            MaterialLayout.CreateFretDot(_blueDotWrap, MaterialTokens.Blue, width: 18f, height: 11f);

            MaterialLayout.CreateSpacer(root, flexW: true);

            _rightHint = MaterialLayout.CreateText(
                root,
                string.Empty,
                13f,
                MaterialTokens.TextMuted,
                FontWeight.SemiBold,
                TextAlignmentOptions.MidlineRight,
                uppercase: true,
                allowOverflow: true);
            _rightHint.characterSpacing = 1.4f;
            MaterialLayout.SetLayout(_rightHint, height: 20f, flexW: 0f, flexH: 0f);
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
                var pill = MaterialLayout.CreatePanel(
                    _tabsHost,
                    $"Tab_{slotIdx}",
                    MaterialTokens.BgChipIdle,
                    radius: 17,
                    raycastTarget: true);
                MaterialLayout.SetLayout(pill, height: 34f, flexW: 0f, flexH: 0f);
                MaterialLayout.AddHLayout(pill, spacing: 7f, padding: new RectOffset(15, 15, 0, 0), align: TextAnchor.MiddleCenter);

                var dotRt = MaterialLayout.CreateStatusDot(pill, MaterialTokens.Cyan, size: 7f);
                var lbl = MaterialLayout.CreateText(
                    pill,
                    string.Empty,
                    14f,
                    MaterialTokens.TextSecondary,
                    FontWeight.SemiBold,
                    TextAlignmentOptions.Center,
                    allowOverflow: true);
                MaterialLayout.SetLayout(lbl, height: 22f, flexW: 0f, flexH: 0f);

                var slot = new PillSlot
                {
                    Root = pill,
                    Bg = pill.GetComponent<Image>(),
                    DotRt = dotRt,
                    DotImg = dotRt.GetComponent<Image>(),
                    LabelTxt = lbl,
                };
                MaterialLayout.MakeInteractive(pill, () => TabSelected?.Invoke(slot.CapturedId));
                _pillPool.Add(slot);
            }

            for (int i = 0; i < _pillPool.Count; i++)
            {
                var slot = _pillPool[i];
                if (i < count)
                {
                    var item = props.Items[i];
                    bool active = string.Equals(item.Id, props.ActiveId, StringComparison.OrdinalIgnoreCase);
                    Color bg = active ? MaterialTokens.Cyan : MaterialTokens.BgChipIdle;
                    Color labelColor = active ? MaterialTokens.CyanDarkText : MaterialTokens.TextSecondary;
                    string countHex = active ? "#04131E" : "#64748B";

                    if (!slot.Root.gameObject.activeSelf) slot.Root.gameObject.SetActive(true);
                    slot.CapturedId = item.Id;
                    slot.Bg.color = bg;

                    bool hasDot = item.LeadingDotColor.HasValue;
                    if (slot.DotRt.gameObject.activeSelf != hasDot) slot.DotRt.gameObject.SetActive(hasDot);
                    if (hasDot)
                    {
                        slot.DotImg.color = active ? MaterialTokens.CyanDarkText : item.LeadingDotColor!.Value;
                    }

                    string text = !string.IsNullOrWhiteSpace(item.CountText)
                        ? $"{item.Label}  <size=92%><color={countHex}>{item.CountText}</color></size>"
                        : item.Label;
                    if (!string.Equals(slot.LabelTxt.text, text, StringComparison.Ordinal))
                    {
                        slot.LabelTxt.text = text;
                    }
                    slot.LabelTxt.color = labelColor;
                    slot.LabelTxt.fontWeight = active ? FontWeight.Heavy : FontWeight.SemiBold;
                }
                else if (slot.Root.gameObject.activeSelf)
                {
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
