#nullable enable
using System;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace YARG.UI.Material10Ft
{
    /// <summary>
    /// Centralized Angular Material / M3 Expressive motion tokens and unscaled DOTween helpers
    /// for all FretShift 10-foot menus, modal sheets, Stage Dock, and gameplay Pause overlays.
    /// Every tween runs on unscaled time (<c>SetUpdate(true)</c>) so paused gameplay (<c>Time.timeScale == 0</c>)
    /// animates without freezing, and binds lifetime via <c>SetLink(gameObject)</c>.
    /// </summary>
    public static class MaterialMotion
    {
        public const float HoverFadeSeconds = 0.09f;
        public const float PressDownSeconds = 0.065f;
        public const float PressReleaseSeconds = 0.13f;
        public const float RippleSeconds = 0.28f;
        public const float FocusTransitionSeconds = 0.11f;
        public const float TabCrossfadeSeconds = 0.12f;
        public const float ScreenEnterSeconds = 0.14f;
        public const float ScrollTrackSeconds = 0.14f;
        public const float SwitchGlideSeconds = 0.16f;
        public const float SliderHaloSeconds = 0.10f;
        public const float ModalScrimInSeconds = 0.14f;
        public const float ModalCardInSeconds = 0.17f;
        public const float ModalOutSeconds = 0.10f;
        public const float ProgressFillSeconds = 0.26f;
        public const float ValuePulseSeconds = 0.11f;

        private const float SwitchOffCenterX = 16f;
        private const float SwitchOnCenterX = 40f;
        private const float SwitchThumbRestWidth = 24f;
        private const float SwitchThumbStretchWidth = 29f;
        private const float SwitchThumbHeight = 24f;

        private static bool? _cliQaReducedMotion;
        private static Sprite? _rippleDiscSprite;

        /// <summary>
        /// Explicit runtime override for reduced-motion accessibility or deterministic test verification.
        /// </summary>
        public static bool ForceReducedMotion { get; set; }

        /// <summary>
        /// Returns <c>true</c> when reduced motion, batchmode, or an automated screenshot / E2E QA harness is active,
        /// ensuring instant 0 ms snaps during headless tests while keeping full 60-144 Hz motion in interactive play.
        /// </summary>
        public static bool ReducedMotion
        {
            get
            {
                if (ForceReducedMotion || Application.isBatchMode)
                {
                    return true;
                }

                if (!_cliQaReducedMotion.HasValue)
                {
                    _cliQaReducedMotion = DetectCliReducedMotion();
                }

                return _cliQaReducedMotion.Value;
            }
        }

        public static float Duration(float seconds) => ReducedMotion ? 0f : Mathf.Max(0f, seconds);

        private static bool DetectCliReducedMotion()
        {
            try
            {
                string[] args = Environment.GetCommandLineArgs();
                for (int i = 0; i < args.Length; i++)
                {
                    string a = args[i];
                    if (string.Equals(a, "-reduced-motion", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(a, "-ui-capture-dir", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(a, "-ui-capture-branding-dir", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(a, "-yarg-qa-wave3-functional", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(a, "-yarg-qa-settings-e2e", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(a, "-dual-vocals-e2e", StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }
                }
            }
            catch
            {
                // Ignore CLI access failures in restricted environments
            }

            return false;
        }

        /// <summary>
        /// Micro-tick scale pop (<c>1.0 -&gt; 1.08 -&gt; 1.0</c>, 110 ms) for live value steppers
        /// (Key Shift, Audio/Video Offset, Bleed Guard, Difficulty, and Settings steppers).
        /// Resets scale to <c>1.0</c> before pulsing so rapid mashing never drifts.
        /// </summary>
        public static void PulseValueText(TMP_Text? text, float peakScale = 1.08f, float duration = ValuePulseSeconds)
        {
            if (text == null || !text.gameObject.activeInHierarchy)
            {
                return;
            }

            var rt = text.rectTransform;
            rt.DOKill();
            rt.localScale = Vector3.one;

            if (ReducedMotion || duration <= 0.001f)
            {
                return;
            }

            float upDur = duration * 0.40f;
            float downDur = duration - upDur;
            DOTween.Sequence()
                .Append(rt.DOScale(peakScale, upDur).SetEase(Ease.OutQuad))
                .Append(rt.DOScale(1f, downDur).SetEase(Ease.OutCubic))
                .SetUpdate(true)
                .SetLink(text.gameObject)
                .SetTarget(rt);
        }

        /// <summary>
        /// Subtle M3 active-pill pop (<c>1.0 -&gt; 1.045 -&gt; 1.0</c>) when switching tabs or segmented pivots.
        /// </summary>
        public static void PulsePill(RectTransform? rt, float peakScale = 1.045f, float duration = 0.13f)
        {
            if (rt == null || !rt.gameObject.activeInHierarchy)
            {
                return;
            }

            rt.DOKill();
            rt.localScale = Vector3.one;

            if (ReducedMotion || duration <= 0.001f)
            {
                return;
            }

            float upDur = duration * 0.38f;
            float downDur = duration - upDur;
            DOTween.Sequence()
                .Append(rt.DOScale(peakScale, upDur).SetEase(Ease.OutQuad))
                .Append(rt.DOScale(1f, downDur).SetEase(Ease.OutBack))
                .SetUpdate(true)
                .SetLink(rt.gameObject)
                .SetTarget(rt);
        }

        /// <summary>
        /// Smoothly interpolates an <see cref="SdfRoundedImage"/> fill color via <c>DOTween.To</c>,
        /// preserving gradient state cleanly and isolating color tweens onto the <see cref="SdfRoundedImage"/> target
        /// so transform scale tweens on the same GameObject are never interrupted.
        /// </summary>
        public static void TweenSdfColor(
            SdfRoundedImage? sdf,
            Color targetColor,
            float duration = FocusTransitionSeconds,
            Ease ease = Ease.OutCubic)
        {
            if (sdf == null)
            {
                return;
            }

            sdf.DOKill();

            if (ReducedMotion || duration <= 0.001f || !sdf.gameObject.activeInHierarchy)
            {
                sdf.color = targetColor;
                return;
            }

            if (sdf.color == targetColor)
            {
                return;
            }

            if (sdf.UseGradient)
            {
                Color startC1 = sdf.color;
                Color startC2 = sdf.GradientColor;
                DOTween.To(
                        () => 0f,
                        t =>
                        {
                            sdf.color = Color.LerpUnclamped(startC1, targetColor, t);
                            sdf.GradientColor = Color.LerpUnclamped(startC2, targetColor, t);
                        },
                        1f,
                        duration)
                    .SetEase(ease)
                    .SetUpdate(true)
                    .SetLink(sdf.gameObject)
                    .SetTarget(sdf);
                return;
            }

            DOTween.To(() => sdf.color, c => sdf.color = c, targetColor, duration)
                .SetEase(ease)
                .SetUpdate(true)
                .SetLink(sdf.gameObject)
                .SetTarget(sdf);
        }

        /// <summary>
        /// Smoothly crossfades any uGUI <see cref="Graphic"/> (<see cref="TextMeshProUGUI"/>, <see cref="Image"/>, etc.)
        /// on unscaled time.
        /// </summary>
        public static void TweenGraphicColor(
            Graphic? graphic,
            Color targetColor,
            float duration = FocusTransitionSeconds,
            Ease ease = Ease.OutCubic)
        {
            if (graphic == null)
            {
                return;
            }

            graphic.DOKill();

            if (ReducedMotion || duration <= 0.001f || !graphic.gameObject.activeInHierarchy)
            {
                graphic.color = targetColor;
                return;
            }

            if (graphic.color == targetColor)
            {
                return;
            }

            DOTween.To(() => graphic.color, c => graphic.color = c, targetColor, duration)
                .SetEase(ease)
                .SetUpdate(true)
                .SetLink(graphic.gameObject)
                .SetTarget(graphic);
        }

        /// <summary>
        /// Animates (or snaps) a 56x32px M3 Expressive toggle switch between <c>x = 16</c> (Off) and <c>x = 40</c> (On)
        /// over 160 ms <c>OutBack</c> with track/thumb color interpolation, brief thumb capsule stretch, and checkmark pop.
        /// </summary>
        public static void ApplySwitchVisualState(
            SdfRoundedImage trackBg,
            SdfRoundedImage thumbBg,
            RectTransform checkRt,
            bool isOn,
            bool animate)
        {
            var thumbRt = thumbBg.rectTransform;
            trackBg.DOKill();
            thumbBg.DOKill();
            thumbRt.DOKill();
            checkRt.DOKill();

            Color targetTrackCol = isOn ? MaterialTokens.Primary : MaterialTokens.SurfaceContainerHighest;
            Color targetThumbCol = isOn ? MaterialTokens.OnPrimary : MaterialTokens.OnSurfaceVariant;
            float targetX = isOn ? SwitchOnCenterX : SwitchOffCenterX;

            trackBg.SetBorder(isOn ? 0f : 1.5f, isOn ? Color.clear : MaterialTokens.EmptySeatDashedBorder);

            if (!animate || ReducedMotion || !trackBg.gameObject.activeInHierarchy)
            {
                trackBg.color = targetTrackCol;
                thumbBg.color = targetThumbCol;
                thumbRt.anchoredPosition = new Vector2(targetX, 0f);
                thumbRt.sizeDelta = new Vector2(SwitchThumbRestWidth, SwitchThumbHeight);
                checkRt.gameObject.SetActive(isOn);
                checkRt.localScale = isOn ? Vector3.one : Vector3.zero;
                return;
            }

            TweenSdfColor(trackBg, targetTrackCol, 0.14f, Ease.OutQuad);
            TweenSdfColor(thumbBg, targetThumbCol, 0.14f, Ease.OutQuad);

            var seq = DOTween.Sequence();
            seq.Join(thumbRt.DOAnchorPosX(targetX, SwitchGlideSeconds).SetEase(Ease.OutBack));
            seq.Join(
                DOTween.Sequence()
                    .Append(
                        DOTween.To(
                                () => thumbRt.sizeDelta.x,
                                w => thumbRt.sizeDelta = new Vector2(w, SwitchThumbHeight),
                                SwitchThumbStretchWidth,
                                SwitchGlideSeconds * 0.40f)
                            .SetEase(Ease.OutQuad))
                    .Append(
                        DOTween.To(
                                () => thumbRt.sizeDelta.x,
                                w => thumbRt.sizeDelta = new Vector2(w, SwitchThumbHeight),
                                SwitchThumbRestWidth,
                                SwitchGlideSeconds * 0.60f)
                            .SetEase(Ease.OutCubic)));

            seq.SetUpdate(true)
                .SetLink(trackBg.gameObject)
                .SetTarget(thumbRt);

            if (isOn)
            {
                if (!checkRt.gameObject.activeSelf)
                {
                    checkRt.localScale = Vector3.zero;
                    checkRt.gameObject.SetActive(true);
                }

                checkRt.DOScale(1f, SwitchGlideSeconds)
                    .SetEase(Ease.OutBack)
                    .SetUpdate(true)
                    .SetLink(checkRt.gameObject)
                    .SetTarget(checkRt);
            }
            else if (checkRt.gameObject.activeSelf)
            {
                checkRt.DOScale(0f, 0.10f)
                    .SetEase(Ease.InQuad)
                    .SetUpdate(true)
                    .SetLink(checkRt.gameObject)
                    .SetTarget(checkRt)
                    .OnComplete(() =>
                    {
                        if (checkRt != null)
                        {
                            checkRt.gameObject.SetActive(false);
                        }
                    });
            }
        }

        /// <summary>
        /// Plays a crisp Angular Material <c>MatDialog</c>-style scrim fade (140 ms) and card scale/alpha spring
        /// (<c>0.94 -&gt; 1.0</c> over 170 ms <c>OutCubic</c>) on unscaled time.
        /// </summary>
        public static void PlayModalEntrance(
            CanvasGroup? scrimGroup,
            RectTransform? cardRt,
            CanvasGroup? cardGroup)
        {
            if (scrimGroup != null)
            {
                scrimGroup.DOKill();
                if (ReducedMotion || !scrimGroup.gameObject.activeInHierarchy)
                {
                    scrimGroup.alpha = 1f;
                }
                else
                {
                    scrimGroup.alpha = 0f;
                    scrimGroup.DOFade(1f, ModalScrimInSeconds)
                        .SetEase(Ease.OutQuad)
                        .SetUpdate(true)
                        .SetLink(scrimGroup.gameObject)
                        .SetTarget(scrimGroup);
                }
            }

            if (cardRt != null)
            {
                cardRt.DOKill();
                if (cardGroup != null)
                {
                    cardGroup.DOKill();
                }

                if (ReducedMotion || !cardRt.gameObject.activeInHierarchy)
                {
                    cardRt.localScale = Vector3.one;
                    if (cardGroup != null)
                    {
                        cardGroup.alpha = 1f;
                    }
                }
                else
                {
                    cardRt.localScale = new Vector3(0.94f, 0.94f, 1f);
                    cardRt.DOScale(1f, ModalCardInSeconds)
                        .SetEase(Ease.OutCubic)
                        .SetUpdate(true)
                        .SetLink(cardRt.gameObject)
                        .SetTarget(cardRt);

                    if (cardGroup != null)
                    {
                        cardGroup.alpha = 0f;
                        cardGroup.DOFade(1f, ModalCardInSeconds)
                            .SetEase(Ease.OutCubic)
                            .SetUpdate(true)
                            .SetLink(cardGroup.gameObject)
                            .SetTarget(cardGroup);
                    }
                }
            }
        }

        /// <summary>
        /// Cached 128x128 MatRipple ink disc sprite with a solid 78% circular core and smooth feathered outer rim
        /// so radial ink ripples stay crisp while blending cleanly inside <see cref="RectMask2D"/> clip hosts.
        /// </summary>
        public static Sprite GetRippleDiscSprite()
        {
            if (_rippleDiscSprite != null)
            {
                return _rippleDiscSprite;
            }

            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "Material10Ft_V3_MatRippleDisc128",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
            };

            var pixels = new Color32[size * size];
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                float dy = (y - half) / half;
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha;
                    if (dist <= 0.78f)
                    {
                        alpha = 1f;
                    }
                    else if (dist >= 1f)
                    {
                        alpha = 0f;
                    }
                    else
                    {
                        float t = 1f - (dist - 0.78f) / 0.22f;
                        alpha = t * t * (3f - 2f * t);
                    }

                    pixels[y * size + x] = new Color32(255, 255, 255, (byte) Mathf.RoundToInt(alpha * 255f));
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            _rippleDiscSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            return _rippleDiscSprite;
        }
    }
}
