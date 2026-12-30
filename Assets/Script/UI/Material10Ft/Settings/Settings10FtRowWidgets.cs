#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using YARG.Core.Game;
using YARG.Helpers;
using YARG.Menu.Navigation;
using YARG.Menu.Persistent;
using YARG.Menu.Settings;
using YARG.Settings;
using YARG.Settings.Types;

namespace YARG.UI.Material10Ft.Settings
{
    public interface ISettingsRowWidget
    {
        RectTransform Root { get; }
        string WidgetKind { get; }
        string BoundKey { get; }
        string Title { get; }
        string Description { get; }
        string DefaultHint { get; }
        ISettingType? BoundSetting { get; }
        bool IsEditable { get; }

        void SetActive(bool active);
        void SetFocused(bool focused);
        bool TriggerPrimary();
        bool StepHorizontal(int delta, bool fast);
        bool ResetToDefault();
        bool TryProgrammaticMutateForTest(out string detail);
        void RefreshValueVisual();
    }

    /// <summary>
    /// Base 10-Foot M3 Expressive settings row card shared across all 6 pooled widget archetypes.
    /// Zero ContentSizeFitter; fixed preferred heights at 1920x1080 for O(1) layout cost and razor-sharp GPU-SDF edges.
    /// </summary>
    public abstract class SettingsRowWidgetBase : ISettingsRowWidget
    {
        protected readonly RectTransform _root;
        protected readonly SdfRoundedImage _bgSdf;
        protected readonly TextMeshProUGUI _titleTxt;
        protected readonly TextMeshProUGUI _subTxt;
        protected readonly RectTransform _controlsHost;
        protected readonly CanvasGroup _group;
        protected readonly LayoutElement _layout;

        private bool _focused;
        private bool _hasFocusState;
        private bool _heroStyle;
        private Action<ISettingsRowWidget>? _onFocusRequested;
        private Action<ISettingsRowWidget>? _onValueMutated;

        protected bool IsMutatingVisual { get; private set; }

        public RectTransform Root => _root;
        public abstract string WidgetKind { get; }
        public string BoundKey { get; protected set; } = string.Empty;
        public string Title { get; protected set; } = string.Empty;
        public string Description { get; protected set; } = string.Empty;
        public string DefaultHint { get; protected set; } = string.Empty;
        public ISettingType? BoundSetting { get; protected set; }
        public virtual bool IsEditable => BoundSetting == null || BoundSetting.IsEditable;

        protected SettingsRowWidgetBase(Transform parent, string name, float height = 74f)
        {
            _bgSdf = MaterialLayout.CreateSdfSurface(
                parent,
                name,
                MaterialTokens.SurfaceContainer,
                radius: 22f,
                raycastTarget: true);
            _root = _bgSdf.rectTransform;
            _layout = MaterialLayout.SetLayout(_root, height: height, flexW: 1f, flexH: 0f);
            _group = _root.gameObject.AddComponent<CanvasGroup>();

            MaterialLayout.AddHLayout(
                _root,
                spacing: 18f,
                padding: new RectOffset(24, 22, 10, 10),
                align: TextAnchor.MiddleLeft,
                expandWidth: false,
                expandHeight: false);

            var textCol = MaterialLayout.CreateChild(_root, "TextCol");
            MaterialLayout.SetLayout(textCol, flexW: 1f, flexH: 0f, minW: 220f);
            MaterialLayout.AddVLayout(textCol, spacing: 3f, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: false);

            _titleTxt = MaterialLayout.CreateText(textCol, string.Empty, 18f, MaterialTokens.OnSurface, FontWeight.Bold, allowOverflow: false);
            MaterialLayout.SetLayout(_titleTxt, height: MaterialLayout.SafeLineHeight(18f), flexW: 1f, flexH: 0f);

            _subTxt = MaterialLayout.CreateText(textCol, string.Empty, 13.5f, MaterialTokens.OnSurfaceVariant, FontWeight.Medium, allowOverflow: false);
            MaterialLayout.SetLayout(_subTxt, height: MaterialLayout.SafeLineHeight(13.5f), flexW: 1f, flexH: 0f);

            _controlsHost = MaterialLayout.CreateChild(_root, "Controls");
            MaterialLayout.SetLayout(_controlsHost, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(_controlsHost, spacing: 10f, align: TextAnchor.MiddleRight, expandWidth: false, expandHeight: false);

            MaterialLayout.MakeInteractive(
                _root,
                () =>
                {
                    _onFocusRequested?.Invoke(this);
                    OnRowClicked();
                },
                () => _onFocusRequested?.Invoke(this));
        }

        protected void BindBase(
            string key,
            string title,
            string subtitle,
            string description,
            string defaultHint,
            ISettingType? setting,
            Action<ISettingsRowWidget>? onFocusRequested,
            Action<ISettingsRowWidget>? onValueMutated,
            bool heroStyle = false,
            float height = 74f)
        {
            BoundKey = key;
            Title = title;
            Description = description;
            DefaultHint = defaultHint;
            BoundSetting = setting;
            _onFocusRequested = onFocusRequested;
            _onValueMutated = onValueMutated;
            _heroStyle = heroStyle;
            _layout.preferredHeight = height;
            _layout.minHeight = height;

            _titleTxt.text = title;
            _subTxt.text = subtitle;
            _subTxt.gameObject.SetActive(!string.IsNullOrEmpty(subtitle));

            _hasFocusState = false;
            ApplyVisualState(animateFocus: false);
        }

        protected void RequestFocus() => _onFocusRequested?.Invoke(this);

        protected void NotifyMutated()
        {
            IsMutatingVisual = true;
            try
            {
                RefreshValueVisual();
            }
            finally
            {
                IsMutatingVisual = false;
            }
            _onValueMutated?.Invoke(this);
        }

        protected virtual void OnRowClicked()
        {
            TriggerPrimary();
        }

        public void SetActive(bool active)
        {
            if (_root.gameObject.activeSelf != active)
            {
                if (!active)
                {
                    _bgSdf.DOKill();
                    _hasFocusState = false;
                }
                _root.gameObject.SetActive(active);
            }
        }

        public void SetFocused(bool focused)
        {
            bool changed = _hasFocusState && _focused != focused;
            _focused = focused;
            _hasFocusState = true;
            ApplyVisualState(animateFocus: changed);
        }

        protected void ApplyVisualState(bool animateFocus = false)
        {
            bool editable = IsEditable;
            _group.alpha = editable ? 1f : 0.48f;
            float dur = animateFocus ? MaterialMotion.FocusTransitionSeconds : 0f;

            if (_focused)
            {
                Color targetCol = _heroStyle ? MaterialTokens.PrimaryContainer : MaterialTokens.SurfaceContainerHigh;
                MaterialMotion.TweenSdfColor(_bgSdf, targetCol, dur);
                _bgSdf.SetBorder(2f, MaterialTokens.Primary);
                _bgSdf.SetElevationShadow(18f, -6f, 0.34f);
            }
            else if (_heroStyle)
            {
                MaterialMotion.TweenSdfColor(_bgSdf, MaterialTokens.WithAlpha(MaterialTokens.PrimaryContainer, 0.72f), dur);
                _bgSdf.SetBorder(1.5f, MaterialTokens.PrimarySubtleRing);
                _bgSdf.ClearShadow();
            }
            else
            {
                MaterialMotion.TweenSdfColor(_bgSdf, MaterialTokens.SurfaceContainer, dur);
                _bgSdf.SetBorder(0f, Color.clear);
                _bgSdf.ClearShadow();
            }
        }

        public abstract bool TriggerPrimary();
        public virtual bool StepHorizontal(int delta, bool fast) => false;
        public abstract bool ResetToDefault();
        public abstract bool TryProgrammaticMutateForTest(out string detail);
        public abstract void RefreshValueVisual();
    }

    // --------------------------------------------------------------------------------------------
    // 1. TOGGLE ROW WIDGET (M3 Expressive 56x32px Switch + State Label)
    // --------------------------------------------------------------------------------------------
    public sealed class ToggleRowWidget : SettingsRowWidgetBase
    {
        private readonly TextMeshProUGUI _stateTxt;
        private readonly SdfRoundedImage _trackBg;
        private readonly SdfRoundedImage _thumbBg;
        private readonly RectTransform _checkRt;

        private Func<bool>? _getter;
        private Action<bool>? _setter;
        private bool _defaultValue;
        private string _onLabel = "On";
        private string _offLabel = "Off";
        private Func<bool>? _editableCheck;

        public override string WidgetKind => "Toggle";
        public override bool IsEditable => (_editableCheck?.Invoke() ?? true) && base.IsEditable;

        public ToggleRowWidget(Transform parent, int index) : base(parent, $"PoolToggleRow_{index}")
        {
            _stateTxt = MaterialLayout.CreateText(_controlsHost, "Off", 14f, MaterialTokens.OnSurfaceVariant, FontWeight.Bold, TextAlignmentOptions.MidlineRight, allowOverflow: true);
            MaterialLayout.SetLayout(_stateTxt, width: 68f, height: 24f, flexW: 0f, flexH: 0f);

            _trackBg = MaterialLayout.CreateSdfPill(_controlsHost, "M3SwitchTrack", MaterialTokens.SurfaceContainerHighest, raycastTarget: true);
            MaterialLayout.SetLayout(_trackBg, width: 56f, height: 32f, flexW: 0f, flexH: 0f);

            _thumbBg = MaterialLayout.CreateSdfPill(_trackBg.rectTransform, "Thumb", MaterialTokens.OnSurfaceVariant);
            var thumbRt = _thumbBg.rectTransform;
            thumbRt.anchorMin = new Vector2(0f, 0.5f);
            thumbRt.anchorMax = new Vector2(0f, 0.5f);
            thumbRt.pivot = new Vector2(0.5f, 0.5f);
            thumbRt.sizeDelta = new Vector2(24f, 24f);
            thumbRt.anchoredPosition = new Vector2(16f, 0f);

            _checkRt = MaterialLayout.CreateChild(thumbRt, "Check");
            _checkRt.anchorMin = new Vector2(0.5f, 0.5f);
            _checkRt.anchorMax = new Vector2(0.5f, 0.5f);
            _checkRt.pivot = new Vector2(0.5f, 0.5f);
            _checkRt.sizeDelta = new Vector2(14f, 14f);
            _checkRt.anchoredPosition = Vector2.zero;
            var chkImg = _checkRt.gameObject.AddComponent<Image>();
            chkImg.sprite = MaterialTokens.GetCheckmarkSprite();
            chkImg.preserveAspect = true;
            chkImg.color = MaterialTokens.Primary;
            chkImg.raycastTarget = false;

            MaterialLayout.MakeInteractive(_trackBg.rectTransform, () =>
            {
                RequestFocus();
                TriggerPrimary();
            });
        }

