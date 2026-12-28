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
    /// Compact procedural top-right Remote Bandmates HUD Strip for Phase A Online Co-Op.
    /// Displays each remote bandmate's Name, Instrument/Difficulty, live Score, Combo/Multiplier,
    /// Star Power bar/glow, Happiness indicator, and live RTT / Load-Tuner barrier banner
    /// without cluttering local highways.
    /// </summary>
    public sealed class RemoteBandmatesHud : MonoBehaviour
    {
        private sealed class CardRefs
        {
            public GameObject Root = null!;
            public Image BorderImg = null!;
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
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 45;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            var rootRt = canvasGo.GetComponent<RectTransform>();

            // Barrier status banner (center-top when waiting for bandmates / RealGuitarTuner)
            var bannerRt = MaterialLayout.CreatePanel(
                rootRt,
                "OnlineBarrierBanner",
                MaterialTokens.WithAlpha(MaterialTokens.BgTonal, 0.94f),
                radius: 14,
                borderColor: MaterialTokens.Cyan,
                borderThickness: 2);
            bannerRt.anchorMin = new Vector2(0.5f, 1f);
            bannerRt.anchorMax = new Vector2(0.5f, 1f);
            bannerRt.pivot = new Vector2(0.5f, 1f);
            bannerRt.anchoredPosition = new Vector2(0f, -24f);
            bannerRt.sizeDelta = new Vector2(640f, 54f);
            _barrierText = MaterialLayout.CreateText(bannerRt, "Syncing with Online Band...", 19f, MaterialTokens.Cyan, FontWeight.Heavy, TextAlignmentOptions.Center);
            MaterialLayout.Stretch(_barrierText.rectTransform, 14f, 6f, 14f, 6f);
            _barrierBanner = bannerRt.gameObject;

            // Top-right compact stack for Remote Bandmate Telemetry Cards
            var stripRt = MaterialLayout.CreateChild(rootRt, "RemoteBandmatesStrip");
            stripRt.anchorMin = new Vector2(1f, 1f);
            stripRt.anchorMax = new Vector2(1f, 1f);
            stripRt.pivot = new Vector2(1f, 1f);
            stripRt.anchoredPosition = new Vector2(-24f, -22f);
            stripRt.sizeDelta = new Vector2(310f, 440f);
            MaterialLayout.AddVLayout(stripRt, spacing: 8f, align: TextAnchor.UpperRight, expandWidth: true, expandHeight: false);

            var hdrRt = MaterialLayout.CreatePanel(stripRt, "OnlineStripHdr", MaterialTokens.WithAlpha(MaterialTokens.BgElevated, 0.88f), radius: 10, borderColor: MaterialTokens.WithAlpha(MaterialTokens.Cyan, 0.35f), borderThickness: 1);
            MaterialLayout.SetLayout(hdrRt, height: 30f, flexW: 1f, flexH: 0f);
            _headerText = MaterialLayout.CreateText(hdrRt, "ONLINE BAND", 12.5f, MaterialTokens.Cyan, FontWeight.Heavy, TextAlignmentOptions.MidlineLeft, uppercase: true);
            MaterialLayout.Stretch(_headerText.rectTransform, 12f, 2f, 12f, 2f);
            _stripHeader = hdrRt.gameObject;

            _cardsContainer = MaterialLayout.CreateChild(stripRt, "RemoteCards");
            MaterialLayout.SetLayout(_cardsContainer, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(_cardsContainer, spacing: 8f, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            var remoteSeats = OnlineSessionManager.GetRemoteSeats();
            int cardCount = 0;
            for (int i = 0; i < remoteSeats.Count; i++)
            {
                // Auto-collapse side cards for seats already rendered live on-screen via Phase B highways/vocals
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
                string rtt = OnlineSessionManager.IsClientConnected ? $" · {OnlineSessionManager.HostRttMs} ms" : " · HOST";
                _headerText.text = $"ONLINE BAND ({OnlineSessionManager.ConnectedPeerCount}P){rtt}";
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
                card.MultTxt.text = failed ? "FAIL" : $"{snap.Multiplier}x · {snap.Combo}";
                card.MultTxt.color = failed ? MaterialTokens.Crimson : (spActive ? MaterialTokens.Cyan : MaterialTokens.Gold);
                card.SpFillRt.anchorMax = new Vector2(Mathf.Clamp01(snap.StarPowerFill), 1f);
                card.SpFillImg.color = spActive ? MaterialTokens.Cyan : MaterialTokens.Sky;
                card.BorderImg.color = failed
                    ? MaterialTokens.Crimson
                    : (spActive ? MaterialTokens.Cyan : MaterialTokens.Hairline);
                card.HappyDot.color = failed
                    ? MaterialTokens.Crimson
                    : (snap.Happiness >= 0.66f ? MaterialTokens.Emerald : (snap.Happiness >= 0.33f ? MaterialTokens.Amber : MaterialTokens.Crimson));
            }
        }

        private CardRefs CreateCard(NetSeatDescriptor seat)
        {
            var cardRt = MaterialLayout.CreatePanel(
                _cardsContainer!,
                $"RemoteSeat_{seat.SeatId}",
                MaterialTokens.WithAlpha(MaterialTokens.BgTonal, 0.88f),
                radius: 12,
                borderColor: MaterialTokens.Hairline,
                borderThickness: 1);
            MaterialLayout.SetLayout(cardRt, height: 64f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(cardRt, spacing: 4f, padding: new RectOffset(12, 12, 8, 8), align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            var top = MaterialLayout.CreateChild(cardRt, "Top");
            MaterialLayout.SetLayout(top, height: 22f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(top, spacing: 6f, align: TextAnchor.MiddleLeft);

            var dotRt = MaterialLayout.CreatePanel(top, "HappyDot", MaterialTokens.Emerald, radius: 5);
            MaterialLayout.SetLayout(dotRt, width: 10f, height: 10f, flexW: 0f, flexH: 0f);

            var nameTxt = MaterialLayout.CreateText(top, seat.DisplayName, 15.5f, MaterialTokens.TextBright, FontWeight.Heavy);
            MaterialLayout.SetLayout(nameTxt, height: 22f, flexW: 1f, flexH: 0f);

            var scoreTxt = MaterialLayout.CreateText(top, "0", 16f, MaterialTokens.TextBright, FontWeight.Heavy, TextAlignmentOptions.MidlineRight, allowOverflow: true);
            MaterialLayout.SetLayout(scoreTxt, height: 22f, flexW: 0f, flexH: 0f);

            var mid = MaterialLayout.CreateChild(cardRt, "Mid");
            MaterialLayout.SetLayout(mid, height: 16f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(mid, spacing: 6f, align: TextAnchor.MiddleLeft);

            var subTxt = MaterialLayout.CreateText(mid, $"{seat.Instrument} · {seat.Difficulty}", 12f, MaterialTokens.TextSecondary, FontWeight.Medium);
            MaterialLayout.SetLayout(subTxt, height: 16f, flexW: 1f, flexH: 0f);

            var multTxt = MaterialLayout.CreateText(mid, "1x · 0", 12.5f, MaterialTokens.Gold, FontWeight.Bold, TextAlignmentOptions.MidlineRight, allowOverflow: true);
            MaterialLayout.SetLayout(multTxt, height: 16f, flexW: 0f, flexH: 0f);

            // Thin SP progress bar using anchorMax.x
            var spBg = MaterialLayout.CreatePanel(cardRt, "SpBarBg", MaterialTokens.BgElevated, radius: 3);
            MaterialLayout.SetLayout(spBg, height: 5f, flexW: 1f, flexH: 0f);
            var spFillRt = MaterialLayout.CreateChild(spBg, "SpFill");
            spFillRt.anchorMin = Vector2.zero;
            spFillRt.anchorMax = new Vector2(0f, 1f);
            spFillRt.offsetMin = Vector2.zero;
            spFillRt.offsetMax = Vector2.zero;
            var spFillImg = spFillRt.gameObject.AddComponent<Image>();
            spFillImg.color = MaterialTokens.Sky;

            var card = new CardRefs
            {
                Root = cardRt.gameObject,
                BorderImg = cardRt.GetComponent<Image>(),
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
