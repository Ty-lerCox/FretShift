#nullable enable
using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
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
        private readonly int _padX;
        private RectTransform _tabsHost = null!;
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
            _tabsHost.DestroyChildren();

            if (props.ShowBlueFretIndicator)
            {
                var dotWrap = MaterialLayout.CreateChild(_tabsHost, "BlueIndicator");
                MaterialLayout.SetLayout(dotWrap, flexW: 0f, flexH: 0f);
                MaterialLayout.AddHLayout(dotWrap, padding: new RectOffset(0, 6, 0, 0), align: TextAnchor.MiddleCenter);
                MaterialLayout.CreateFretDot(dotWrap, MaterialTokens.Blue, width: 18f, height: 11f);
            }

            foreach (var item in props.Items)
            {
                bool active = string.Equals(item.Id, props.ActiveId, StringComparison.OrdinalIgnoreCase);
                Color bg = active ? MaterialTokens.Cyan : MaterialTokens.BgChipIdle;
                Color labelColor = active ? MaterialTokens.CyanDarkText : MaterialTokens.TextSecondary;
                string countHex = active ? "#04131E" : "#64748B";

                var pill = MaterialLayout.CreatePanel(
                    _tabsHost,
                    $"Tab_{item.Id}",
                    bg,
                    radius: 17,
                    raycastTarget: true);
                MaterialLayout.SetLayout(pill, height: 34f, flexW: 0f, flexH: 0f);
                MaterialLayout.AddHLayout(pill, spacing: 7f, padding: new RectOffset(15, 15, 0, 0), align: TextAnchor.MiddleCenter);

                if (item.LeadingDotColor.HasValue)
                {
                    Color dotCol = active ? MaterialTokens.CyanDarkText : item.LeadingDotColor.Value;
                    MaterialLayout.CreateStatusDot(pill, dotCol, size: 7f);
                }

                string text = !string.IsNullOrWhiteSpace(item.CountText)
                    ? $"{item.Label}  <size=92%><color={countHex}>{item.CountText}</color></size>"
                    : item.Label;

                var lbl = MaterialLayout.CreateText(
                    pill,
                    text,
                    14f,
                    labelColor,
                    active ? FontWeight.Heavy : FontWeight.SemiBold,
                    TextAlignmentOptions.Center,
                    allowOverflow: true);
                MaterialLayout.SetLayout(lbl, height: 22f, flexW: 0f, flexH: 0f);

                string capturedId = item.Id;
                MaterialLayout.MakeInteractive(pill, () => TabSelected?.Invoke(capturedId));
            }

            bool hasHint = !string.IsNullOrWhiteSpace(props.RightHintText);
            _rightHint.gameObject.SetActive(hasHint);
            if (hasHint)
            {
                _rightHint.text = props.RightHintText!;
            }
        }
    }
}
