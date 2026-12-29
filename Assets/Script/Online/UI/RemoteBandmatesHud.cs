#nullable enable
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using YARG.Core.Networking.Protocol;
using YARG.UI.Material10Ft;

namespace YARG.Online
{
    /// <summary>
    /// Compact procedural top-right Remote Bandmates HUD Strip for Online Co-Op,
    /// styled in FretShift AAA UI v3 M3 Expressive Warm Obsidian &amp; Studio Gold.
    /// </summary>
    public sealed class RemoteBandmatesHud : MonoBehaviour
    {
        private sealed class CardRefs
        {
            public GameObject Root = null!;
            public SdfRoundedImage CardBg = null!;
            public TextMeshProUGUI NameTxt = null!;
            public TextMeshProUGUI SubTxt = null!;
            public TextMeshProUGUI ScoreTxt = null!;
            public TextMeshProUGUI MultTxt = null!;
            public RectTransform SpFillRt = null!;
            public Image SpFillImg = null!;
            public Image HappyDot = null!;
        }

        private readonly Dictionary<byte, CardRefs> _cards = new();
        private readonly HashSet<byte> _liveRenderedSeatIds = new();
        private RectTransform? _cardsContainer;
        private GameObject? _stripHeader;
        private GameObject? _barrierBanner;
        private TextMeshProUGUI? _barrierText;
        private TextMeshProUGUI? _headerText;

