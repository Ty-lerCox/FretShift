#nullable enable
using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using YARG.Helpers.Extensions;

namespace YARG.UI.Material10Ft
{
    public enum SetlistRowState
    {
        Ready,
        Substituted,
        SwitchInstrument,
        NotInstalled,
    }

    public readonly struct ExceptionSetlistRowProps
    {
        public readonly int SlotIndex;
        public readonly string SongTitle;
        public readonly string ArtistText;
        public readonly SetlistRowState State;
        public readonly string? IssueTitle;
        public readonly string? IssueSubtitle;

        public ExceptionSetlistRowProps(
            int slotIndex,
            string songTitle,
            string artistText,
            SetlistRowState state,
            string? issueTitle = null,
            string? issueSubtitle = null)
        {
            SlotIndex = slotIndex;
            SongTitle = songTitle;
            ArtistText = artistText;
            State = state;
            IssueTitle = issueTitle;
            IssueSubtitle = issueSubtitle;
        }
    }

    public sealed class ExceptionSetlistProps
    {
        public string HeaderLeft = "SETLIST";
        public string? HeaderAttentionRight;
        public Color HeaderAttentionColor = MaterialTokens.AmberSoft;
        public IReadOnlyList<ExceptionSetlistRowProps> Rows = Array.Empty<ExceptionSetlistRowProps>();
    }

    /// <summary>
    /// Calm "Exception-Only" Setlist Container (Screen 03b):
    /// Ready/installed tracks stay visually silent (quiet ✓), while Switch Instrument (amber)
    /// and Not Installed (crimson) exceptions stand out instantly via a 4px left-edge bar and subtle tint.
    /// Clicking any row fires <see cref="SlotClicked"/> to jump directly to the inline song swapper.
    /// </summary>
    public sealed class ExceptionSetlistView : UiComponent<ExceptionSetlistProps>
    {
        private TextMeshProUGUI _headLeft = null!;
        private TextMeshProUGUI _headRight = null!;
        private RectTransform _panel = null!;

        public event Action<int>? SlotClicked;

