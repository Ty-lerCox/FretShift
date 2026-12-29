#nullable enable
using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using YARG.UI.Material10Ft;

namespace YARG.Menu.Persistent
{
    /// <summary>
    /// FretShift AAA UI v3 Floating Stage Notification Pill (Screen V3-15).
    /// Compact 58px GPU-SDF full-pill obsidian capsule with circular semantic icon pip,
    /// subtle specular border, soft drop shadow, inset 3px countdown progress hairline,
    /// smooth 180ms slide+fade motion, and in-place coalescing support.
    /// </summary>
    public class Toast : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler
    {
        private const float PILL_HEIGHT = 58f;
        private const float PILL_MIN_WIDTH = 390f;
        private const float PILL_MAX_WIDTH = 460f;
        private const float ENTER_MS = 0.18f;
        private const float EXIT_MS = 0.18f;
        private const float EVICT_MS = 0.16f;

        // Legacy serialized fields kept intact for prefab deserialization safety
        [SerializeField] private Image? _icon;
        [SerializeField] private TextMeshProUGUI? _title;
        [SerializeField] private TextMeshProUGUI? _message;
        [SerializeField] private Image? _background;
        [SerializeField] private CanvasGroup? _canvasGroup;

        private CanvasGroup _v3Group = null!;
        private RectTransform _contentSlideRt = null!;
        private TextMeshProUGUI _v3Title = null!;
        private TextMeshProUGUI _v3Subtitle = null!;
        private RectTransform _progressFillRt = null!;
        private RectTransform _badgeCountRt = null!;
        private TextMeshProUGUI _badgeCountTxt = null!;

        private Action? _onClick;
        private float _duration = 4.0f;
        private float _elapsed;
        private float _progressMaxWidth;
        private int _coalesceCount = 1;
        private bool _canInteract;
        private bool _isHovered;
        private bool _isStaticPreview;
        private Coroutine? _lifeRoutine;

        public string DedupeKey { get; private set; } = string.Empty;
        public bool IsErrorVariant { get; private set; }
        public bool IsExiting { get; private set; }
        public bool IsDisposed { get; private set; }

        public void Initialize(string type, string message, Sprite icon, Color color, Action? onClick)
        {
            InitializeV3Pill(
                dedupeKey: $"{type}|{message}",
                title: type,
                subtitle: message,
                accentColor: color,
                iconName: "check_circle",
                fallbackSprite: icon,
                durationSeconds: string.Equals(type, "Error", StringComparison.OrdinalIgnoreCase) ? 6.0f : 4.0f,
                isErrorVariant: string.Equals(type, "Error", StringComparison.OrdinalIgnoreCase),
                onClick: onClick);
        }

        public void InitializeV3Pill(
            string dedupeKey,
            string title,
            string subtitle,
            Color accentColor,
            string iconName,
            Sprite? fallbackSprite,
            float durationSeconds,
            bool isErrorVariant,
            Action? onClick)
        {
            DedupeKey = dedupeKey;
            IsErrorVariant = isErrorVariant;
            _duration = Mathf.Max(1.0f, durationSeconds);
            _elapsed = 0f;
            _onClick = onClick;
            _isStaticPreview = false;
            IsExiting = false;
            IsDisposed = false;

            BuildPillVisuals(title, subtitle, accentColor, iconName, fallbackSprite, initialProgress: 1f);
            _lifeRoutine = StartCoroutine(LifecycleCoroutine());
        }

        public void InitializeStaticPreview(
            string title,
            string subtitle,
            Color accentColor,
            string iconName,
            Sprite? fallbackSprite,
            float progressFraction)
        {
            _isStaticPreview = true;
            BuildPillVisuals(title, subtitle, accentColor, iconName, fallbackSprite, Mathf.Clamp01(progressFraction));
            _v3Group.alpha = 1f;
            _contentSlideRt.anchoredPosition = Vector2.zero;
        }

        public void CoalesceUpdate(string title, string subtitle, Action? onClick)
        {
            if (IsExiting || IsDisposed) return;
            _coalesceCount++;
            _elapsed = 0f;
            _onClick = onClick ?? _onClick;
            _v3Title.text = title;
            _v3Subtitle.text = subtitle;
            _v3Subtitle.gameObject.SetActive(!string.IsNullOrWhiteSpace(subtitle));
            _badgeCountRt.gameObject.SetActive(_coalesceCount > 1);
            _badgeCountTxt.text = $"x{_coalesceCount}";
            UpdateProgressBar(1f);
        }