        public void Initialize(OnlineGameplayCoordinator coordinator, IEnumerable<byte>? liveRenderedRemoteSeatIds = null)
        {
            _liveRenderedSeatIds.Clear();
            if (liveRenderedRemoteSeatIds != null)
            {
                foreach (var id in liveRenderedRemoteSeatIds)
                {
                    _liveRenderedSeatIds.Add(id);
                }
            }

            var canvasGo = new GameObject("RemoteBandmatesHudCanvas", typeof(RectTransform));
            canvasGo.transform.SetParent(transform, false);
            MaterialLayout.ConfigureOverlayCanvas(canvasGo, sortingOrder: 45, useV3Native1080p: true);

            var rootRt = canvasGo.GetComponent<RectTransform>();

            // Barrier status banner (center-top when waiting for bandmates / RealGuitarTuner)
            var bannerSdf = MaterialLayout.CreateSdfSurface(
                rootRt,
                "OnlineBarrierBanner",
                MaterialTokens.GlassModalLow,
                radius: MaterialTokens.RadiusFullPill,
                borderColor: MaterialTokens.PrimarySubtleRing,
                borderThickness: 1.5f,
                shadowSoftness: 20f,
                shadowOffsetY: -8f,
                shadowAlpha: 0.42f);
            var bannerRt = bannerSdf.rectTransform;
            bannerRt.anchorMin = new Vector2(0.5f, 1f);
            bannerRt.anchorMax = new Vector2(0.5f, 1f);
            bannerRt.pivot = new Vector2(0.5f, 1f);
            bannerRt.anchoredPosition = new Vector2(0f, -24f);
            bannerRt.sizeDelta = new Vector2(640f, 54f);
            _barrierText = MaterialLayout.CreateDisplayText(bannerRt, "Syncing with Online Band...", 18f, MaterialTokens.Primary, FontWeight.Bold, TextAlignmentOptions.Center);
            MaterialLayout.Stretch(_barrierText.rectTransform, 18f, 6f, 18f, 6f);
            _barrierBanner = bannerRt.gameObject;

            // Top-right compact stack for Remote Bandmate Telemetry Cards
            var stripRt = MaterialLayout.CreateChild(rootRt, "RemoteBandmatesStrip");
            stripRt.anchorMin = new Vector2(1f, 1f);
            stripRt.anchorMax = new Vector2(1f, 1f);
            stripRt.pivot = new Vector2(1f, 1f);
            stripRt.anchoredPosition = new Vector2(-24f, -22f);
            stripRt.sizeDelta = new Vector2(316f, 440f);
            MaterialLayout.AddVLayout(stripRt, spacing: 8f, align: TextAnchor.UpperRight, expandWidth: true, expandHeight: false);

            var hdrRt = MaterialLayout.CreateSdfPill(stripRt, "OnlineStripHdr", MaterialTokens.GlassChip, borderColor: MaterialTokens.OutlineVariant, borderThickness: 1f).rectTransform;
            MaterialLayout.SetLayout(hdrRt, height: 32f, flexW: 1f, flexH: 0f);
            _headerText = MaterialLayout.CreateText(hdrRt, "Online Band", 13f, MaterialTokens.Primary, FontWeight.Bold, TextAlignmentOptions.MidlineLeft);
            MaterialLayout.Stretch(_headerText.rectTransform, 14f, 2f, 14f, 2f);
            _stripHeader = hdrRt.gameObject;

            _cardsContainer = MaterialLayout.CreateChild(stripRt, "RemoteCards");
            MaterialLayout.SetLayout(_cardsContainer, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(_cardsContainer, spacing: 8f, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            var remoteSeats = OnlineSessionManager.GetRemoteSeats();
            int cardCount = 0;
            for (int i = 0; i < remoteSeats.Count; i++)
            {
                if (_liveRenderedSeatIds.Contains(remoteSeats[i].SeatId))
                {
                    continue;
                }

                CreateCard(remoteSeats[i]);
                cardCount++;
            }

            _stripHeader.SetActive(cardCount > 0);
        }

        public void RemoveCard(byte seatId)
        {
            _liveRenderedSeatIds.Remove(seatId);
            if (_cards.TryGetValue(seatId, out var card))
            {
                if (card.Root != null)
                {
                    Destroy(card.Root);
                }
                _cards.Remove(seatId);
            }

            if (_stripHeader != null)
            {
                _stripHeader.SetActive(_cards.Count > 0);
            }
        }

        public void SetBarrierStatus(string message)
        {
            if (_barrierBanner == null || _barrierText == null) return;
            bool visible = !string.IsNullOrWhiteSpace(message);
            _barrierBanner.SetActive(visible);
            if (visible) _barrierText.text = message;
        }

        public void RefreshFromTelemetry(PlayerTelemetryPacket pkt, IReadOnlyDictionary<byte, NetSeatDescriptor> remoteSeats)
        {
            if (_headerText != null)
            {
                string rtt = OnlineSessionManager.IsClientConnected ? $" · {OnlineSessionManager.HostRttMs} ms" : " · Host";
                _headerText.text = $"Online Band ({OnlineSessionManager.ConnectedPeerCount}P){rtt}";
            }

            for (int i = 0; i < pkt.Seats.Count; i++)
            {
                var snap = pkt.Seats[i];
                if (_liveRenderedSeatIds.Contains(snap.SeatId)) continue;
                if (!remoteSeats.TryGetValue(snap.SeatId, out var desc)) continue;
                if (!_cards.TryGetValue(snap.SeatId, out var card))
                {
                    card = CreateCard(desc);
                    if (_stripHeader != null) _stripHeader.SetActive(true);
                }

                bool spActive = (snap.Flags & TelemetryFlags.IsStarPowerActive) != 0;
                bool failed = (snap.Flags & TelemetryFlags.IsFailed) != 0;

                card.ScoreTxt.text = $"{snap.PersonalScore + snap.PersonalBandBonusScore:N0}";
                card.MultTxt.text = failed ? "Fail" : $"{snap.Multiplier}x · {snap.Combo}";
                card.MultTxt.color = failed ? MaterialTokens.ErrorWarmCrimson : (spActive ? MaterialTokens.Primary : MaterialTokens.OnPrimaryContainer);
                card.SpFillRt.anchorMax = new Vector2(Mathf.Clamp01(snap.StarPowerFill), 1f);
                card.SpFillImg.color = spActive ? MaterialTokens.Primary : MaterialTokens.StageSage;
                card.CardBg.SetBorder(
                    failed || spActive ? 1.5f : 1f,
                    failed ? MaterialTokens.ErrorWarmCrimson : (spActive ? MaterialTokens.Primary : MaterialTokens.OutlineVariant));
                card.HappyDot.color = failed
                    ? MaterialTokens.ErrorWarmCrimson
                    : (snap.Happiness >= 0.66f ? MaterialTokens.StageSage : (snap.Happiness >= 0.33f ? MaterialTokens.FretOrangeFill : MaterialTokens.ErrorWarmCrimson));
            }
        }

        private CardRefs CreateCard(NetSeatDescriptor seat)
        {
            var cardSdf = MaterialLayout.CreateSdfSurface(
                _cardsContainer!,
                $"RemoteSeat_{seat.SeatId}",
                MaterialTokens.GlassFloatingCard,
                radius: 18f,
                borderColor: MaterialTokens.OutlineVariant,
                borderThickness: 1f);
            var cardRt = cardSdf.rectTransform;
            MaterialLayout.SetLayout(cardRt, height: 68f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(cardRt, spacing: 4f, padding: new RectOffset(14, 14, 9, 9), align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            var top = MaterialLayout.CreateChild(cardRt, "Top");
            MaterialLayout.SetLayout(top, height: 22f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(top, spacing: 7f, align: TextAnchor.MiddleLeft);

            var dotRt = MaterialLayout.CreateStatusDot(top, MaterialTokens.StageSage, size: 9f);

            var nameTxt = MaterialLayout.CreateText(top, seat.DisplayName, 15.5f, MaterialTokens.OnSurface, FontWeight.Bold);
            MaterialLayout.SetLayout(nameTxt, height: 22f, flexW: 1f, flexH: 0f);

            var scoreTxt = MaterialLayout.CreateDisplayText(top, "0", 16.5f, MaterialTokens.OnSurface, FontWeight.Heavy, TextAlignmentOptions.MidlineRight, allowOverflow: true);
            MaterialLayout.SetLayout(scoreTxt, height: 22f, flexW: 0f, flexH: 0f);

            var mid = MaterialLayout.CreateChild(cardRt, "Mid");
            MaterialLayout.SetLayout(mid, height: 16f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(mid, spacing: 6f, align: TextAnchor.MiddleLeft);

            var subTxt = MaterialLayout.CreateText(mid, $"{seat.Instrument} · {seat.Difficulty}", 12.5f, MaterialTokens.OnSurfaceVariant, FontWeight.Medium);
            MaterialLayout.SetLayout(subTxt, height: 16f, flexW: 1f, flexH: 0f);

            var multTxt = MaterialLayout.CreateText(mid, "1x · 0", 12.5f, MaterialTokens.Primary, FontWeight.Bold, TextAlignmentOptions.MidlineRight, allowOverflow: true);
            MaterialLayout.SetLayout(multTxt, height: 16f, flexW: 0f, flexH: 0f);

            var spBg = MaterialLayout.CreateSdfPill(cardRt, "SpBarBg", MaterialTokens.SurfaceContainerHighest).rectTransform;
            MaterialLayout.SetLayout(spBg, height: 5f, flexW: 1f, flexH: 0f);
            var spFillRt = MaterialLayout.CreateChild(spBg, "SpFill");
            spFillRt.anchorMin = Vector2.zero;
            spFillRt.anchorMax = new Vector2(0f, 1f);
            spFillRt.offsetMin = Vector2.zero;
            spFillRt.offsetMax = Vector2.zero;
            var spFillImg = spFillRt.gameObject.AddComponent<SdfRoundedImage>();
            spFillImg.SetUniformRadius(9999f);
            spFillImg.color = MaterialTokens.StageSage;

            var card = new CardRefs
            {
                Root = cardRt.gameObject,
                CardBg = cardSdf,
                NameTxt = nameTxt,
                SubTxt = subTxt,
                ScoreTxt = scoreTxt,
                MultTxt = multTxt,
                SpFillRt = spFillRt,
                SpFillImg = spFillImg,
                HappyDot = dotRt.GetComponent<Image>(),
            };
            _cards[seat.SeatId] = card;
            return card;
        }
    }
}
