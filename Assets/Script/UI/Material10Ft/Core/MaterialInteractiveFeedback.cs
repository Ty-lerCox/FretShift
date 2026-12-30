#nullable enable
using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace YARG.UI.Material10Ft
{
    /// <summary>
    /// Angular Material / M3 Expressive interactive state-layer, tactile press squash/spring, and bounded
    /// <c>MatRipple</c> radial ink wave attached centrally by <see cref="MaterialLayout.MakeInteractive"/>.
    ///
    /// Lazily constructs dedicated child GameObjects with <c>LayoutElement.ignoreLayout = true</c> and
    /// <c>raycastTarget = false</c> so parent <see cref="HorizontalLayoutGroup"/> / <see cref="VerticalLayoutGroup"/>
    /// layouts never shift, and never places <see cref="RectMask2D"/> on the root <see cref="SdfRoundedImage"/>
    /// so outer SDF drop shadows are never clipped.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MaterialInteractiveFeedback :
        MonoBehaviour,
        IPointerEnterHandler,
        IPointerExitHandler,
        IPointerDownHandler,
        IPointerUpHandler
    {
        private const float PressScale = 0.97f;
        private const float DarkSurfaceHoverAlpha = 0.08f;
        private const float BrightGoldHoverAlpha = 0.11f;
        private const float LightAlabasterHoverAlpha = 0.08f;
        private const float DarkSurfaceRippleAlpha = 0.19f;
        private const float BrightGoldRippleAlpha = 0.24f;
        private const float LightAlabasterRippleAlpha = 0.16f;

        private RectTransform? _rt;
        private Button? _button;
        private SdfRoundedImage? _rootSdf;
        private Graphic? _rootGraphic;

        private SdfRoundedImage? _stateLayerSdf;
        private RectTransform? _rippleClipHost;
        private RectTransform? _rippleDiscRt;
        private Image? _rippleDiscImg;

        private bool _isHovered;
        private bool _isPressed;

        public bool FeedbackEnabled { get; set; } = true;

        private void CacheRootComponents()
        {
            if (_rt == null)
            {
                _rt = transform as RectTransform;
            }
            if (_button == null)
            {
                TryGetComponent(out _button);
            }
            if (_rootSdf == null)
            {
                TryGetComponent(out _rootSdf);
            }
            if (_rootGraphic == null)
            {
                TryGetComponent(out _rootGraphic);
            }
        }

        private bool IsControlInteractable()
        {
            if (!FeedbackEnabled || !isActiveAndEnabled)
            {
                return false;
            }

            CacheRootComponents();
            return _button == null || _button.IsInteractable();
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (!IsControlInteractable())
            {
                return;
            }

            _isHovered = true;
            AnimateStateLayer(hovered: true);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            _isHovered = false;
            AnimateStateLayer(hovered: false);

            if (_isPressed)
            {
                _isPressed = false;
                AnimatePressScale(pressed: false);
            }
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left || !IsControlInteractable())
            {
                return;
            }

            _isPressed = true;
            AnimatePressScale(pressed: true);
            PlayRippleFromScreenPoint(eventData.position, eventData.pressEventCamera);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left)
            {
                return;
            }

            if (_isPressed)
            {
                _isPressed = false;
                AnimatePressScale(pressed: false);
            }
        }

        /// <summary>
        /// Triggers a centered radial ink ripple and subtle press-and-spring pulse for 5-Fret Green / Enter confirmation.
        /// </summary>
        public void TriggerKeyboardConfirmFeedback()
        {
            if (!IsControlInteractable() || MaterialMotion.ReducedMotion)
            {
                return;
            }

            CacheRootComponents();
            if (_rt == null || !_rt.gameObject.activeInHierarchy)
            {
                return;
            }

            _rt.DOKill();
            _rt.localScale = Vector3.one;
            DOTween.Sequence()
                .Append(_rt.DOScale(PressScale, MaterialMotion.PressDownSeconds).SetEase(Ease.OutQuad))
                .Append(_rt.DOScale(1f, MaterialMotion.PressReleaseSeconds).SetEase(Ease.OutBack))
                .SetUpdate(true)
                .SetLink(gameObject)
                .SetTarget(_rt);

            PlayRippleLocal(Vector2.zero);
        }

        /// <summary>
        /// Convenience helper for triggering tactile confirm feedback on any interactive UI RectTransform.
        /// </summary>
        public static void PulseConfirm(Transform? target)
        {
            if (target == null || !target.gameObject.activeInHierarchy)
            {
                return;
            }

            if (target.TryGetComponent<MaterialInteractiveFeedback>(out var fb))
            {
                fb.TriggerKeyboardConfirmFeedback();
            }
            else if (target is RectTransform rt && !MaterialMotion.ReducedMotion)
            {
                rt.DOKill();
                rt.localScale = Vector3.one;
                DOTween.Sequence()
                    .Append(rt.DOScale(PressScale, MaterialMotion.PressDownSeconds).SetEase(Ease.OutQuad))
                    .Append(rt.DOScale(1f, MaterialMotion.PressReleaseSeconds).SetEase(Ease.OutBack))
                    .SetUpdate(true)
                    .SetLink(rt.gameObject)
                    .SetTarget(rt);
            }
        }

        private void AnimatePressScale(bool pressed)
        {
            CacheRootComponents();
            if (_rt == null)
            {
                return;
            }

            _rt.DOKill();
            if (MaterialMotion.ReducedMotion || !_rt.gameObject.activeInHierarchy)
            {
                _rt.localScale = Vector3.one;
                return;
            }

            if (pressed)
            {
                _rt.DOScale(PressScale, MaterialMotion.PressDownSeconds)
                    .SetEase(Ease.OutQuad)
                    .SetUpdate(true)
                    .SetLink(gameObject)
                    .SetTarget(_rt);
            }
            else
            {
                _rt.DOScale(1f, MaterialMotion.PressReleaseSeconds)
                    .SetEase(Ease.OutBack)
                    .SetUpdate(true)
                    .SetLink(gameObject)
                    .SetTarget(_rt);
            }
        }

        private (Color BaseRgb, float HoverAlpha, float RippleAlpha) ResolveStateLayerPalette()
        {
            CacheRootComponents();
            Color surfaceCol = _rootSdf != null
                ? _rootSdf.color
                : (_rootGraphic != null ? _rootGraphic.color : Color.clear);

            if (surfaceCol.a > 0.35f)
            {
                float lum = 0.2126f * surfaceCol.r + 0.7152f * surfaceCol.g + 0.0722f * surfaceCol.b;
                if (lum > 0.80f)
                {
                    // Luminous Warm Alabaster (#F6F3EC) inverted focus surface -> dark espresso state layer
                    return (MaterialTokens.OnFocusSurface, LightAlabasterHoverAlpha, LightAlabasterRippleAlpha);
                }
                if (lum > 0.55f)
                {
                    // Studio Gold / Fret Green / Amber CTA -> crisp warm luminous sheen
                    return (Color.white, BrightGoldHoverAlpha, BrightGoldRippleAlpha);
                }
            }

            return (MaterialTokens.OnSurface, DarkSurfaceHoverAlpha, DarkSurfaceRippleAlpha);
        }

        private SdfRoundedImage? EnsureStateLayerOverlay()
        {
            CacheRootComponents();
            if (_rt == null)
            {
                return null;
            }

            if (_stateLayerSdf == null)
            {
                var overlayRt = MaterialLayout.CreateChild(_rt, "__M3StateLayer");
                MaterialLayout.Stretch(overlayRt);
                MaterialLayout.SetLayout(overlayRt, ignoreLayout: true);

                _stateLayerSdf = overlayRt.gameObject.AddComponent<SdfRoundedImage>();
                _stateLayerSdf.raycastTarget = false;
                _stateLayerSdf.EnableDither = false;
                _stateLayerSdf.color = Color.clear;
            }

            SyncOverlayShape(_stateLayerSdf);
            _stateLayerSdf.transform.SetAsLastSibling();
            return _stateLayerSdf;
        }

        private void SyncOverlayShape(SdfRoundedImage overlay)
        {
            if (_rootSdf != null)
            {
                if (_rootSdf.IsPill)
                {
                    overlay.IsPill = true;
                }
                else
                {
                    overlay.CornerRadii = _rootSdf.CornerRadii;
                }
            }
            else
            {
                overlay.SetUniformRadius(MaterialTokens.RadiusChip);
            }
        }

        private void AnimateStateLayer(bool hovered)
        {
            if (hovered && !FeedbackEnabled)
            {
                return;
            }

            if (!hovered && _stateLayerSdf == null)
            {
                return;
            }

            var layer = EnsureStateLayerOverlay();
            if (layer == null)
            {
                return;
            }

            var (rgb, hoverAlpha, _) = ResolveStateLayerPalette();
            float targetAlpha = hovered ? hoverAlpha : 0f;

            layer.DOKill();
            if (hovered && !layer.gameObject.activeSelf)
            {
                layer.color = MaterialTokens.WithAlpha(rgb, 0f);
                layer.gameObject.SetActive(true);
            }

            if (MaterialMotion.ReducedMotion || !layer.gameObject.activeInHierarchy)
            {
                layer.color = MaterialTokens.WithAlpha(rgb, targetAlpha);
                if (!hovered)
                {
                    layer.gameObject.SetActive(false);
                }
                return;
            }

            Color startColor = MaterialTokens.WithAlpha(rgb, layer.color.a);
            layer.color = startColor;
            Color endColor = MaterialTokens.WithAlpha(rgb, targetAlpha);

            DOTween.To(() => layer.color, c => layer.color = c, endColor, MaterialMotion.HoverFadeSeconds)
                .SetEase(Ease.OutQuad)
                .SetUpdate(true)
                .SetLink(layer.gameObject)
                .SetTarget(layer)
                .OnComplete(() =>
                {
                    if (!hovered && !_isHovered && layer != null)
                    {
                        layer.gameObject.SetActive(false);
                    }
                });
        }

        private void EnsureRippleNodes()
        {
            CacheRootComponents();
            if (_rt == null)
            {
                return;
            }

            if (_rippleClipHost == null)
            {
                _rippleClipHost = MaterialLayout.CreateChild(_rt, "__M3RippleClip");
                MaterialLayout.SetLayout(_rippleClipHost, ignoreLayout: true);
                _rippleClipHost.gameObject.AddComponent<RectMask2D>();

                _rippleDiscRt = MaterialLayout.CreateChild(_rippleClipHost, "RippleDisc");
                _rippleDiscRt.anchorMin = new Vector2(0.5f, 0.5f);
                _rippleDiscRt.anchorMax = new Vector2(0.5f, 0.5f);
                _rippleDiscRt.pivot = new Vector2(0.5f, 0.5f);

                _rippleDiscImg = _rippleDiscRt.gameObject.AddComponent<Image>();
                _rippleDiscImg.sprite = MaterialMotion.GetRippleDiscSprite();
                _rippleDiscImg.raycastTarget = false;
                _rippleDiscImg.color = Color.clear;
                _rippleDiscRt.gameObject.SetActive(false);
            }

            Rect r = _rt.rect;
            float minDim = Mathf.Min(Mathf.Abs(r.width), Mathf.Abs(r.height));
            float inset = minDim > 20f ? Mathf.Min(3f, minDim * 0.06f) : 0f;
            MaterialLayout.Stretch(_rippleClipHost, inset, inset, inset, inset);
            _rippleClipHost.SetAsLastSibling();
        }

        private void PlayRippleFromScreenPoint(Vector2 screenPoint, Camera? eventCamera)
        {
            if (MaterialMotion.ReducedMotion || !FeedbackEnabled)
            {
                return;
            }

            EnsureRippleNodes();
            if (_rippleClipHost == null)
            {
                return;
            }

            Vector2 localPoint = Vector2.zero;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_rippleClipHost, screenPoint, eventCamera, out localPoint))
            {
                localPoint = Vector2.zero;
            }

            PlayRippleLocal(localPoint);
        }

        private void PlayRippleLocal(Vector2 localOrigin)
        {
            if (MaterialMotion.ReducedMotion || !FeedbackEnabled)
            {
                return;
            }

            EnsureRippleNodes();
            if (_rippleClipHost == null || _rippleDiscRt == null || _rippleDiscImg == null || !_rippleClipHost.gameObject.activeInHierarchy)
            {
                return;
            }

            Rect bounds = _rippleClipHost.rect;
            float w = Mathf.Max(24f, bounds.width);
            float h = Mathf.Max(24f, bounds.height);

            // Distance to farthest corner from click point so the ink wave fills the entire surface cleanly
            float maxDx = Mathf.Max(Mathf.Abs(localOrigin.x - bounds.xMin), Mathf.Abs(bounds.xMax - localOrigin.x));
            float maxDy = Mathf.Max(Mathf.Abs(localOrigin.y - bounds.yMin), Mathf.Abs(bounds.yMax - localOrigin.y));
            float targetDiameter = Mathf.Clamp(Mathf.Sqrt(maxDx * maxDx + maxDy * maxDy) * 2.25f, 48f, 1100f);

            var (rgb, _, peakAlpha) = ResolveStateLayerPalette();

            _rippleDiscRt.DOKill();
            _rippleDiscImg.DOKill();

            _rippleDiscRt.gameObject.SetActive(true);
            _rippleDiscRt.anchoredPosition = localOrigin;
            _rippleDiscRt.sizeDelta = new Vector2(targetDiameter, targetDiameter);
            _rippleDiscRt.localScale = new Vector3(0.14f, 0.14f, 1f);
            _rippleDiscImg.color = MaterialTokens.WithAlpha(rgb, peakAlpha);

            _rippleDiscRt.DOScale(1f, MaterialMotion.RippleSeconds)
                .SetEase(Ease.OutCubic)
                .SetUpdate(true)
                .SetLink(_rippleDiscRt.gameObject)
                .SetTarget(_rippleDiscRt);

            Color endCol = MaterialTokens.WithAlpha(rgb, 0f);
            DOTween.To(() => _rippleDiscImg.color, c => _rippleDiscImg.color = c, endCol, MaterialMotion.RippleSeconds)
                .SetEase(Ease.OutQuad)
                .SetUpdate(true)
                .SetLink(_rippleDiscImg.gameObject)
                .SetTarget(_rippleDiscImg)
                .OnComplete(() =>
                {
                    if (_rippleDiscRt != null)
                    {
                        _rippleDiscRt.gameObject.SetActive(false);
                    }
                });
        }

        private void OnDisable()
        {
            _isHovered = false;
            _isPressed = false;

            if (_rt != null)
            {
                _rt.DOKill();
                _rt.localScale = Vector3.one;
            }
            else
            {
                transform.DOKill();
                transform.localScale = Vector3.one;
            }

            if (_stateLayerSdf != null)
            {
                _stateLayerSdf.DOKill();
                _stateLayerSdf.color = Color.clear;
                _stateLayerSdf.gameObject.SetActive(false);
            }

            if (_rippleDiscRt != null)
            {
                _rippleDiscRt.DOKill();
                _rippleDiscRt.gameObject.SetActive(false);
            }

            if (_rippleDiscImg != null)
            {
                _rippleDiscImg.DOKill();
                _rippleDiscImg.color = Color.clear;
            }
        }
    }
}