        public void DismissImmediateSmooth(bool evictUpward = false)
        {
            if (IsExiting || IsDisposed) return;
            IsExiting = true;
            _canInteract = false;
            if (_lifeRoutine != null)
            {
                StopCoroutine(_lifeRoutine);
                _lifeRoutine = null;
            }
            StartCoroutine(ExitCoroutine(evictUpward ? EVICT_MS : EXIT_MS, evictUpward));
        }

        private void BuildPillVisuals(
            string title,
            string subtitle,
            Color accentColor,
            string iconName,
            Sprite? fallbackSprite,
            float initialProgress)
        {
            var rt = (RectTransform) transform;
            float pillWidth = _isStaticPreview ? 460f : Mathf.Clamp(Mathf.Max(PILL_MIN_WIDTH, 160f + title.Length * 9f), PILL_MIN_WIDTH, PILL_MAX_WIDTH);
            rt.sizeDelta = new Vector2(pillWidth, PILL_HEIGHT);
            if (_isStaticPreview)
            {
                MaterialLayout.SetLayout(rt, width: pillWidth, height: PILL_HEIGHT, flexW: 0f, flexH: 0f);
            }

            _v3Group = gameObject.GetComponent<CanvasGroup>() ?? gameObject.AddComponent<CanvasGroup>();
            _v3Group.alpha = _isStaticPreview ? 1f : 0f;
            _v3Group.blocksRaycasts = !_isStaticPreview;

            var slideGo = new GameObject("PillSlideBody", typeof(RectTransform));
            slideGo.layer = 5;
            slideGo.transform.SetParent(transform, false);
            _contentSlideRt = (RectTransform) slideGo.transform;
            MaterialLayout.Stretch(_contentSlideRt);

            // Frosted obsidian GPU-SDF full capsule (radius 999px)
            var bg = MaterialLayout.CreateSdfPill(
                _contentSlideRt,
                "CapsuleBg",
                new Color(24f / 255f, 22f / 255f, 20f / 255f, 0.94f),
                borderColor: new Color(247f / 255f, 243f / 255f, 235f / 255f, 0.11f),
                borderThickness: 1f,
                shadowSoftness: 18f,
                shadowOffsetY: -6f,
                shadowAlpha: 0.45f,
                raycastTarget: !_isStaticPreview);
            MaterialLayout.Stretch(bg.rectTransform);

            // Inner horizontal layout
            var row = MaterialLayout.CreateChild(bg.rectTransform, "ContentRow");
            MaterialLayout.Stretch(row);
            MaterialLayout.AddHLayout(row, spacing: 12f, padding: new RectOffset(12, 18, 0, 2), align: TextAnchor.MiddleLeft);

            // 36px Circular Semantic Icon Pip
            var pip = MaterialLayout.CreateSdfPill(
                row,
                "IconPip",
                MaterialTokens.WithAlpha(accentColor, 0.18f),
                borderColor: MaterialTokens.WithAlpha(accentColor, 0.35f),
                borderThickness: 1f).rectTransform;
            MaterialLayout.SetLayout(pip, width: 36f, height: 36f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(pip, align: TextAnchor.MiddleCenter);

            var iconImg = MaterialLayout.CreateIcon(pip, iconName, 19f, accentColor);
            if (iconImg == null && fallbackSprite != null)
            {
                var fbRt = MaterialLayout.CreateChild(pip, "FallbackIcon");
                MaterialLayout.SetLayout(fbRt, width: 19f, height: 19f, flexW: 0f, flexH: 0f);
                var fbImg = fbRt.gameObject.AddComponent<Image>();
                fbImg.sprite = fallbackSprite;
                fbImg.preserveAspect = true;
                fbImg.color = accentColor;
                fbImg.raycastTarget = false;
            }

            // Title + Subtitle Column
            var textCol = MaterialLayout.CreateChild(row, "TextCol");
            MaterialLayout.SetLayout(textCol, flexW: 1f, flexH: 0f, minW: 0f);
            MaterialLayout.AddVLayout(textCol, spacing: 1f, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: false);

            _v3Title = MaterialLayout.CreateText(textCol, title, 15f, MaterialTokens.OnSurface, FontWeight.Bold);
            MaterialLayout.SetLayout(_v3Title, height: 21f, flexW: 1f, flexH: 0f);

            _v3Subtitle = MaterialLayout.CreateText(textCol, subtitle, 12.2f, MaterialTokens.OnSurfaceVariant, FontWeight.Medium);
            MaterialLayout.SetLayout(_v3Subtitle, height: 17f, flexW: 1f, flexH: 0f);
            _v3Subtitle.gameObject.SetActive(!string.IsNullOrWhiteSpace(subtitle));

            // Optional Coalesce Counter Badge (x2, x3...)
            var badgeBg = MaterialLayout.CreateSdfPill(row, "CoalesceBadge", MaterialTokens.WithAlpha(accentColor, 0.22f));
            _badgeCountRt = badgeBg.rectTransform;
            MaterialLayout.SetLayout(_badgeCountRt, height: 22f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(_badgeCountRt, padding: new RectOffset(8, 8, 0, 0), align: TextAnchor.MiddleCenter);
            _badgeCountTxt = MaterialLayout.CreateText(_badgeCountRt, "x2", 11.5f, accentColor, FontWeight.Bold, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.SetLayout(_badgeCountTxt, height: 16f);
            _badgeCountRt.gameObject.SetActive(false);

            // Inset 3px countdown progress hairline cleanly inside the flat bottom rim of the pill
            _progressMaxWidth = Mathf.Max(60f, pillWidth - 88f);
            var progTrack = MaterialLayout.CreateChild(bg.rectTransform, "CountdownTrack");
            progTrack.anchorMin = new Vector2(0f, 0f);
            progTrack.anchorMax = new Vector2(1f, 0f);
            progTrack.pivot = new Vector2(0f, 0f);
            progTrack.offsetMin = new Vector2(44f, 3f);
            progTrack.offsetMax = new Vector2(-44f, 6f);

            var progFill = MaterialLayout.CreateSdfSurface(progTrack, "CountdownFill", accentColor, radius: 1.5f);
            _progressFillRt = progFill.rectTransform;
            _progressFillRt.anchorMin = new Vector2(0f, 0f);
            _progressFillRt.anchorMax = new Vector2(Mathf.Clamp01(initialProgress), 1f);
            _progressFillRt.offsetMin = Vector2.zero;
            _progressFillRt.offsetMax = Vector2.zero;
        }

        private void UpdateProgressBar(float frac)
        {
            if (_progressFillRt == null) return;
            _progressFillRt.anchorMax = new Vector2(Mathf.Clamp01(frac), 1f);
        }

        private IEnumerator LifecycleCoroutine()
        {
            _canInteract = true;

            // 180ms smooth horizontal slide + fade in
            float t = 0f;
            while (t < ENTER_MS)
            {
                t += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(t / ENTER_MS);
                float eased = 1f - (1f - u) * (1f - u) * (1f - u);
                _v3Group.alpha = eased;
                _contentSlideRt.anchoredPosition = new Vector2(Mathf.Lerp(32f, 0f, eased), 0f);
                yield return null;
            }
            _v3Group.alpha = 1f;
            _contentSlideRt.anchoredPosition = Vector2.zero;

            // Countdown (paused while pointer hovers)
            while (_elapsed < _duration)
            {
                if (!_isHovered)
                {
                    _elapsed += Time.unscaledDeltaTime;
                }
                UpdateProgressBar(1f - _elapsed / _duration);
                yield return null;
            }

            if (!IsExiting)
            {
                IsExiting = true;
                _canInteract = false;
                yield return ExitCoroutine(EXIT_MS, evictUpward: false);
            }
        }

        private IEnumerator ExitCoroutine(float duration, bool evictUpward)
        {
            float t = 0f;
            float startAlpha = _v3Group.alpha;
            Vector2 startPos = _contentSlideRt.anchoredPosition;
            Vector2 endPos = evictUpward ? new Vector2(0f, 18f) : new Vector2(28f, 0f);

            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(t / duration);
                _v3Group.alpha = Mathf.Lerp(startAlpha, 0f, u);
                _contentSlideRt.anchoredPosition = Vector2.Lerp(startPos, endPos, u);
                yield return null;
            }

            IsDisposed = true;
            Destroy(gameObject);
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (_isStaticPreview || !_canInteract || IsExiting) return;
            _onClick?.Invoke();
            DismissImmediateSmooth(evictUpward: false);
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (_isStaticPreview) return;
            _isHovered = true;
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (_isStaticPreview) return;
            _isHovered = false;
        }
    }
}
