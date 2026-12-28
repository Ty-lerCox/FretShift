#nullable enable
using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using YARG.Helpers.Extensions;

namespace YARG.UI.Material10Ft
{
    public readonly struct RosterChipItem
    {
        public readonly string DisplayName;
        public readonly string RoleOrBadgeText;
        public readonly Color AccentColor;

        public RosterChipItem(string displayName, string roleOrBadgeText, Color accentColor)
        {
            DisplayName = displayName;
            RoleOrBadgeText = roleOrBadgeText;
            AccentColor = accentColor;
        }
    }

    public sealed class RosterChipGridProps
    {
        public string HeaderLabel = "BAND ROSTER";
        public IReadOnlyList<RosterChipItem> Members = Array.Empty<RosterChipItem>();
        public string EmptyMessage = "Solo crew — seat extra players at Main Menu to grow your Band Roster.";
    }

    /// <summary>
    /// Reusable horizontal Band Roster member chip strip rendered in tonal dark wells (Screen 02b).
    /// </summary>
    public sealed class RosterChipGrid : UiComponent<RosterChipGridProps>
    {
        private TextMeshProUGUI _headerTxt = null!;
        private RectTransform _rowHost = null!;

        protected override void OnMount(RectTransform root)
        {
            MaterialLayout.SetLayout(root, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(root, spacing: 8f, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            _headerTxt = MaterialLayout.CreateText(root, "BAND ROSTER", MaterialTokens.TypeFloor, MaterialTokens.TextMuted, FontWeight.Bold, uppercase: true, allowOverflow: true);
            _headerTxt.characterSpacing = 1.6f;
            MaterialLayout.SetLayout(_headerTxt, height: 18f, flexW: 1f, flexH: 0f);

            _rowHost = MaterialLayout.CreateChild(root, "ChipsRow");
            MaterialLayout.SetLayout(_rowHost, height: 62f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(_rowHost, spacing: 10f, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: true);
        }

        protected override void OnBind(RosterChipGridProps props)
        {
            _headerTxt.text = props.HeaderLabel;
            _rowHost.DestroyChildren();

            if (props.Members.Count == 0)
            {
                var empty = MaterialLayout.CreatePanel(_rowHost, "EmptyRoster", MaterialTokens.BgWell, radius: 11);
                MaterialLayout.SetLayout(empty, flexW: 1f, flexH: 1f);
                MaterialLayout.AddHLayout(empty, padding: new RectOffset(16, 16, 0, 0), align: TextAnchor.MiddleLeft);
                var txt = MaterialLayout.CreateText(empty, props.EmptyMessage, 14f, MaterialTokens.TextSecondary, FontWeight.Medium);
                MaterialLayout.SetLayout(txt, height: 22f, flexW: 1f, flexH: 0f);
                return;
            }

            int count = Mathf.Min(4, props.Members.Count);
            for (int i = 0; i < count; i++)
            {
                var m = props.Members[i];
                var chip = MaterialLayout.CreatePanel(_rowHost, $"Member_{i}", MaterialTokens.BgWell, radius: 11);
                MaterialLayout.SetLayout(chip, flexW: 1f, flexH: 1f);
                MaterialLayout.AddVLayout(chip, spacing: 2f, padding: new RectOffset(14, 14, 10, 10), align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: false);

                var name = MaterialLayout.CreateText(chip, m.DisplayName, 16f, MaterialTokens.TextPrimary, FontWeight.Heavy);
                MaterialLayout.SetLayout(name, height: 22f, flexW: 1f, flexH: 0f);

                var sub = MaterialLayout.CreateText(chip, m.RoleOrBadgeText, 13f, m.AccentColor, FontWeight.SemiBold);
                MaterialLayout.SetLayout(sub, height: 18f, flexW: 1f, flexH: 0f);
            }
        }
    }
}