        protected override void OnMount(RectTransform root)
        {
            MaterialLayout.SetLayout(root, flexW: 1f, flexH: 1f, minH: 0f);
            MaterialLayout.AddVLayout(root, spacing: 8f, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: false);

            var headRow = MaterialLayout.CreateChild(root, "SetlistHeader");
            MaterialLayout.SetLayout(headRow, height: 22f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(headRow, spacing: 12f, padding: new RectOffset(4, 4, 0, 0), align: TextAnchor.MiddleLeft);

            _headLeft = MaterialLayout.CreateText(headRow, "SETLIST", MaterialTokens.TypeFloor, MaterialTokens.TextMuted, FontWeight.Bold, uppercase: true, allowOverflow: true);
            _headLeft.characterSpacing = 1.8f;
            MaterialLayout.SetLayout(_headLeft, height: 20f, flexW: 1f, flexH: 0f);

            _headRight = MaterialLayout.CreateText(headRow, string.Empty, 14f, MaterialTokens.AmberSoft, FontWeight.SemiBold, TextAlignmentOptions.MidlineRight, allowOverflow: true);
            MaterialLayout.SetLayout(_headRight, height: 20f, flexW: 0f, flexH: 0f);

            _panel = MaterialLayout.CreatePanel(root, "SetlistWell", MaterialTokens.Hex("#090E1A", 0.78f), radius: 16);
            MaterialLayout.SetLayout(_panel, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(_panel, spacing: 0f, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);
            _panel.gameObject.AddComponent<RectMask2D>();
        }

        protected override void OnBind(ExceptionSetlistProps props)
        {
            _headLeft.text = props.HeaderLeft;

            bool hasAttn = !string.IsNullOrWhiteSpace(props.HeaderAttentionRight);
            _headRight.gameObject.SetActive(hasAttn);
            if (hasAttn)
            {
                _headRight.text = props.HeaderAttentionRight!;
                _headRight.color = props.HeaderAttentionColor;
            }

            _panel.DestroyChildren();

            string check = MaterialTokens.CheckGlyph();
            float rowHeight = props.Rows.Count >= 5 ? 54f : 62f;

            for (int i = 0; i < props.Rows.Count; i++)
            {
                var r = props.Rows[i];
                bool isWarn = r.State == SetlistRowState.SwitchInstrument;
                bool isMiss = r.State == SetlistRowState.NotInstalled;
                bool isSub = r.State == SetlistRowState.Substituted;

                Color rowBg = isWarn
                    ? MaterialTokens.WithAlpha(MaterialTokens.Amber, 0.085f)
                    : isMiss
                        ? MaterialTokens.WithAlpha(MaterialTokens.Crimson, 0.095f)
                        : Color.clear;

                var rowRt = MaterialLayout.CreatePanel(_panel, $"SetlistRow_{i}", rowBg, radius: 0, raycastTarget: true);
                MaterialLayout.SetLayout(rowRt, height: rowHeight, flexW: 1f, flexH: 0f);

                if (isWarn)
                {
                    MaterialLayout.AddLeftEdgeBar(rowRt, width: 4f, MaterialTokens.Amber, "WarnEdge");
                }
                else if (isMiss)
                {
                    MaterialLayout.AddLeftEdgeBar(rowRt, width: 4f, MaterialTokens.Crimson, "MissEdge");
                }
                else if (isSub)
                {
                    MaterialLayout.AddLeftEdgeBar(rowRt, width: 4f, MaterialTokens.Cyan, "SubEdge");
                }

                MaterialLayout.AddHLayout(rowRt, spacing: 14f, padding: new RectOffset(20, 20, 0, 0), align: TextAnchor.MiddleLeft);

                // Slot Number
                Color numCol = isWarn ? MaterialTokens.AmberSoft : isMiss ? MaterialTokens.CrimsonSoft : isSub ? MaterialTokens.Cyan : MaterialTokens.TextMuted;
                var numTxt = MaterialLayout.CreateText(rowRt, $"{r.SlotIndex + 1:00}", 15f, numCol, FontWeight.Bold, allowOverflow: true);
                MaterialLayout.SetLayout(numTxt, width: 30f, height: 22f, flexW: 0f, flexH: 0f);

                // Song Title + Artist inline
                string songRich = !string.IsNullOrWhiteSpace(r.ArtistText)
                    ? $"<b>{r.SongTitle}</b>  <size=84%><color=#A6B5C9>{r.ArtistText}</color></size>"
                    : $"<b>{r.SongTitle}</b>";
                var songTxt = MaterialLayout.CreateText(rowRt, songRich, 18f, MaterialTokens.TextBright, FontWeight.Bold);
                MaterialLayout.SetLayout(songTxt, height: 26f, flexW: 1f, flexH: 0f);

                // Right State Indicator (Silent check vs clear 2-line exception)
                if (isWarn || isMiss)
                {
                    var issueCol = MaterialLayout.CreateChild(rowRt, "IssueStack");
                    MaterialLayout.SetLayout(issueCol, flexW: 0f, flexH: 0f);
                    MaterialLayout.AddVLayout(issueCol, spacing: 2f, align: TextAnchor.MiddleRight, expandWidth: false, expandHeight: false);

                    var lbl = MaterialLayout.CreateText(
                        issueCol,
                        r.IssueTitle ?? (isWarn ? "Switch Instrument" : "Not Installed"),
                        14f,
                        isWarn ? MaterialTokens.AmberSoft : MaterialTokens.CrimsonSoft,
                        FontWeight.Bold,
                        TextAlignmentOptions.MidlineRight,
                        allowOverflow: true);
                    MaterialLayout.SetLayout(lbl, height: 18f, flexW: 0f, flexH: 0f);

                    if (!string.IsNullOrWhiteSpace(r.IssueSubtitle))
                    {
                        var sub = MaterialLayout.CreateText(
                            issueCol,
                            r.IssueSubtitle!,
                            13f,
                            MaterialTokens.TextSecondary,
                            FontWeight.Regular,
                            TextAlignmentOptions.MidlineRight,
                            allowOverflow: true);
                        MaterialLayout.SetLayout(sub, height: 17f, flexW: 0f, flexH: 0f);
                    }
                }
                else if (isSub)
                {
                    var subWrap = MaterialLayout.CreateChild(rowRt, "SwappedBadge");
                    MaterialLayout.SetLayout(subWrap, flexW: 0f, flexH: 0f);
                    MaterialLayout.AddHLayout(subWrap, spacing: 6f, align: TextAnchor.MiddleRight);

                    var subTxt = MaterialLayout.CreateText(
                        subWrap,
                        "Swapped",
                        14f,
                        MaterialTokens.Cyan,
                        FontWeight.Bold,
                        TextAlignmentOptions.MidlineRight,
                        allowOverflow: true);
                    MaterialLayout.SetLayout(subTxt, height: 22f, flexW: 0f, flexH: 0f);

                    var ck = MaterialLayout.CreateChild(subWrap, "CheckIcon");
                    MaterialLayout.SetLayout(ck, width: 16f, height: 16f, flexW: 0f, flexH: 0f);
                    var ckImg = ck.gameObject.AddComponent<Image>();
                    ckImg.sprite = MaterialTokens.GetCheckmarkSprite();
                    ckImg.color = MaterialTokens.Cyan;
                    ckImg.raycastTarget = false;
                }
                else
                {
                    var ck = MaterialLayout.CreateChild(rowRt, "ReadyCheckIcon");
                    MaterialLayout.SetLayout(ck, width: 18f, height: 18f, flexW: 0f, flexH: 0f);
                    var ckImg = ck.gameObject.AddComponent<Image>();
                    ckImg.sprite = MaterialTokens.GetCheckmarkSprite();
                    ckImg.color = MaterialTokens.WithAlpha(MaterialTokens.EmeraldBright, 0.78f);
                    ckImg.raycastTarget = false;
                }

                int capturedSlot = r.SlotIndex;
                MaterialLayout.MakeInteractive(rowRt, () => SlotClicked?.Invoke(capturedSlot));

                if (i < props.Rows.Count - 1)
                {
                    MaterialLayout.CreateDivider(_panel, MaterialTokens.Divider, thickness: 1f);
                }
            }
        }
    }
}