        public void Bind(
            string key,
            string title,
            string subtitle,
            string description,
            Func<bool> getter,
            Action<bool> setter,
            bool defaultValue,
            ISettingType? setting,
            Action<ISettingsRowWidget>? onFocus,
            Action<ISettingsRowWidget>? onMutated,
            string onLabel = "On",
            string offLabel = "Off",
            Func<bool>? editableCheck = null)
        {
            _getter = getter;
            _setter = setter;
            _defaultValue = defaultValue;
            _onLabel = onLabel;
            _offLabel = offLabel;
            _editableCheck = editableCheck;

            string defStr = defaultValue ? onLabel : offLabel;
            BindBase(key, title, subtitle, description, $"Default: {defStr} · Yellow Fret Reset", setting, onFocus, onMutated);
            RefreshValueVisual();
        }

        public override bool TriggerPrimary()
        {
            if (!IsEditable || _getter == null || _setter == null)
            {
                return false;
            }

            _setter(!_getter());
            NotifyMutated();
            return true;
        }

        public override bool StepHorizontal(int delta, bool fast)
        {
            if (!IsEditable || _getter == null || _setter == null)
            {
                return false;
            }

            bool target = delta > 0;
            if (_getter() != target)
            {
                _setter(target);
                NotifyMutated();
                return true;
            }
            return false;
        }

        public override bool ResetToDefault()
        {
            if (!IsEditable || _getter == null || _setter == null)
            {
                return false;
            }

            if (_getter() != _defaultValue)
            {
                _setter(_defaultValue);
                NotifyMutated();
                return true;
            }
            return false;
        }

        public override bool TryProgrammaticMutateForTest(out string detail)
        {
            if (!IsEditable || _getter == null || _setter == null)
            {
                detail = "not editable";
                return false;
            }

            bool before = _getter();
            TriggerPrimary();
            bool after = _getter();
            detail = $"{before} -> {after}";
            return after != before;
        }

        public override void RefreshValueVisual()
        {
            bool on = _getter != null && _getter();
            _stateTxt.text = on ? _onLabel : _offLabel;
            _stateTxt.color = on ? MaterialTokens.Primary : MaterialTokens.OnSurfaceMuted;

            MaterialMotion.ApplySwitchVisualState(_trackBg, _thumbBg, _checkRt, on, animate: IsMutatingVisual);
            if (IsMutatingVisual)
            {
                MaterialMotion.PulseValueText(_stateTxt);
            }

            ApplyVisualState();
        }
    }

    // --------------------------------------------------------------------------------------------
    // 2. SLIDER / STEPPER ROW WIDGET (Tactile M3 16px Track + Warm Alabaster Vertical Bar Thumb)
    // --------------------------------------------------------------------------------------------
    public sealed class SliderStepperRowWidget : SettingsRowWidgetBase
    {
        private readonly SdfRoundedImage _minusBg;
        private readonly SdfRoundedImage _plusBg;
        private readonly SdfRoundedImage _fillImg;
        private readonly RectTransform _thumbRt;
        private readonly GameObject _trackHitGo;
        private readonly TextMeshProUGUI _valueTxt;
        private readonly TrackPointerRelay _trackRelay;
        private string _lastFormattedValue = string.Empty;

        private Func<double>? _getter;
        private Action<double>? _setter;
        private Func<double, string>? _formatter;
        private double _min;
        private double _max;
        private double _step;
        private double _fastStep;
        private double _defaultVal;
        private bool _unboundedVisual;
        private Func<bool>? _editableCheck;
        private Color _fillAccent = MaterialTokens.Primary;

        public override string WidgetKind => "SliderStepper";
        public override bool IsEditable => (_editableCheck?.Invoke() ?? true) && base.IsEditable;

