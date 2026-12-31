#nullable enable
using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using YARG.Core.Chart.RealGuitar;
using YARG.Gameplay.Player;
using YARG.UI.Material10Ft;

namespace YARG.Gameplay.HUD
{
    /// <summary>
    /// Subtle, zero-clutter in-song Real Guitar Intonation / Pitch Health coaching pill.
    /// Remains 100% hidden when pitch is healthy; gently fades in at top-right only when rolling
    /// detected pitch drifts past +/-18 cents alongside >= 2 recent pitch-drift chord/note misses
    /// (e.g. "Guitar reading +23c sharp - check capo tension (Pause to auto-trim)").
    /// </summary>
    public sealed class RealGuitarPitchHealthHud : MonoBehaviour
    {
        private ProGuitarPlayer? _player;
        private CanvasGroup? _canvasGroup;
        private SdfRoundedImage? _pillBg;
        private Image? _dotImg;
        private TextMeshProUGUI? _labelTxt;
        private float _targetAlpha;
        private float _nextCheckTime;

        public RectTransform? PillRect => _pillBg != null ? _pillBg.rectTransform : null;
        public bool IsVisible => _canvasGroup != null && _canvasGroup.alpha > 0.02f;

        public void Attach(ProGuitarPlayer player)
        {
            _player = player;
            BuildOverlay();
        }

        private void BuildOverlay()
        {
            MaterialLayout.ConfigureOverlayCanvas(gameObject, sortingOrder: 94, useV3Native1080p: true);
            if (TryGetComponent<GraphicRaycaster>(out var raycaster))
            {
                raycaster.enabled = false;
            }

            var root = (RectTransform) transform;
            var host = MaterialLayout.CreateChild(root, "PitchHealthPillHost");
            host.anchorMin = new Vector2(1f, 1f);
            host.anchorMax = new Vector2(1f, 1f);
            host.pivot = new Vector2(1f, 1f);
            host.anchoredPosition = new Vector2(-42f, -34f);

            _canvasGroup = host.gameObject.AddComponent<CanvasGroup>();
            _canvasGroup.alpha = 0f;
            _canvasGroup.blocksRaycasts = false;
            _canvasGroup.interactable = false;

            _pillBg = MaterialLayout.CreateSdfPill(
                host,
                "PitchHealthPill",
                MaterialTokens.GlassModalLow,
                borderColor: MaterialTokens.PrimarySubtleRing,
                borderThickness: 1.5f,
                shadowSoftness: 20f,
                shadowOffsetY: -8f,
                shadowAlpha: 0.48f,
                raycastTarget: false);
            MaterialLayout.SetLayout(_pillBg, height: 44f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(_pillBg, spacing: 10f, padding: new RectOffset(18, 20, 0, 0), align: TextAnchor.MiddleCenter);

            var dotRt = MaterialLayout.CreateStatusDot(_pillBg.rectTransform, MaterialTokens.Primary, size: 9f);
            _dotImg = dotRt.GetComponent<Image>();

            _labelTxt = MaterialLayout.CreateText(
                _pillBg.rectTransform,
                string.Empty,
                14.5f,
                MaterialTokens.OnSurface,
                FontWeight.SemiBold,
                allowOverflow: true);
            MaterialLayout.SetLayout(_labelTxt, height: 22f, flexW: 0f, flexH: 0f);
        }

        private void Update()
        {
            if (_player == null || _canvasGroup == null || _labelTxt == null || _pillBg == null)
            {
                return;
            }

            var listener = _player.Listener;
            if (!_player.IsActiveUnpausedGameplay || listener == null || RealGuitarTuner.Active != null)
            {
                _targetAlpha = 0f;
            }
            else if (Time.unscaledTime >= _nextCheckTime)
            {
                _nextCheckTime = Time.unscaledTime + 0.35f;
                int samples = listener.RollingPitchSampleCount;
                int misses = listener.RecentIntonationMissCount;
                double bias = listener.RollingCentsBias;

                if (samples >= 4 && misses >= 2 && Math.Abs(bias) >= RealGuitarTranspose.PITCH_HEALTH_WARN_CENTS)
                {
                    int rounded = (int) Math.Round(bias);
                    bool hasCapo = _player.ActiveTransposePlan.EffectiveCapo > 0;
                    bool isSharp = rounded > 0;

                    _targetAlpha = 1f;
                    Color accent = Math.Abs(rounded) >= 25 ? MaterialTokens.ErrorWarmCrimson : MaterialTokens.Primary;
                    if (_dotImg != null) _dotImg.color = accent;
                    _pillBg.SetBorder(1.5f, MaterialTokens.WithAlpha(accent, 0.55f));

                    if (isSharp && hasCapo)
                    {
                        _labelTxt.text = $"Guitar reading +{rounded}c sharp - check capo tension (Pause to auto-trim)";
                    }
                    else if (isSharp)
                    {
                        _labelTxt.text = $"Guitar reading +{rounded}c sharp - check tuning in Pause Menu";
                    }
                    else
                    {
                        _labelTxt.text = $"Guitar reading {rounded}c flat - check tuning in Pause Menu";
                    }
                }
                else
                {
                    _targetAlpha = 0f;
                }
            }

            _canvasGroup.alpha = Mathf.MoveTowards(_canvasGroup.alpha, _targetAlpha, Time.unscaledDeltaTime * 3.5f);
        }
    }
}
