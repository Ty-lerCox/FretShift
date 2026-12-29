#nullable enable
using System;
using System.Collections.Generic;
using System.Threading;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using YARG.Core.Song;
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
        public readonly SongEntry? Song;
        public readonly string? KeyBadgeText;

        public ExceptionSetlistRowProps(
            int slotIndex,
            string songTitle,
            string artistText,
            SetlistRowState state,
            string? issueTitle = null,
            string? issueSubtitle = null,
            SongEntry? song = null,
            string? keyBadgeText = null)
        {
            SlotIndex = slotIndex;
            SongTitle = songTitle;
            ArtistText = artistText;
            State = state;
            IssueTitle = issueTitle;
            IssueSubtitle = issueSubtitle;
            Song = song;
            KeyBadgeText = keyBadgeText;
        }
    }

    public sealed class ExceptionSetlistProps
    {
        public string HeaderLeft = "Setlist";
        public string? HeaderAttentionRight;
        public Color HeaderAttentionColor = MaterialTokens.Primary;
        public IReadOnlyList<ExceptionSetlistRowProps> Rows = Array.Empty<ExceptionSetlistRowProps>();
    }

    /// <summary>
    /// AAA UI v3 M3 Expressive Setlist View (Screens V3-03C &amp; V3-03D):
    /// Renders individual rounded tonal song cards (<c>surfaceContainer</c>, <c>20px</c> SDF radius)
    /// with 52x52 SDF-rounded album art thumbnails, natural Title Case typography, per-song saved
    /// Key/Capo pill, and clear exception alerts when a track needs substitution.
    /// </summary>
    public sealed class ExceptionSetlistView : UiComponent<ExceptionSetlistProps>
    {
        private TextMeshProUGUI _headLeft = null!;
        private TextMeshProUGUI _headRight = null!;
        private RectTransform _cardsHost = null!;
        private CancellationTokenSource? _albumCts;

        public event Action<int>? SlotClicked;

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

            MaterialLayout.SetLayout(root, flexW: 1f, flexH: 1f, minH: 0f);
            MaterialLayout.AddVLayout(root, spacing: 10f, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            var headRow = MaterialLayout.CreateChild(root, "SetlistHeader");
            MaterialLayout.SetLayout(headRow, height: 22f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(headRow, spacing: 12f, padding: new RectOffset(4, 4, 0, 0), align: TextAnchor.MiddleLeft);

            _headLeft = MaterialLayout.CreateText(headRow, "Setlist", 14f, MaterialTokens.OnSurfaceVariant, FontWeight.SemiBold, uppercase: false, allowOverflow: true);
            MaterialLayout.SetLayout(_headLeft, height: 20f, flexW: 1f, flexH: 0f);

            _headRight = MaterialLayout.CreateText(headRow, string.Empty, 14f, MaterialTokens.Primary, FontWeight.SemiBold, TextAlignmentOptions.MidlineRight, allowOverflow: true);
            MaterialLayout.SetLayout(_headRight, height: 20f, flexW: 0f, flexH: 0f);

            _cardsHost = MaterialLayout.CreateChild(root, "SetlistCards");
            MaterialLayout.SetLayout(_cardsHost, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(_cardsHost, spacing: 9f, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);
        }

        protected override void OnBind(ExceptionSetlistProps props)
        {
            _albumCts?.Cancel();
            _albumCts?.Dispose();
            _albumCts = new CancellationTokenSource();

            _headLeft.text = props.HeaderLeft;

            bool hasAttn = !string.IsNullOrWhiteSpace(props.HeaderAttentionRight);
            _headRight.gameObject.SetActive(hasAttn);
            if (hasAttn)
            {
                _headRight.text = props.HeaderAttentionRight!;
                _headRight.color = props.HeaderAttentionColor;
            }

            _cardsHost.DestroyChildren();

            bool compact = props.Rows.Count >= 5;
            float rowHeight = compact ? 64f : 74f;
            float artSize = compact ? 46f : 54f;

            for (int i = 0; i < props.Rows.Count; i++)
            {
                var r = props.Rows[i];
                bool isWarn = r.State == SetlistRowState.SwitchInstrument;
                bool isMiss = r.State == SetlistRowState.NotInstalled;
                bool isSub = r.State == SetlistRowState.Substituted;

                Color cardBg = isWarn
                    ? MaterialTokens.WithAlpha(MaterialTokens.FretOrangeFill, 0.12f)
                    : isMiss
                        ? MaterialTokens.WithAlpha(MaterialTokens.ErrorWarmCrimson, 0.12f)
                        : MaterialTokens.SurfaceContainer;

                Color? borderCol = isWarn
                    ? MaterialTokens.WithAlpha(MaterialTokens.FretOrangeFill, 0.40f)
                    : isMiss
                        ? MaterialTokens.WithAlpha(MaterialTokens.ErrorWarmCrimson, 0.40f)
                        : null;

                var rowRt = MaterialLayout.CreateSdfSurface(
                    _cardsHost,
                    $"SetlistRow_{i}",
                    cardBg,
                    radius: 20f,
                    borderColor: borderCol,
                    borderThickness: borderCol.HasValue ? 1.5f : 0f,
                    raycastTarget: true).rectTransform;
                MaterialLayout.SetLayout(rowRt, height: rowHeight, flexW: 1f, flexH: 0f);
                MaterialLayout.AddHLayout(rowRt, spacing: 14f, padding: new RectOffset(12, 18, 0, 0), align: TextAnchor.MiddleLeft);

                // Album Cover Thumbnail
                var fallbackTex = V3AssetCache.GetFallbackAlbumTexture(i);
                var art = MaterialLayout.CreateSdfArt(
                    rowRt,
                    "SetArt",
                    radius: 13f,
                    texture: fallbackTex,
                    shadowSoftness: 8f,
                    shadowOffsetY: -3f,
                    shadowAlpha: 0.30f);
                MaterialLayout.SetLayout(art, width: artSize, height: artSize, flexW: 0f, flexH: 0f);
                if (r.Song != null && _albumCts != null)
                {
                    art.LoadAlbumCover(r.Song, _albumCts.Token, 1f, fallbackTex);
                }

                // Title + Artist Column
                var textCol = MaterialLayout.CreateChild(rowRt, "TextCol");
                MaterialLayout.SetLayout(textCol, flexW: 1f, flexH: 0f, minW: 0f);
                MaterialLayout.AddVLayout(textCol, spacing: 2f, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: false);

                var titleTxt = MaterialLayout.CreateText(textCol, r.SongTitle, 17f, MaterialTokens.OnSurface, FontWeight.Bold);
                MaterialLayout.SetLayout(titleTxt, height: 23f, flexW: 1f, flexH: 0f);

                if (!string.IsNullOrWhiteSpace(r.ArtistText))
                {
                    var artistTxt = MaterialLayout.CreateText(textCol, r.ArtistText, 13.5f, MaterialTokens.OnSurfaceVariant, FontWeight.Medium);
                    MaterialLayout.SetLayout(artistTxt, height: 18f, flexW: 1f, flexH: 0f);
                }

                // Right Status / Key Pill
                if (isWarn || isMiss)
                {
                    var issueCol = MaterialLayout.CreateChild(rowRt, "IssueStack");
                    MaterialLayout.SetLayout(issueCol, flexW: 0f, flexH: 0f);
                    MaterialLayout.AddVLayout(issueCol, spacing: 2f, align: TextAnchor.MiddleRight, expandWidth: false, expandHeight: false);

                    var lbl = MaterialLayout.CreateText(
                        issueCol,
                        r.IssueTitle ?? (isWarn ? "Switch Instrument" : "Swap Song"),
                        14f,
                        isWarn ? MaterialTokens.FretOrangeFill : MaterialTokens.ErrorWarmCrimson,
                        FontWeight.Bold,
                        TextAlignmentOptions.MidlineRight,
                        allowOverflow: true);
                    MaterialLayout.SetLayout(lbl, height: 19f, flexW: 0f, flexH: 0f);

                    if (!string.IsNullOrWhiteSpace(r.IssueSubtitle))
                    {
                        var sub = MaterialLayout.CreateText(
                            issueCol,
                            r.IssueSubtitle!,
                            12.5f,
                            MaterialTokens.OnSurfaceVariant,
                            FontWeight.Regular,
                            TextAlignmentOptions.MidlineRight,
                            allowOverflow: true);
                        MaterialLayout.SetLayout(sub, height: 17f, flexW: 0f, flexH: 0f);
                    }
                }
                else
                {
                    string pillLabel = !string.IsNullOrWhiteSpace(r.KeyBadgeText)
                        ? r.KeyBadgeText!
                        : isSub
                            ? "Swapped"
                            : "Ready";
                    bool highlight = isSub || (!string.IsNullOrWhiteSpace(r.KeyBadgeText) && !string.Equals(r.KeyBadgeText, "Original Key", StringComparison.OrdinalIgnoreCase));

                    var keyPill = MaterialLayout.CreateSdfPill(
                        rowRt,
                        "KeyPill",
                        highlight ? MaterialTokens.PrimaryContainer : MaterialTokens.SurfaceContainerHigh).rectTransform;
                    MaterialLayout.SetLayout(keyPill, height: 28f, flexW: 0f, flexH: 0f);
                    MaterialLayout.AddHLayout(keyPill, spacing: 6f, padding: new RectOffset(12, 12, 0, 0), align: TextAnchor.MiddleCenter);

                    var kTxt = MaterialLayout.CreateText(
                        keyPill,
                        pillLabel,
                        13f,
                        highlight ? MaterialTokens.OnPrimaryContainer : MaterialTokens.OnSurfaceVariant,
                        FontWeight.SemiBold,
                        TextAlignmentOptions.Center,
                        allowOverflow: true);
                    MaterialLayout.SetLayout(kTxt, height: 18f, flexW: 0f, flexH: 0f);
                }

                int capturedSlot = r.SlotIndex;
                MaterialLayout.MakeInteractive(rowRt, () => SlotClicked?.Invoke(capturedSlot));
            }
        }
    }
}
