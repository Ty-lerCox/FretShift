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
        public string HeaderLabel = "Band Lineup · Split Personal & Shared Career";
        public IReadOnlyList<RosterChipItem> Members = Array.Empty<RosterChipItem>();
        public string EmptyMessage = "Solo crew · Seat extra players at Main Menu to grow your Band Roster.";
    }

    /// <summary>
    /// Reusable horizontal 4-member Band Lineup card grid (V3-02 Select Your Band).
    /// </summary>
    public sealed class RosterChipGrid : UiComponent<RosterChipGridProps>
    {
        private TextMeshProUGUI _headerTxt = null!;
        private RectTransform _rowHost = null!;

        protected override void OnMount(RectTransform root)
        {
            MaterialLayout.SetLayout(root, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(root, spacing: 10f, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            _headerTxt = MaterialLayout.CreateText(root, "Band Lineup", MaterialTokens.TypeEyebrow, MaterialTokens.OnSurfaceVariant, FontWeight.Bold, uppercase: true, allowOverflow: true);
            _headerTxt.characterSpacing = 1.1f;
            MaterialLayout.SetLayout(_headerTxt, height: 18f, flexW: 1f, flexH: 0f);

            _rowHost = MaterialLayout.CreateChild(root, "ChipsRow");
            MaterialLayout.SetLayout(_rowHost, height: 112f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(_rowHost, spacing: 14f, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: true);
        }

        protected override void OnBind(RosterChipGridProps props)
        {
            _headerTxt.text = props.HeaderLabel;
            _rowHost.DestroyChildren();

            if (props.Members.Count == 0)
            {
                var empty = MaterialLayout.CreateSdfSurface(_rowHost, "EmptyRoster", MaterialTokens.SurfaceContainer, radius: 22f).rectTransform;
                MaterialLayout.SetLayout(empty, flexW: 1f, flexH: 1f);
                MaterialLayout.AddHLayout(empty, padding: new RectOffset(20, 20, 0, 0), align: TextAnchor.MiddleLeft);
                var txt = MaterialLayout.CreateText(empty, props.EmptyMessage, 15f, MaterialTokens.OnSurfaceVariant, FontWeight.Medium);
                MaterialLayout.SetLayout(txt, height: 22f, flexW: 1f, flexH: 0f);
                return;
            }

            int count = Mathf.Min(4, props.Members.Count);
            for (int i = 0; i < count; i++)
            {
                var m = props.Members[i];
                bool isLeader = i == 0;
                var chip = MaterialLayout.CreateSdfSurface(_rowHost, $"Member_{i}", MaterialTokens.SurfaceContainer, radius: 22f).rectTransform;
                MaterialLayout.SetLayout(chip, width: 100f, flexW: 1f, flexH: 1f);
                MaterialLayout.AddHLayout(chip, spacing: 16f, padding: new RectOffset(20, 20, 14, 14), align: TextAnchor.MiddleLeft, expandWidth: false, expandHeight: false);

                var av = MaterialLayout.CreateSdfPill(
                    chip,
                    "Avatar",
                    isLeader ? MaterialTokens.PrimaryContainer : MaterialTokens.SurfaceContainerHigh).rectTransform;
                MaterialLayout.SetLayout(av, width: 48f, height: 48f, flexW: 0f, flexH: 0f);
                MaterialLayout.AddHLayout(av, align: TextAnchor.MiddleCenter, expandWidth: true, expandHeight: true);
                string initial = !string.IsNullOrWhiteSpace(m.DisplayName)
                    ? m.DisplayName.Trim()[..1].ToUpperInvariant()
                    : "P";
                var avTxt = MaterialLayout.CreateDisplayText(
                    av,
                    initial,
                    20f,
                    isLeader ? MaterialTokens.OnPrimaryContainer : MaterialTokens.Primary,
                    FontWeight.Heavy,
                    TextAlignmentOptions.Center,
                    allowOverflow: true);
                MaterialLayout.SetLayout(avTxt, flexW: 1f, flexH: 1f);

                var textCol = MaterialLayout.CreateChild(chip, "MemberTextCol");
                MaterialLayout.SetLayout(textCol, flexW: 1f, flexH: 0f, minW: 0f);
                MaterialLayout.AddVLayout(textCol, spacing: 3f, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: false);

                var name = MaterialLayout.CreateText(textCol, m.DisplayName, 17f, MaterialTokens.OnSurface, FontWeight.Bold);
                MaterialLayout.SetLayout(name, height: 24f, flexW: 1f, flexH: 0f);

                var sub = MaterialLayout.CreateText(textCol, m.RoleOrBadgeText, 13.5f, MaterialTokens.OnSurfaceVariant, FontWeight.Medium);
                MaterialLayout.SetLayout(sub, height: 19f, flexW: 1f, flexH: 0f);
            }
        }
    }
}