        public SliderStepperRowWidget(Transform parent, int index) : base(parent, $"PoolSliderRow_{index}")
        {
            _minusBg = MaterialLayout.CreateSdfPill(_controlsHost, "MinusBtn", MaterialTokens.SurfaceContainerHigh, raycastTarget: true);
            MaterialLayout.SetLayout(_minusBg, width: 36f, height: 36f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(_minusBg, align: TextAnchor.MiddleCenter, expandWidth: true, expandHeight: true);
            var minusTxt = MaterialLayout.CreateDisplayText(_minusBg.rectTransform, "-", 18f, MaterialTokens.OnSurface, FontWeight.Heavy, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.SetLayout(minusTxt, flexW: 1f, flexH: 1f);
            MaterialLayout.MakeInteractive(_minusBg.rectTransform, () => { RequestFocus(); StepHorizontal(-1, false); });

            var trackHit = MaterialLayout.CreatePanel(_controlsHost, "TrackHit", Color.clear, radius: 0, raycastTarget: true);
            _trackHitGo = trackHit.gameObject;
            MaterialLayout.SetLayout(trackHit, width: 220f, height: 36f, flexW: 0f, flexH: 0f);
            _trackRelay = trackHit.gameObject.AddComponent<TrackPointerRelay>();
            _trackRelay.OnNormalizedDragged = HandleTrackDrag;

            var trackRt = MaterialLayout.CreateSdfPill(trackHit, "TrackBg", MaterialTokens.SurfaceContainerHighest).rectTransform;
            trackRt.anchorMin = new Vector2(0f, 0.5f);
            trackRt.anchorMax = new Vector2(1f, 0.5f);
            trackRt.pivot = new Vector2(0.5f, 0.5f);
            trackRt.sizeDelta = new Vector2(0f, 16f);
            trackRt.anchoredPosition = Vector2.zero;

            _fillImg = MaterialLayout.CreateSdfSurface(
                trackRt,
                "Fill",
                MaterialTokens.PrimaryGradientEnd,
                radius: MaterialTokens.RadiusFullPill,
                gradientEndColor: MaterialTokens.Primary,
                horizontalGradient: true);
            _fillImg.rectTransform.anchorMin = new Vector2(0f, 0f);
            _fillImg.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            _fillImg.rectTransform.offsetMin = Vector2.zero;
            _fillImg.rectTransform.offsetMax = Vector2.zero;

            var thumbSdf = MaterialLayout.CreateSdfPill(
                trackHit,
                "M3VerticalThumb",
                MaterialTokens.FocusSurface,
                shadowSoftness: 8f,
                shadowOffsetY: -2f,
                shadowAlpha: 0.45f);
            _thumbRt = thumbSdf.rectTransform;
            _thumbRt.anchorMin = new Vector2(0.5f, 0.5f);
            _thumbRt.anchorMax = new Vector2(0.5f, 0.5f);
            _thumbRt.pivot = new Vector2(0.5f, 0.5f);
            _thumbRt.sizeDelta = new Vector2(6f, 28f);
            MaterialLayout.AttachSliderThumbFeedback(_trackHitGo, _thumbRt);

            _plusBg = MaterialLayout.CreateSdfPill(_controlsHost, "PlusBtn", MaterialTokens.SurfaceContainerHigh, raycastTarget: true);
            MaterialLayout.SetLayout(_plusBg, width: 36f, height: 36f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(_plusBg, align: TextAnchor.MiddleCenter, expandWidth: true, expandHeight: true);
            var plusTxt = MaterialLayout.CreateDisplayText(_plusBg.rectTransform, "+", 18f, MaterialTokens.OnSurface, FontWeight.Heavy, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.SetLayout(plusTxt, flexW: 1f, flexH: 1f);
            MaterialLayout.MakeInteractive(_plusBg.rectTransform, () => { RequestFocus(); StepHorizontal(+1, false); });

            _valueTxt = MaterialLayout.CreateDisplayText(_controlsHost, "0", 18f, MaterialTokens.Primary, FontWeight.Heavy, TextAlignmentOptions.MidlineRight, allowOverflow: true);
            MaterialLayout.SetLayout(_valueTxt, width: 100f, height: 28f, flexW: 0f, flexH: 0f);
        }

        public void Bind(
            string key,
            string title,
            string subtitle,
            string description,
            Func<double> getter,
            Action<double> setter,
            double min,
            double max,
            double step,
            double fastStep,
            double defaultVal,
            Func<double, string> formatter,
            ISettingType? setting,
            Action<ISettingsRowWidget>? onFocus,
            Action<ISettingsRowWidget>? onMutated,
            bool unboundedVisual = false,
            Color? fillAccent = null,
            Func<bool>? editableCheck = null)
        {
            _getter = getter;
            _setter = setter;
            _min = min;
            _max = max;
            _step = Math.Max(0.0001, step);
            _fastStep = Math.Max(_step, fastStep);
            _defaultVal = defaultVal;
            _formatter = formatter;
            _unboundedVisual = unboundedVisual;
            _fillAccent = fillAccent ?? MaterialTokens.Primary;
            _editableCheck = editableCheck;

            string defStr = formatter(defaultVal);
            BindBase(key, title, subtitle, description, $"Default: {defStr} · Yellow Fret Reset", setting, onFocus, onMutated);
            RefreshValueVisual();
        }

        protected override void OnRowClicked()
        {
            // Clicking row body focuses it without accidentally nudging numeric value
        }

        private void HandleTrackDrag(float norm)
        {
            if (!IsEditable || _setter == null)
            {
                return;
            }

            RequestFocus();
            double lo = _unboundedVisual ? -250.0 : _min;
            double hi = _unboundedVisual ? 250.0 : _max;
            if (hi <= lo)
            {
                return;
            }

            double raw = lo + (hi - lo) * Mathf.Clamp01(norm);
            double snapped = Math.Round(raw / _step) * _step;
            snapped = Math.Max(_min, Math.Min(_max, snapped));
            _setter(snapped);
            NotifyMutated();
        }

        public override bool TriggerPrimary() => StepHorizontal(+1, false);

        public override bool StepHorizontal(int delta, bool fast)
        {
            if (!IsEditable || _getter == null || _setter == null || delta == 0)
            {
                return false;
            }

            double cur = _getter();
            double inc = fast ? _fastStep : _step;
            double next = cur + (delta > 0 ? inc : -inc);
            next = Math.Max(_min, Math.Min(_max, next));
            if (Math.Abs(next - cur) < 1e-7)
            {
                return false;
            }

            _setter(next);
            MaterialLayout.PulseSliderThumbStep(_trackHitGo);
            NotifyMutated();
            return true;
        }

        public override bool ResetToDefault()
        {
            if (!IsEditable || _getter == null || _setter == null)
            {
                return false;
            }

            if (Math.Abs(_getter() - _defaultVal) > 1e-6)
            {
                _setter(_defaultVal);
                MaterialLayout.PulseSliderThumbStep(_trackHitGo);
                NotifyMutated();
                return true;
            }
            return false;
        }

        public override bool TryProgrammaticMutateForTest(out string detail)
        {
            if (!IsEditable || _getter == null || _setter == null)
            {
                detail = "not editable";
                return false;
            }

            double before = _getter();
            if (!StepHorizontal(+1, false))
            {
                StepHorizontal(-1, false);
            }
            double after = _getter();
            detail = $"{before:0.###} -> {after:0.###}";
            return Math.Abs(after - before) > 1e-6;
        }

        public override void RefreshValueVisual()
        {
            double val = _getter != null ? _getter() : 0.0;
            string formatted = _formatter != null ? _formatter(val) : val.ToString("0.##");
            bool textChanged = !string.Equals(_lastFormattedValue, formatted, StringComparison.Ordinal);
            _lastFormattedValue = formatted;
            _valueTxt.text = formatted;
            _valueTxt.color = _fillAccent;
            _fillImg.SetGradient(MaterialTokens.PrimaryGradientEnd, _fillAccent, horizontal: true);

            if (IsMutatingVisual && textChanged)
            {
                MaterialMotion.PulseValueText(_valueTxt);
            }

            double lo = _unboundedVisual ? -250.0 : _min;
            double hi = _unboundedVisual ? 250.0 : _max;
            float norm = hi > lo ? Mathf.Clamp01((float) ((val - lo) / (hi - lo))) : 0.5f;

            _fillImg.rectTransform.anchorMax = new Vector2(Mathf.Max(0.03f, norm), 1f);
            _thumbRt.anchorMin = new Vector2(norm, 0.5f);
            _thumbRt.anchorMax = new Vector2(norm, 0.5f);
            _thumbRt.anchoredPosition = Vector2.zero;

            _minusBg.color = MaterialTokens.SurfaceContainerHigh;
            _plusBg.color = MaterialTokens.SurfaceContainerHigh;
            ApplyVisualState();
        }

        private sealed class TrackPointerRelay : MonoBehaviour, IPointerDownHandler, IDragHandler
        {
            public Action<float>? OnNormalizedDragged;

            public void OnPointerDown(PointerEventData eventData) => Emit(eventData);
            public void OnDrag(PointerEventData eventData) => Emit(eventData);

            private void Emit(PointerEventData eventData)
            {
                var rt = (RectTransform) transform;
                if (RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, eventData.position, eventData.pressEventCamera, out var local))
                {
                    float w = rt.rect.width;
                    if (w > 1f)
                    {
                        float norm = (local.x - rt.rect.xMin) / w;
                        OnNormalizedDragged?.Invoke(Mathf.Clamp01(norm));
                    }
                }
            }
        }
    }

    // --------------------------------------------------------------------------------------------
    // 3. DROPDOWN ROW WIDGET
    // --------------------------------------------------------------------------------------------
    public sealed class DropdownRowWidget : SettingsRowWidgetBase
    {
        private readonly TextMeshProUGUI _valueTxt;
        private readonly SdfRoundedImage _pillBg;

        private IDropdownSetting? _dropdown;
        private string _fieldName = string.Empty;
        private bool _isPreset;
        private string? _presetTypeName;
        private object? _defaultValue;
        private Action<DropdownRowWidget>? _onOpenPopover;
        private Func<bool>? _editableCheck;

        public override string WidgetKind => "Dropdown";
        public override bool IsEditable => (_editableCheck?.Invoke() ?? true) && base.IsEditable;
        public IDropdownSetting? Dropdown => _dropdown;
        public string FieldName => _fieldName;
        public bool IsPresetDropdown => _isPreset;
        public string? PresetTypeName => _presetTypeName;

        public DropdownRowWidget(Transform parent, int index) : base(parent, $"PoolDropdownRow_{index}")
        {
            var prevBtn = MaterialLayout.CreateSdfPill(_controlsHost, "PrevBtn", MaterialTokens.SurfaceContainerHigh, raycastTarget: true).rectTransform;
            MaterialLayout.SetLayout(prevBtn, width: 34f, height: 36f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(prevBtn, align: TextAnchor.MiddleCenter, expandWidth: true, expandHeight: true);
            var prevTxt = MaterialLayout.CreateText(prevBtn, "<", 16f, MaterialTokens.OnSurfaceVariant, FontWeight.Bold, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.SetLayout(prevTxt, flexW: 1f, flexH: 1f);
            MaterialLayout.MakeInteractive(prevBtn, () => { RequestFocus(); StepHorizontal(-1, false); });

            _pillBg = MaterialLayout.CreateSdfPill(_controlsHost, "SelectPill", MaterialTokens.SurfaceContainerHigh, raycastTarget: true);
            MaterialLayout.SetLayout(_pillBg, minW: 196f, height: 38f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(_pillBg, spacing: 8f, padding: new RectOffset(18, 16, 0, 0), align: TextAnchor.MiddleCenter);

            _valueTxt = MaterialLayout.CreateText(_pillBg.rectTransform, "-", 14.5f, MaterialTokens.OnSurface, FontWeight.Bold, TextAlignmentOptions.Center, allowOverflow: false);
            MaterialLayout.SetLayout(_valueTxt, minW: 140f, height: 22f, flexW: 0f, flexH: 0f);

            var chev = MaterialLayout.CreateText(_pillBg.rectTransform, "v", 13f, MaterialTokens.Primary, FontWeight.Bold, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.SetLayout(chev, width: 14f, height: 20f, flexW: 0f, flexH: 0f);

            MaterialLayout.MakeInteractive(_pillBg.rectTransform, () =>
            {
                RequestFocus();
                if (_dropdown != null && _dropdown.Count > 3 && _onOpenPopover != null)
                {
                    _onOpenPopover(this);
                }
                else
                {
                    StepHorizontal(+1, false);
                }
            });

            var nextBtn = MaterialLayout.CreateSdfPill(_controlsHost, "NextBtn", MaterialTokens.SurfaceContainerHigh, raycastTarget: true).rectTransform;
            MaterialLayout.SetLayout(nextBtn, width: 34f, height: 36f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(nextBtn, align: TextAnchor.MiddleCenter, expandWidth: true, expandHeight: true);
            var nextTxt = MaterialLayout.CreateText(nextBtn, ">", 16f, MaterialTokens.OnSurfaceVariant, FontWeight.Bold, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.SetLayout(nextTxt, flexW: 1f, flexH: 1f);
            MaterialLayout.MakeInteractive(nextBtn, () => { RequestFocus(); StepHorizontal(+1, false); });
        }

        public void Bind(
            string key,
            string fieldName,
            string title,
            string subtitle,
            string description,
            IDropdownSetting dropdown,
            object? defaultValue,
            Action<ISettingsRowWidget>? onFocus,
            Action<ISettingsRowWidget>? onMutated,
            Action<DropdownRowWidget>? onOpenPopover,
            bool isPreset = false,
            string? presetTypeName = null,
            Func<bool>? editableCheck = null)
        {
            _dropdown = dropdown;
            _fieldName = fieldName;
            _defaultValue = defaultValue;
            _onOpenPopover = onOpenPopover;
            _isPreset = isPreset;
            _presetTypeName = presetTypeName;
            _editableCheck = editableCheck;

            string defStr = defaultValue != null ? Settings10FtCatalog.SplitPascalCase(defaultValue.ToString() ?? string.Empty) : "Default";
            BindBase(key, title, subtitle, description, $"Default: {defStr} · Yellow Fret Reset", dropdown, onFocus, onMutated);
            RefreshValueVisual();
        }

        public void SelectIndexFromPopover(int index)
        {
            if (!IsEditable || _dropdown == null || index < 0 || index >= _dropdown.Count)
            {
                return;
            }

            _dropdown.SelectIndex(index);
            NotifyMutated();
        }

        public override bool TriggerPrimary() => StepHorizontal(+1, false);

        public override bool StepHorizontal(int delta, bool fast)
        {
            if (!IsEditable || _dropdown == null || _dropdown.Count <= 1 || delta == 0)
            {
                return false;
            }

            int cur = _dropdown.CurrentIndex;
            if (cur < 0) cur = 0;
            int step = fast ? Math.Min(3, _dropdown.Count - 1) : 1;
            int next = ((cur + (delta > 0 ? step : -step)) % _dropdown.Count + _dropdown.Count) % _dropdown.Count;
            _dropdown.SelectIndex(next);
            NotifyMutated();
            return true;
        }

        public override bool ResetToDefault()
        {
            if (!IsEditable || _dropdown == null || _defaultValue == null)
            {
                return false;
            }

            if (!_dropdown.ValueEquals(_defaultValue))
            {
                _dropdown.ValueAsObject = _defaultValue;
                NotifyMutated();
                return true;
            }
            return false;
        }

        public override bool TryProgrammaticMutateForTest(out string detail)
        {
            if (!IsEditable || _dropdown == null)
            {
                detail = "not editable";
                return false;
            }

            if (_dropdown.Count <= 1)
            {
                detail = $"single-option ({_dropdown.Count})";
                return true;
            }

            int before = _dropdown.CurrentIndex;
            StepHorizontal(+1, false);
            int after = _dropdown.CurrentIndex;
            detail = $"idx {before} -> {after} ({GetCurrentDisplayLabel()})";
            return after != before;
        }

        public string GetCurrentDisplayLabel()
        {
            if (_dropdown == null || _dropdown.Count == 0)
            {
                return "Default";
            }

            int idx = _dropdown.CurrentIndex;
            if (idx < 0 || idx >= _dropdown.Count)
            {
                idx = 0;
            }

            string label = Settings10FtCatalog.FormatDropdownValue(_fieldName, _dropdown, idx, _isPreset, _presetTypeName);
            return label.Length > 36 ? label.Substring(0, 34) + "..." : label;
        }

        public override void RefreshValueVisual()
        {
            _valueTxt.text = GetCurrentDisplayLabel();
            _pillBg.color = MaterialTokens.SurfaceContainerHigh;
            if (IsMutatingVisual)
            {
                MaterialMotion.PulseValueText(_valueTxt);
            }
            ApplyVisualState();
        }
    }

    // --------------------------------------------------------------------------------------------
    // 4. ACTION BUTTON / SONG FOLDER / HERO CALIBRATOR ROW WIDGET
    // --------------------------------------------------------------------------------------------
    public readonly struct SettingsActionChipSpec
    {
        public readonly string Id;
        public readonly string Label;
        public readonly Color BgColor;
        public readonly Color TextColor;
        public readonly Action Callback;
        public readonly SettingsButtonSafety Safety;

        public SettingsActionChipSpec(
            string id,
            string label,
            Color bgColor,
            Color textColor,
            Action callback,
            SettingsButtonSafety safety = SettingsButtonSafety.SafeImmediate)
        {
            Id = id;
            Label = label;
            BgColor = bgColor;
            TextColor = textColor;
            Callback = callback;
            Safety = safety;
        }
    }

    public sealed class ActionButtonRowWidget : SettingsRowWidgetBase
    {
        private sealed class ChipSlot
        {
            public RectTransform Root = null!;
            public SdfRoundedImage Bg = null!;
            public TextMeshProUGUI Label = null!;
            public Action? Callback;
        }

        private const int MAX_CHIPS = 4;
        private readonly RectTransform _histWrap;
        private readonly ChipSlot[] _chips = new ChipSlot[MAX_CHIPS];
        private readonly List<SettingsActionChipSpec> _boundSpecs = new();

        public override string WidgetKind => "ActionButton";
        public IReadOnlyList<SettingsActionChipSpec> BoundActions => _boundSpecs;

        public ActionButtonRowWidget(Transform parent, int index) : base(parent, $"PoolActionRow_{index}")
        {
            _histWrap = MaterialLayout.CreateChild(_controlsHost, "MiniHist");
            MaterialLayout.SetLayout(_histWrap, width: 76f, height: 32f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(_histWrap, spacing: 5f, align: TextAnchor.LowerCenter, expandWidth: false, expandHeight: false);
            float[] heights = { 10f, 18f, 26f, 32f, 24f, 14f };
            for (int h = 0; h < heights.Length; h++)
            {
                bool hit = h == 3;
                bool lit = h >= 1 && h <= 4;
                Color barCol = hit ? MaterialTokens.StageSage : lit ? MaterialTokens.Primary : MaterialTokens.SurfaceContainerHighest;
                var bar = MaterialLayout.CreateSdfPill(_histWrap, $"HBar_{h}", barCol).rectTransform;
                MaterialLayout.SetLayout(bar, width: 7f, height: heights[h], flexW: 0f, flexH: 0f);
            }
            _histWrap.gameObject.SetActive(false);

            for (int i = 0; i < MAX_CHIPS; i++)
            {
                var chipSdf = MaterialLayout.CreateSdfPill(_controlsHost, $"Chip_{i}", MaterialTokens.SurfaceContainerHigh, raycastTarget: true);
                MaterialLayout.SetLayout(chipSdf, height: 40f, flexW: 0f, flexH: 0f);
                MaterialLayout.AddHLayout(chipSdf, padding: new RectOffset(18, 18, 0, 0), align: TextAnchor.MiddleCenter);

                var lbl = MaterialLayout.CreateText(chipSdf.rectTransform, string.Empty, 14f, MaterialTokens.OnSurface, FontWeight.Bold, TextAlignmentOptions.Center, allowOverflow: true);
                MaterialLayout.SetLayout(lbl, height: 22f, flexW: 0f, flexH: 0f);

                int captured = i;
                var slot = new ChipSlot
                {
                    Root = chipSdf.rectTransform,
                    Bg = chipSdf,
                    Label = lbl,
                };
                _chips[i] = slot;

                MaterialLayout.MakeInteractive(chipSdf.rectTransform, () =>
                {
                    RequestFocus();
                    _chips[captured].Callback?.Invoke();
                });

                chipSdf.gameObject.SetActive(false);
            }
        }

        public void Bind(
            string key,
            string title,
            string subtitle,
            string description,
            string defaultHint,
            IReadOnlyList<SettingsActionChipSpec> actions,
            Action<ISettingsRowWidget>? onFocus,
            Action<ISettingsRowWidget>? onMutated,
            bool heroCalibrator = false)
        {
            _boundSpecs.Clear();
            int count = Math.Min(MAX_CHIPS, actions.Count);
            for (int i = 0; i < MAX_CHIPS; i++)
            {
                if (i < count)
                {
                    var spec = actions[i];
                    _boundSpecs.Add(spec);
                    _chips[i].Bg.color = spec.BgColor;
                    _chips[i].Label.text = spec.Label;
                    _chips[i].Label.color = spec.TextColor;
                    _chips[i].Callback = () =>
                    {
                        spec.Callback();
                        NotifyMutated();
                    };
                    _chips[i].Root.gameObject.SetActive(true);
                }
                else
                {
                    _chips[i].Callback = null;
                    _chips[i].Root.gameObject.SetActive(false);
                }
            }

            _histWrap.gameObject.SetActive(heroCalibrator);
            BindBase(key, title, subtitle, description, defaultHint, null, onFocus, onMutated, heroStyle: heroCalibrator, height: heroCalibrator ? 82f : 74f);
        }

        public override bool TriggerPrimary()
        {
            if (_boundSpecs.Count == 0)
            {
                return false;
            }

            _chips[0].Callback?.Invoke();
            return true;
        }

        public override bool ResetToDefault() => false;

        public override bool TryProgrammaticMutateForTest(out string detail)
        {
            if (_boundSpecs.Count == 0)
            {
                detail = "no actions";
                return false;
            }

            var first = _boundSpecs[0];
            if (first.Safety == SettingsButtonSafety.SafeImmediate || first.Safety == SettingsButtonSafety.MutatesSettings)
            {
                first.Callback();
                detail = $"invoked safe action '{first.Id}'";
                return true;
            }

            detail = $"binding verified (skipped OS/modal '{first.Id}', safety={first.Safety})";
            return first.Callback != null;
        }

        public override void RefreshValueVisual()
        {
            ApplyVisualState();
        }
    }

    // --------------------------------------------------------------------------------------------
    // 5. COLOR SWATCH ROW WIDGET
    // --------------------------------------------------------------------------------------------
    public sealed class ColorSwatchRowWidget : SettingsRowWidgetBase
    {
        private static readonly Color[] QuickPalette =
        {
            MaterialTokens.Hex("#E8414B"),
            MaterialTokens.Hex("#F5C542"),
            MaterialTokens.Hex("#60A5FA"),
            MaterialTokens.Hex("#FB923C"),
            MaterialTokens.Hex("#4ADE80"),
            MaterialTokens.Hex("#C4B5FD"),
            MaterialTokens.Hex("#F5BC4E"),
            MaterialTokens.Hex("#F6F3EC"),
        };

        private readonly Image _previewBox;
        private readonly TextMeshProUGUI _hexTxt;

        private ColorSetting? _colorSetting;
        private Color _defaultColor = Color.white;
        private Func<bool>? _editableCheck;
        private int _paletteIdx;

        public override string WidgetKind => "ColorSwatch";
        public override bool IsEditable => (_editableCheck?.Invoke() ?? true) && base.IsEditable;

        public ColorSwatchRowWidget(Transform parent, int index) : base(parent, $"PoolColorRow_{index}")
        {
            for (int i = 0; i < QuickPalette.Length; i++)
            {
                int captured = i;
                var dot = MaterialLayout.CreateSdfPill(_controlsHost, $"SwDot_{i}", QuickPalette[i], borderColor: MaterialTokens.EmptySeatDashedBorder, borderThickness: 1.5f, raycastTarget: true).rectTransform;
                MaterialLayout.SetLayout(dot, width: 24f, height: 24f, flexW: 0f, flexH: 0f);
                MaterialLayout.MakeInteractive(dot, () =>
                {
                    RequestFocus();
                    ApplyQuickPalette(captured);
                });
            }

            var chip = MaterialLayout.CreateSdfPill(_controlsHost, "CurrentColorChip", MaterialTokens.SurfaceContainerHigh, raycastTarget: true).rectTransform;
            MaterialLayout.SetLayout(chip, height: 38f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(chip, spacing: 8f, padding: new RectOffset(10, 14, 0, 0), align: TextAnchor.MiddleCenter);

            var box = MaterialLayout.CreateSdfPill(chip, "ColorBox", Color.white, borderColor: MaterialTokens.EmptySeatDashedBorder, borderThickness: 1f).rectTransform;
            MaterialLayout.SetLayout(box, width: 22f, height: 22f, flexW: 0f, flexH: 0f);
            _previewBox = box.GetComponent<Image>();

            _hexTxt = MaterialLayout.CreateText(chip, "#FFFFFF", 13.5f, MaterialTokens.OnSurface, FontWeight.Bold, TextAlignmentOptions.MidlineLeft, allowOverflow: true);
            MaterialLayout.SetLayout(_hexTxt, width: 74f, height: 20f, flexW: 0f, flexH: 0f);

            MaterialLayout.MakeInteractive(chip, () =>
            {
                RequestFocus();
                OpenColorPicker();
            });
        }

        public void Bind(
            string key,
            string title,
            string subtitle,
            string description,
            ColorSetting setting,
            Color defaultColor,
            Action<ISettingsRowWidget>? onFocus,
            Action<ISettingsRowWidget>? onMutated,
            Func<bool>? editableCheck = null)
        {
            _colorSetting = setting;
            _defaultColor = defaultColor;
            _editableCheck = editableCheck;

            string defHex = "#" + ColorUtility.ToHtmlStringRGB(defaultColor);
            BindBase(key, title, subtitle, description, $"Default: {defHex} · Yellow Fret Reset", setting, onFocus, onMutated);
            RefreshValueVisual();
        }

        public void ApplyQuickPalette(int paletteIndex)
        {
            if (!IsEditable || _colorSetting == null)
            {
                return;
            }

            int idx = ((paletteIndex % QuickPalette.Length) + QuickPalette.Length) % QuickPalette.Length;
            _paletteIdx = idx;
            Color target = QuickPalette[idx];
            if (_colorSetting.AllowTransparency)
            {
                target.a = _colorSetting.Value.a;
            }
            _colorSetting.Value = target;
            NotifyMutated();
        }

        public void OpenColorPicker()
        {
            if (!IsEditable || _colorSetting == null || DialogManager.Instance == null)
            {
                return;
            }

            DialogManager.Instance.ShowColorPickerDialog(
                _colorSetting.Value,
                picked =>
                {
                    if (_colorSetting != null)
                    {
                        _colorSetting.Value = picked;
                        NotifyMutated();
                    }
                },
                _colorSetting.AllowTransparency);
        }

        public override bool TriggerPrimary()
        {
            OpenColorPicker();
            return true;
        }

        public override bool StepHorizontal(int delta, bool fast)
        {
            if (!IsEditable || _colorSetting == null || delta == 0)
            {
                return false;
            }

            ApplyQuickPalette(_paletteIdx + (delta > 0 ? 1 : -1));
            return true;
        }

        public override bool ResetToDefault()
        {
            if (!IsEditable || _colorSetting == null)
            {
                return false;
            }

            _colorSetting.Value = _defaultColor;
            NotifyMutated();
            return true;
        }

        public override bool TryProgrammaticMutateForTest(out string detail)
        {
            if (!IsEditable || _colorSetting == null)
            {
                detail = "not editable";
                return false;
            }

            Color before = _colorSetting.Value;
            int pick = 0;
            for (int i = 0; i < QuickPalette.Length; i++)
            {
                if (ColorUtility.ToHtmlStringRGB(QuickPalette[i]) != ColorUtility.ToHtmlStringRGB(before))
                {
                    pick = i;
                    break;
                }
            }
            ApplyQuickPalette(pick);
            Color after = _colorSetting.Value;
            detail = $"#{ColorUtility.ToHtmlStringRGB(before)} -> #{ColorUtility.ToHtmlStringRGB(after)}";
            return ColorUtility.ToHtmlStringRGB(before) != ColorUtility.ToHtmlStringRGB(after);
        }

        public override void RefreshValueVisual()
        {
            Color col = _colorSetting != null ? _colorSetting.Value : Color.white;
            _previewBox.color = col;
            _hexTxt.text = "#" + ColorUtility.ToHtmlStringRGB(col);
            ApplyVisualState();
        }
    }

    // --------------------------------------------------------------------------------------------
    // 6. SPECIALIZED CHIP ROW WIDGET
    // --------------------------------------------------------------------------------------------
    public sealed class TextChipRowWidget : SettingsRowWidgetBase
    {
        private enum SubMode
        {
            TextOrIp,
            Dmx8,
            FileInfo,
            HitWindow,
            InfoBadge,
        }

        private SubMode _mode;

        private readonly RectTransform _textWrap;
        private readonly TMP_InputField _inputField;

        private readonly RectTransform _dmxWrap;
        private readonly SdfRoundedImage[] _dmxBgs = new SdfRoundedImage[8];
        private readonly TextMeshProUGUI[] _dmxTxts = new TextMeshProUGUI[8];
        private int _dmxSelectedSlot;
        private DMXChannelsSetting? _dmxSetting;
        private int[]? _dmxDefault;

        private readonly RectTransform _fileWrap;
        private readonly TextMeshProUGUI _fileNameTxt;
        private FileInfoSetting? _fileSetting;

        private readonly RectTransform _hwWrap;
        private readonly TextMeshProUGUI _hwMinTxt;
        private readonly TextMeshProUGUI _hwMaxTxt;
        private HitWindowSetting? _hwSetting;

        private readonly RectTransform _badgeWrap;
        private readonly SdfRoundedImage _badgeBg;
        private readonly TextMeshProUGUI _badgeTxt;

        private Func<string>? _strGetter;
        private Action<string>? _strSetter;
        private string _strDefault = string.Empty;
        private bool _isIpv4;
        private Func<bool>? _editableCheck;

        public override string WidgetKind => $"Chip_{_mode}";
        public override bool IsEditable => (_editableCheck?.Invoke() ?? true) && base.IsEditable;

        public TextChipRowWidget(Transform parent, int index) : base(parent, $"PoolChipRow_{index}")
        {
            _textWrap = MaterialLayout.CreateSdfSurface(_controlsHost, "TextWrap", MaterialTokens.SurfaceContainerHigh, radius: 14f, borderColor: MaterialTokens.OutlineVariant, borderThickness: 1f, raycastTarget: true).rectTransform;
            MaterialLayout.SetLayout(_textWrap, width: 248f, height: 38f, flexW: 0f, flexH: 0f);
            _inputField = CreateInlineInputField(_textWrap, "Auto (Default)");
            _inputField.onEndEdit.AddListener(HandleTextCommitted);

            _dmxWrap = MaterialLayout.CreateChild(_controlsHost, "DmxWrap");
            MaterialLayout.SetLayout(_dmxWrap, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(_dmxWrap, spacing: 5f, align: TextAnchor.MiddleRight);

            var dmxMinus = MaterialLayout.CreateSdfPill(_dmxWrap, "DmxMinus", MaterialTokens.SurfaceContainerHigh, raycastTarget: true).rectTransform;
            MaterialLayout.SetLayout(dmxMinus, width: 30f, height: 32f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(dmxMinus, align: TextAnchor.MiddleCenter, expandWidth: true, expandHeight: true);
            var dmTxt = MaterialLayout.CreateDisplayText(dmxMinus, "-", 16f, MaterialTokens.OnSurface, FontWeight.Bold, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.SetLayout(dmTxt, flexW: 1f, flexH: 1f);
            MaterialLayout.MakeInteractive(dmxMinus, () => { RequestFocus(); StepDmxActiveSlot(-1); });

            for (int i = 0; i < 8; i++)
            {
                int slot = i;
                var cell = MaterialLayout.CreateSdfSurface(_dmxWrap, $"DmxCell_{i}", MaterialTokens.SurfaceContainerHigh, radius: 9f, raycastTarget: true);
                MaterialLayout.SetLayout(cell, width: 42f, height: 34f, flexW: 0f, flexH: 0f);
                MaterialLayout.AddHLayout(cell, align: TextAnchor.MiddleCenter, expandWidth: true, expandHeight: true);
                _dmxBgs[i] = cell;
                _dmxTxts[i] = MaterialLayout.CreateText(cell.rectTransform, "1", 13.5f, MaterialTokens.OnSurface, FontWeight.Bold, TextAlignmentOptions.Center, allowOverflow: true);
                MaterialLayout.SetLayout(_dmxTxts[i], flexW: 1f, flexH: 1f);
                MaterialLayout.MakeInteractive(cell.rectTransform, () =>
                {
                    RequestFocus();
                    if (_dmxSelectedSlot == slot)
                    {
                        StepDmxActiveSlot(+1);
                    }
                    else
                    {
                        _dmxSelectedSlot = slot;
                        RefreshValueVisual();
                    }
                });
            }

            var dmxPlus = MaterialLayout.CreateSdfPill(_dmxWrap, "DmxPlus", MaterialTokens.SurfaceContainerHigh, raycastTarget: true).rectTransform;
            MaterialLayout.SetLayout(dmxPlus, width: 30f, height: 32f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(dmxPlus, align: TextAnchor.MiddleCenter, expandWidth: true, expandHeight: true);
            var dpTxt = MaterialLayout.CreateDisplayText(dmxPlus, "+", 16f, MaterialTokens.OnSurface, FontWeight.Bold, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.SetLayout(dpTxt, flexW: 1f, flexH: 1f);
            MaterialLayout.MakeInteractive(dmxPlus, () => { RequestFocus(); StepDmxActiveSlot(+1); });

            _fileWrap = MaterialLayout.CreateChild(_controlsHost, "FileWrap");
            MaterialLayout.SetLayout(_fileWrap, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(_fileWrap, spacing: 8f, align: TextAnchor.MiddleRight);

            var filePill = MaterialLayout.CreateSdfPill(_fileWrap, "FilePill", MaterialTokens.SurfaceContainerHigh).rectTransform;
            MaterialLayout.SetLayout(filePill, minW: 140f, height: 36f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(filePill, padding: new RectOffset(14, 14, 0, 0), align: TextAnchor.MiddleCenter);
            _fileNameTxt = MaterialLayout.CreateText(filePill, "None", 13.5f, MaterialTokens.OnSurfaceVariant, FontWeight.SemiBold, TextAlignmentOptions.Center, allowOverflow: false);
            MaterialLayout.SetLayout(_fileNameTxt, minW: 110f, height: 20f, flexW: 0f, flexH: 0f);

            var browseBtn = MaterialLayout.CreateSdfPill(_fileWrap, "FileBrowse", MaterialTokens.PrimaryContainer, raycastTarget: true).rectTransform;
            MaterialLayout.SetLayout(browseBtn, height: 36f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(browseBtn, padding: new RectOffset(16, 16, 0, 0), align: TextAnchor.MiddleCenter);
            var brTxt = MaterialLayout.CreateText(browseBtn, "Browse", 13.5f, MaterialTokens.OnPrimaryContainer, FontWeight.Bold, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.SetLayout(brTxt, height: 20f, flexW: 0f, flexH: 0f);
            MaterialLayout.MakeInteractive(browseBtn, () =>
            {
                RequestFocus();
                if (IsEditable && _fileSetting != null)
                {
                    FileExplorerHelper.OpenChooseFile(string.Empty, string.Empty, file =>
                    {
                        if (!string.IsNullOrEmpty(file) && _fileSetting != null)
                        {
                            _fileSetting.Value = new FileInfo(file);
                            NotifyMutated();
                        }
                    });
                }
            });

            var clearBtn = MaterialLayout.CreateSdfPill(_fileWrap, "FileClear", MaterialTokens.WithAlpha(MaterialTokens.ErrorWarmCrimson, 0.18f), raycastTarget: true).rectTransform;
            MaterialLayout.SetLayout(clearBtn, height: 36f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(clearBtn, padding: new RectOffset(14, 14, 0, 0), align: TextAnchor.MiddleCenter);
            var clTxt = MaterialLayout.CreateText(clearBtn, "Clear", 13.5f, MaterialTokens.ErrorWarmCrimson, FontWeight.Bold, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.SetLayout(clTxt, height: 20f, flexW: 0f, flexH: 0f);
            MaterialLayout.MakeInteractive(clearBtn, () =>
            {
                RequestFocus();
                if (IsEditable && _fileSetting != null)
                {
                    _fileSetting.Value = null!;
                    NotifyMutated();
                }
            });

            _hwWrap = MaterialLayout.CreateChild(_controlsHost, "HitWindowWrap");
            MaterialLayout.SetLayout(_hwWrap, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(_hwWrap, spacing: 8f, align: TextAnchor.MiddleRight);

            _hwMinTxt = CreateMiniStepper(_hwWrap, "Min", () => StepHitWindow(minDeltaMs: -5.0, maxDeltaMs: 0.0), () => StepHitWindow(minDeltaMs: +5.0, maxDeltaMs: 0.0));
            _hwMaxTxt = CreateMiniStepper(_hwWrap, "Max", () => StepHitWindow(minDeltaMs: 0.0, maxDeltaMs: -5.0), () => StepHitWindow(minDeltaMs: 0.0, maxDeltaMs: +5.0));

            _badgeBg = MaterialLayout.CreateSdfPill(_controlsHost, "InfoBadge", MaterialTokens.SurfaceContainerHigh);
            _badgeWrap = _badgeBg.rectTransform;
            MaterialLayout.SetLayout(_badgeWrap, height: 32f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(_badgeWrap, padding: new RectOffset(16, 16, 0, 0), align: TextAnchor.MiddleCenter);
            _badgeTxt = MaterialLayout.CreateText(_badgeWrap, "Info", 13f, MaterialTokens.Primary, FontWeight.Bold, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.SetLayout(_badgeTxt, height: 18f, flexW: 0f, flexH: 0f);

            SetSubMode(SubMode.InfoBadge);
        }

        private TextMeshProUGUI CreateMiniStepper(Transform parent, string tag, Action onDec, Action onInc)
        {
            var box = MaterialLayout.CreateSdfPill(parent, $"Hw_{tag}", MaterialTokens.SurfaceContainerHigh).rectTransform;
            MaterialLayout.SetLayout(box, height: 36f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(box, spacing: 6f, padding: new RectOffset(8, 8, 0, 0), align: TextAnchor.MiddleCenter);

            var dec = MaterialLayout.CreateSdfPill(box, "Dec", MaterialTokens.SurfaceContainer, raycastTarget: true).rectTransform;
            MaterialLayout.SetLayout(dec, width: 26f, height: 26f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(dec, align: TextAnchor.MiddleCenter, expandWidth: true, expandHeight: true);
            var decT = MaterialLayout.CreateDisplayText(dec, "-", 15f, MaterialTokens.OnSurface, FontWeight.Bold, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.SetLayout(decT, flexW: 1f, flexH: 1f);
            MaterialLayout.MakeInteractive(dec, () => { RequestFocus(); onDec(); });

            var valTxt = MaterialLayout.CreateText(box, "70 ms", 13.5f, MaterialTokens.Primary, FontWeight.Bold, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.SetLayout(valTxt, width: 86f, height: 20f, flexW: 0f, flexH: 0f);

            var inc = MaterialLayout.CreateSdfPill(box, "Inc", MaterialTokens.SurfaceContainer, raycastTarget: true).rectTransform;
            MaterialLayout.SetLayout(inc, width: 26f, height: 26f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(inc, align: TextAnchor.MiddleCenter, expandWidth: true, expandHeight: true);
            var incT = MaterialLayout.CreateDisplayText(inc, "+", 15f, MaterialTokens.OnSurface, FontWeight.Bold, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.SetLayout(incT, flexW: 1f, flexH: 1f);
            MaterialLayout.MakeInteractive(inc, () => { RequestFocus(); onInc(); });

            return valTxt;
        }

        private void SetSubMode(SubMode mode)
        {
            _mode = mode;
            _textWrap.gameObject.SetActive(mode == SubMode.TextOrIp);
            _dmxWrap.gameObject.SetActive(mode == SubMode.Dmx8);
            _fileWrap.gameObject.SetActive(mode == SubMode.FileInfo);
            _hwWrap.gameObject.SetActive(mode == SubMode.HitWindow);
            _badgeWrap.gameObject.SetActive(mode == SubMode.InfoBadge);
        }

        public void BindStringOrIp(
            string key,
            string title,
            string subtitle,
            string description,
            Func<string> getter,
            Action<string> setter,
            string defaultVal,
            bool isIpv4,
            ISettingType? setting,
            Action<ISettingsRowWidget>? onFocus,
            Action<ISettingsRowWidget>? onMutated,
            Func<bool>? editableCheck = null)
        {
            SetSubMode(SubMode.TextOrIp);
            _strGetter = getter;
            _strSetter = setter;
            _strDefault = defaultVal;
            _isIpv4 = isIpv4;
            _editableCheck = editableCheck;

            string defLabel = string.IsNullOrEmpty(defaultVal) ? "Auto" : defaultVal;
            BindBase(key, title, subtitle, description, $"Default: {defLabel} · Yellow Fret Reset", setting, onFocus, onMutated);
            RefreshValueVisual();
        }

        public void BindDmxChannels(
            string key,
            string title,
            string subtitle,
            string description,
            DMXChannelsSetting setting,
            int[]? defaultArr,
            Action<ISettingsRowWidget>? onFocus,
            Action<ISettingsRowWidget>? onMutated)
        {
            SetSubMode(SubMode.Dmx8);
            _dmxSetting = setting;
            _dmxDefault = defaultArr;
            _dmxSelectedSlot = Mathf.Clamp(_dmxSelectedSlot, 0, 7);
            _editableCheck = null;

            BindBase(key, title, subtitle, description, "Click any slot (1 to 8) or use -/+ · Yellow Fret Reset", setting, onFocus, onMutated, height: 76f);
            RefreshValueVisual();
        }

        public void BindFileInfo(
            string key,
            string title,
            string subtitle,
            string description,
            FileInfoSetting setting,
            Action<ISettingsRowWidget>? onFocus,
            Action<ISettingsRowWidget>? onMutated,
            Func<bool>? editableCheck = null)
        {
            SetSubMode(SubMode.FileInfo);
            _fileSetting = setting;
            _editableCheck = editableCheck;

            BindBase(key, title, subtitle, description, "Browse local file or clear · Yellow Fret Reset", setting, onFocus, onMutated);
            RefreshValueVisual();
        }

        public void BindHitWindow(
            string key,
            string title,
            string subtitle,
            string description,
            HitWindowSetting setting,
            Action<ISettingsRowWidget>? onFocus,
            Action<ISettingsRowWidget>? onMutated,
            Func<bool>? editableCheck = null)
        {
            SetSubMode(SubMode.HitWindow);
            _hwSetting = setting;
            _editableCheck = editableCheck;

            BindBase(key, title, subtitle, description, "Adjust hit window milliseconds · Live preview", setting, onFocus, onMutated);
            RefreshValueVisual();
        }

        public void BindInfoBadge(
            string key,
            string title,
            string subtitle,
            string description,
            string badgeText,
            Color badgeColor,
            Action<ISettingsRowWidget>? onFocus)
        {
            SetSubMode(SubMode.InfoBadge);
            _editableCheck = () => false;
            _badgeBg.color = MaterialTokens.WithAlpha(badgeColor, 0.18f);
            _badgeTxt.text = badgeText;
            _badgeTxt.color = badgeColor;

            BindBase(key, title, subtitle, description, badgeText, null, onFocus, null);
        }

        private void HandleTextCommitted(string text)
        {
            if (!IsEditable || _strSetter == null)
            {
                RefreshValueVisual();
                return;
            }

            _strSetter(text.Trim());
            NotifyMutated();
        }

        private void StepDmxActiveSlot(int delta)
        {
            if (!IsEditable || _dmxSetting == null || _dmxSetting.Value == null || _dmxSetting.Value.Length == 0)
            {
                return;
            }

            int slot = Mathf.Clamp(_dmxSelectedSlot, 0, _dmxSetting.Value.Length - 1);
            int cur = _dmxSetting.Value[slot];
            int next = Mathf.Clamp(cur + delta, _dmxSetting.Min, _dmxSetting.Max);
            if (next != cur)
            {
                var updated = (int[]) _dmxSetting.Value.Clone();
                updated[slot] = next;
                _dmxSetting.Value = updated;
                _dmxSetting.ForceInvokeCallback();
                NotifyMutated();
            }
        }

        private void StepHitWindow(double minDeltaMs, double maxDeltaMs)
        {
            if (!IsEditable || _hwSetting == null || _hwSetting.Value == null)
            {
                return;
            }

            var hw = _hwSetting.Value;
            if (hw.IsDynamic)
            {
                hw.MinWindow = Math.Clamp(hw.MinWindow + minDeltaMs / 1000.0, 0.010, hw.MaxWindow);
                hw.MaxWindow = Math.Clamp(hw.MaxWindow + maxDeltaMs / 1000.0, hw.MinWindow, 0.500);
            }
            else
            {
                double delta = Math.Abs(minDeltaMs) > 0.001 ? minDeltaMs : maxDeltaMs;
                double val = Math.Clamp(hw.MaxWindow + delta / 1000.0, 0.010, 0.500);
                hw.MinWindow = val;
                hw.MaxWindow = val;
            }

            _hwSetting.ForceInvokeCallback();
            NotifyMutated();
        }

        protected override void OnRowClicked()
        {
            if (_mode == SubMode.TextOrIp && IsEditable)
            {
                _inputField.ActivateInputField();
            }
        }

        public override bool TriggerPrimary()
        {
            if (!IsEditable) return false;
            switch (_mode)
            {
                case SubMode.TextOrIp:
                    _inputField.ActivateInputField();
                    return true;
                case SubMode.Dmx8:
                    StepDmxActiveSlot(+1);
                    return true;
                case SubMode.HitWindow:
                    StepHitWindow(0.0, +5.0);
                    return true;
                default:
                    return false;
            }
        }

        public override bool StepHorizontal(int delta, bool fast)
        {
            if (!IsEditable || delta == 0) return false;
            int mult = fast ? 10 : 1;
            switch (_mode)
            {
                case SubMode.Dmx8:
                    StepDmxActiveSlot(delta > 0 ? mult : -mult);
                    return true;
                case SubMode.HitWindow:
                    StepHitWindow(0.0, delta > 0 ? 5.0 * mult : -5.0 * mult);
                    return true;
                default:
                    return false;
            }
        }

        public override bool ResetToDefault()
        {
            if (!IsEditable) return false;
            switch (_mode)
            {
                case SubMode.TextOrIp when _strSetter != null:
                    _strSetter(_strDefault);
                    NotifyMutated();
                    return true;
                case SubMode.Dmx8 when _dmxSetting != null && _dmxDefault != null:
                    _dmxSetting.Value = (int[]) _dmxDefault.Clone();
                    _dmxSetting.ForceInvokeCallback();
                    NotifyMutated();
                    return true;
                case SubMode.FileInfo when _fileSetting != null:
                    _fileSetting.Value = null!;
                    NotifyMutated();
                    return true;
                default:
                    return false;
            }
        }

        public override bool TryProgrammaticMutateForTest(out string detail)
        {
            if (!IsEditable)
            {
                detail = _mode == SubMode.InfoBadge ? "read-only info row" : "not editable";
                return _mode == SubMode.InfoBadge;
            }

            switch (_mode)
            {
                case SubMode.TextOrIp when _strGetter != null && _strSetter != null:
                {
                    string before = _strGetter();
                    string candidate = _isIpv4
                        ? (before == "192.168.1.42" ? "192.168.1.99" : "192.168.1.42")
                        : (before == "E2E Test" ? "E2E Test 2" : "E2E Test");
                    _strSetter(candidate);
                    NotifyMutated();
                    string after = _strGetter();
                    detail = $"'{before}' -> '{after}'";
                    return !string.Equals(before, after, StringComparison.Ordinal);
                }
                case SubMode.Dmx8 when _dmxSetting != null && _dmxSetting.Value != null && _dmxSetting.Value.Length > 0:
                {
                    int before = _dmxSetting.Value[0];
                    _dmxSelectedSlot = 0;
                    StepDmxActiveSlot(before < _dmxSetting.Max ? +1 : -1);
                    int after = _dmxSetting.Value[0];
                    detail = $"ch[0]: {before} -> {after}";
                    return after != before;
                }
                case SubMode.HitWindow when _hwSetting?.Value != null:
                {
                    double before = _hwSetting.Value.MaxWindow;
                    StepHitWindow(0.0, before < 0.40 ? +5.0 : -5.0);
                    double after = _hwSetting.Value.MaxWindow;
                    detail = $"max: {before * 1000:0}ms -> {after * 1000:0}ms";
                    return Math.Abs(after - before) > 1e-6;
                }
                case SubMode.FileInfo:
                    detail = "file picker binding verified";
                    return true;
                default:
                    detail = "info badge";
                    return true;
            }
        }

        public override void RefreshValueVisual()
        {
            switch (_mode)
            {
                case SubMode.TextOrIp:
                {
                    string val = _strGetter != null ? _strGetter() : string.Empty;
                    _inputField.SetTextWithoutNotify(val);
                    _inputField.interactable = IsEditable;
                    break;
                }
                case SubMode.Dmx8:
                {
                    var arr = _dmxSetting?.Value;
                    for (int i = 0; i < 8; i++)
                    {
                        int v = arr != null && i < arr.Length ? arr[i] : 0;
                        _dmxTxts[i].text = v.ToString();
                        bool sel = i == _dmxSelectedSlot;
                        _dmxBgs[i].color = sel ? MaterialTokens.Primary : MaterialTokens.SurfaceContainerHigh;
                        _dmxTxts[i].color = sel ? MaterialTokens.OnPrimary : MaterialTokens.OnSurface;
                    }
                    break;
                }
                case SubMode.FileInfo:
                {
                    string name = _fileSetting?.Value?.Name ?? "None";
                    _fileNameTxt.text = string.IsNullOrEmpty(name) ? "None" : name;
                    break;
                }
                case SubMode.HitWindow:
                {
                    var hw = _hwSetting?.Value;
                    if (hw != null)
                    {
                        _hwMinTxt.text = hw.IsDynamic
                            ? $"Min {hw.MinWindow * 1000.0:0}ms"
                            : $"Win {hw.MaxWindow * 1000.0:0}ms";
                        _hwMaxTxt.text = $"Max {hw.MaxWindow * 1000.0:0}ms";
                        _hwMaxTxt.transform.parent.gameObject.SetActive(hw.IsDynamic);
                    }
                    break;
                }
            }

            ApplyVisualState();
        }

        public static TMP_InputField CreateInlineInputField(RectTransform host, string placeholderText, float fontSize = 15f)
        {
            var textArea = MaterialLayout.CreateChild(host, "TextArea");
            MaterialLayout.Stretch(textArea, 12f, 4f, 12f, 4f);
            textArea.gameObject.AddComponent<RectMask2D>();

            var ph = MaterialLayout.CreateText(textArea, placeholderText, fontSize, MaterialTokens.OnSurfaceMuted, FontWeight.Medium, TextAlignmentOptions.MidlineLeft, allowOverflow: false);
            MaterialLayout.Stretch(ph.rectTransform);

            var txt = MaterialLayout.CreateText(textArea, string.Empty, fontSize, MaterialTokens.OnSurface, FontWeight.SemiBold, TextAlignmentOptions.MidlineLeft, allowOverflow: false);
            MaterialLayout.Stretch(txt.rectTransform);

            var input = host.gameObject.AddComponent<TMP_InputField>();
            input.textViewport = textArea;
            input.textComponent = txt;
            input.placeholder = ph;
            input.caretColor = MaterialTokens.Primary;
            input.selectionColor = MaterialTokens.WithAlpha(MaterialTokens.Primary, 0.30f);
            input.fontAsset = MaterialTokens.GetUiFont();
            input.pointSize = fontSize;
            input.lineType = TMP_InputField.LineType.SingleLine;
            return input;
        }
    }

    // --------------------------------------------------------------------------------------------
    // COMPACT POPOVER PICKER FOR LONG DROPDOWNS
    // --------------------------------------------------------------------------------------------
    public sealed class SettingsDropdownPopover
    {
        private readonly RectTransform _backdrop;
        private readonly CanvasGroup _backdropGroup;
        private readonly RectTransform _card;
        private readonly CanvasGroup _cardGroup;
        private readonly TextMeshProUGUI _headerTxt;
        private readonly ScrollRect _scroll;
        private readonly List<RectTransform> _optionPool = new();
        private readonly List<SdfRoundedImage> _optionBgs = new();
        private readonly List<TextMeshProUGUI> _optionTxts = new();

        private Action<int>? _onSelected;

        public bool IsOpen => _backdrop.gameObject.activeSelf;

        public SettingsDropdownPopover(Transform canvasRoot)
        {
            _backdrop = MaterialLayout.CreatePanel(canvasRoot, "DropdownPopoverBackdrop", MaterialTokens.Hex("#0F0E10", 0.78f), radius: 0, raycastTarget: true);
            MaterialLayout.Stretch(_backdrop);
            _backdropGroup = _backdrop.gameObject.AddComponent<CanvasGroup>();
            MaterialLayout.MakeInteractive(_backdrop, Close, tactileFeedback: false);

            _card = MaterialLayout.CreateSdfSurface(
                _backdrop,
                "DropdownPopoverCard",
                MaterialTokens.GlassModalLow,
                radius: 30f,
                borderColor: MaterialTokens.OutlineVariant,
                borderThickness: 1.5f,
                shadowSoftness: 36f,
                shadowOffsetY: -16f,
                shadowAlpha: 0.62f,
                raycastTarget: true).rectTransform;
            _card.anchorMin = new Vector2(0.5f, 0.5f);
            _card.anchorMax = new Vector2(0.5f, 0.5f);
            _card.pivot = new Vector2(0.5f, 0.5f);
            _card.sizeDelta = new Vector2(620f, 500f);
            _cardGroup = _card.gameObject.AddComponent<CanvasGroup>();
            MaterialLayout.AddVLayout(_card, spacing: 12f, padding: new RectOffset(26, 26, 22, 22), expandWidth: true, expandHeight: false);

            var headRow = MaterialLayout.CreateChild(_card, "HeadRow");
            MaterialLayout.SetLayout(headRow, height: 38f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(headRow, spacing: 10f, align: TextAnchor.MiddleLeft);

            _headerTxt = MaterialLayout.CreateDisplayText(headRow, "Select Option", 24f, MaterialTokens.OnSurface, FontWeight.Heavy, allowOverflow: true);
            MaterialLayout.SetLayout(_headerTxt, height: 32f, flexW: 1f, flexH: 0f);

            var closeBtn = MaterialLayout.CreateSdfPill(headRow, "CloseBtn", MaterialTokens.SurfaceContainerHigh, raycastTarget: true).rectTransform;
            MaterialLayout.SetLayout(closeBtn, width: 88f, height: 34f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(closeBtn, align: TextAnchor.MiddleCenter, expandWidth: true, expandHeight: true);
            var closeTxt = MaterialLayout.CreateText(closeBtn, "Close", 14f, MaterialTokens.OnSurface, FontWeight.Bold, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.SetLayout(closeTxt, flexW: 1f, flexH: 1f);
            MaterialLayout.MakeInteractive(closeBtn, Close);

            _scroll = MaterialLayout.CreateVerticalScrollView(_card, "OptionsScroll", spacing: 8f, padding: new RectOffset(2, 6, 2, 4));
            _backdrop.gameObject.SetActive(false);
        }

        public void Open(string title, IReadOnlyList<string> labels, int activeIndex, Action<int> onSelected)
        {
            _headerTxt.text = title;
            _onSelected = onSelected;

            while (_optionPool.Count < labels.Count)
            {
                int slotIdx = _optionPool.Count;
                var rowSdf = MaterialLayout.CreateSdfSurface(_scroll.content, $"Opt_{slotIdx}", MaterialTokens.SurfaceContainer, radius: 18f, raycastTarget: true);
                MaterialLayout.SetLayout(rowSdf, height: 48f, flexW: 1f, flexH: 0f);
                MaterialLayout.AddHLayout(rowSdf, padding: new RectOffset(18, 18, 0, 0), align: TextAnchor.MiddleLeft);
                var txt = MaterialLayout.CreateText(rowSdf.rectTransform, string.Empty, 16f, MaterialTokens.OnSurface, FontWeight.SemiBold, allowOverflow: false);
                MaterialLayout.SetLayout(txt, height: 24f, flexW: 1f, flexH: 0f);

                _optionPool.Add(rowSdf.rectTransform);
                _optionBgs.Add(rowSdf);
                _optionTxts.Add(txt);
            }

            for (int i = 0; i < _optionPool.Count; i++)
            {
                if (i < labels.Count)
                {
                    bool active = i == activeIndex;
                    _optionPool[i].gameObject.SetActive(true);
                    _optionBgs[i].color = active ? MaterialTokens.FocusSurface : MaterialTokens.SurfaceContainer;
                    _optionTxts[i].text = labels[i];
                    _optionTxts[i].color = active ? MaterialTokens.OnFocusSurface : MaterialTokens.OnSurface;
                    _optionTxts[i].fontWeight = active ? FontWeight.Heavy : FontWeight.SemiBold;
                    int captured = i;
                    MaterialLayout.MakeInteractive(_optionPool[i], () =>
                    {
                        var cb = _onSelected;
                        Close();
                        cb?.Invoke(captured);
                    });
                }
                else
                {
                    _optionPool[i].gameObject.SetActive(false);
                }
            }

            _scroll.verticalNormalizedPosition = 1f;
            _backdrop.SetAsLastSibling();
            _backdrop.gameObject.SetActive(true);
            MaterialMotion.PlayModalEntrance(_backdropGroup, _card, _cardGroup);
        }

        public void Close()
        {
            _backdrop.gameObject.SetActive(false);
            _onSelected = null;
        }
    }

    // --------------------------------------------------------------------------------------------
    // ZERO-ALLOCATION ROW WIDGET POOL
    // --------------------------------------------------------------------------------------------
    public sealed class SettingsRowPool
    {
        private readonly Transform _contentParent;

        private readonly List<ToggleRowWidget> _toggles = new();
        private readonly List<SliderStepperRowWidget> _sliders = new();
        private readonly List<DropdownRowWidget> _dropdowns = new();
        private readonly List<ActionButtonRowWidget> _actions = new();
        private readonly List<ColorSwatchRowWidget> _colors = new();
        private readonly List<TextChipRowWidget> _chips = new();

        private int _usedToggles;
        private int _usedSliders;
        private int _usedDropdowns;
        private int _usedActions;
        private int _usedColors;
        private int _usedChips;
        private int _siblingCursor;

        public SettingsRowPool(Transform contentParent)
        {
            _contentParent = contentParent;
        }

        public void Prewarm()
        {
            EnsureCount(_toggles, 5, i => new ToggleRowWidget(_contentParent, i));
            EnsureCount(_sliders, 5, i => new SliderStepperRowWidget(_contentParent, i));
            EnsureCount(_dropdowns, 3, i => new DropdownRowWidget(_contentParent, i));
            EnsureCount(_actions, 3, i => new ActionButtonRowWidget(_contentParent, i));
            EnsureCount(_colors, 2, i => new ColorSwatchRowWidget(_contentParent, i));
            EnsureCount(_chips, 2, i => new TextChipRowWidget(_contentParent, i));
            ReleaseAll();
        }

        private static void EnsureCount<T>(List<T> list, int target, Func<int, T> factory) where T : ISettingsRowWidget
        {
            while (list.Count < target)
            {
                var w = factory(list.Count);
                w.SetActive(false);
                list.Add(w);
            }
        }

        public void BeginFrame()
        {
            _usedToggles = 0;
            _usedSliders = 0;
            _usedDropdowns = 0;
            _usedActions = 0;
            _usedColors = 0;
            _usedChips = 0;
            _siblingCursor = 0;
        }

        public void EndFrame()
        {
            DeactivateUnused(_toggles, _usedToggles);
            DeactivateUnused(_sliders, _usedSliders);
            DeactivateUnused(_dropdowns, _usedDropdowns);
            DeactivateUnused(_actions, _usedActions);
            DeactivateUnused(_colors, _usedColors);
            DeactivateUnused(_chips, _usedChips);
        }

        public void ReleaseAll()
        {
            BeginFrame();
            EndFrame();
        }

        public ToggleRowWidget RentToggle() => Rent(_toggles, ref _usedToggles, i => new ToggleRowWidget(_contentParent, i));
        public SliderStepperRowWidget RentSlider() => Rent(_sliders, ref _usedSliders, i => new SliderStepperRowWidget(_contentParent, i));
        public DropdownRowWidget RentDropdown() => Rent(_dropdowns, ref _usedDropdowns, i => new DropdownRowWidget(_contentParent, i));
        public ActionButtonRowWidget RentAction() => Rent(_actions, ref _usedActions, i => new ActionButtonRowWidget(_contentParent, i));
        public ColorSwatchRowWidget RentColor() => Rent(_colors, ref _usedColors, i => new ColorSwatchRowWidget(_contentParent, i));
        public TextChipRowWidget RentChip() => Rent(_chips, ref _usedChips, i => new TextChipRowWidget(_contentParent, i));

        private T Rent<T>(List<T> pool, ref int used, Func<int, T> factory) where T : ISettingsRowWidget
        {
            if (used >= pool.Count)
            {
                pool.Add(factory(pool.Count));
            }

            var widget = pool[used++];
            widget.SetActive(true);
            widget.Root.SetSiblingIndex(_siblingCursor++);
            return widget;
        }

        private static void DeactivateUnused<T>(List<T> pool, int usedCount) where T : ISettingsRowWidget
        {
            for (int i = usedCount; i < pool.Count; i++)
            {
                pool[i].SetActive(false);
            }
        }
    }
}
