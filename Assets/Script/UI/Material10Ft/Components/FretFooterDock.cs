#nullable enable
using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace YARG.UI.Material10Ft
{
    public readonly struct FretHintItem
    {
        public readonly Color FretColor;
        public readonly string Label;
        public readonly Action? OnClick;
        public readonly FretPromptKind? ExplicitKind;

        public FretHintItem(Color fretColor, string label, Action? onClick = null, FretPromptKind? explicitKind = null)
        {
            FretColor = fretColor;
            Label = label;
            OnClick = onClick;
            ExplicitKind = explicitKind;
        }
    }

    public sealed class FretFooterProps
    {
        public IReadOnlyList<FretHintItem> Hints = Array.Empty<FretHintItem>();
        public string RightCaption = string.Empty;
        public bool IncludeStrumNavigate = true;
    }

    /// <summary>
    /// Canonical AAA UI v3 5-Fret Guitar Prompt Legend Dock shared across all 25 screens.
    /// Renders authentic circular 5-Fret Guitar badges (<c>G</c>, <c>R</c>, <c>Y</c>, <c>B</c>, <c>O</c>)
    /// plus the <c>Strum</c> Navigate pill in natural Title Case (never Xbox A/B/X/Y glyphs).
    /// </summary>
    public sealed class FretFooterDock : UiComponent<FretFooterProps>
    {
        private sealed class HintSlot
        {
            public RectTransform Root = null!;
            public RectTransform BadgeHost = null!;
            public FretPromptKind? BoundKind;
            public TextMeshProUGUI LabelTxt = null!;
            public Action? ClickAction;
        }

        private readonly float _height;
        private readonly int _padX;
        private readonly bool _transparent;
        private readonly List<HintSlot> _hintPool = new();

        private RectTransform _hintsHost = null!;
        private RectTransform _strumHintSlot = null!;
        private RectTransform _rightWrap = null!;
        private Image _brandMarkImg = null!;
        private TextMeshProUGUI _rightCaption = null!;

        public FretFooterDock(float height = 56f, int padX = 48, bool transparent = true)
        {
            _height = height;
            _padX = padX;
            _transparent = transparent;
        }

        protected override void OnMount(RectTransform root)
        {
            var bg = root.gameObject.AddComponent<Image>();
            bg.color = _transparent ? Color.clear : MaterialTokens.BgFooter;
            bg.raycastTarget = !_transparent;
            MaterialLayout.SetLayout(root, height: _height, flexW: 1f, flexH: 0f);

            MaterialLayout.AddHLayout(
                root,
                spacing: 20f,
                padding: new RectOffset(_padX, _padX, 0, 4),
                align: TextAnchor.MiddleLeft);

            _hintsHost = MaterialLayout.CreateChild(root, "FretHints");
            MaterialLayout.SetLayout(_hintsHost, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(_hintsHost, spacing: 22f, align: TextAnchor.MiddleLeft);

            // Built-in Strum Navigate Pill
            _strumHintSlot = MaterialLayout.CreateChild(_hintsHost, "StrumNavigateHint");
            MaterialLayout.SetLayout(_strumHintSlot, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(_strumHintSlot, spacing: 8f, align: TextAnchor.MiddleLeft);
            MaterialLayout.CreateFretPromptBadge(_strumHintSlot, FretPromptKind.Strum, size: 26f);
            var strumLbl = MaterialLayout.CreateText(
                _strumHintSlot,
                "Navigate",
                14.5f,
                MaterialTokens.OnSurfaceVariant,
                FontWeight.Medium,
                TextAlignmentOptions.MidlineLeft,
                allowOverflow: true);
            MaterialLayout.SetLayout(strumLbl, height: 22f, flexW: 0f, flexH: 0f);

            MaterialLayout.CreateSpacer(root, flexW: true);

            _rightWrap = MaterialLayout.CreateChild(root, "RightBrandWrap");
            MaterialLayout.SetLayout(_rightWrap, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(_rightWrap, spacing: 9f, align: TextAnchor.MiddleRight);

            var markRt = MaterialLayout.CreateChild(_rightWrap, "FretShiftMark");
            MaterialLayout.SetLayout(markRt, width: 18f, height: 18f, flexW: 0f, flexH: 0f);
            _brandMarkImg = markRt.gameObject.AddComponent<Image>();
            _brandMarkImg.preserveAspect = true;
            _brandMarkImg.raycastTarget = false;
            markRt.gameObject.SetActive(false);

            _rightCaption = MaterialLayout.CreateText(
                _rightWrap,
                string.Empty,
                14.5f,
                MaterialTokens.OnSurfaceVariant,
                FontWeight.Medium,
                TextAlignmentOptions.MidlineRight,
                uppercase: false,
                allowOverflow: true);
            MaterialLayout.SetLayout(_rightCaption, height: 22f, flexW: 0f, flexH: 0f);
        }

        protected override void OnBind(FretFooterProps props)
        {
            _strumHintSlot.gameObject.SetActive(props.IncludeStrumNavigate);

            int count = props.Hints.Count;
            while (_hintPool.Count < count)
            {
                int slotIdx = _hintPool.Count;
                var item = MaterialLayout.CreateSdfPill(
                    _hintsHost,
                    $"Hint_{slotIdx}",
                    Color.clear,
                    raycastTarget: true).rectTransform;
                MaterialLayout.SetLayout(item, flexW: 0f, flexH: 0f);
                MaterialLayout.AddHLayout(item, spacing: 9f, padding: new RectOffset(2, 4, 4, 4), align: TextAnchor.MiddleLeft);

                var badgeHost = MaterialLayout.CreateChild(item, "BadgeHost");
                MaterialLayout.SetLayout(badgeHost, flexW: 0f, flexH: 0f);
                MaterialLayout.AddHLayout(badgeHost, align: TextAnchor.MiddleCenter);

                var lbl = MaterialLayout.CreateText(
                    item,
                    string.Empty,
                    14.5f,
                    MaterialTokens.OnSurfaceVariant,
                    FontWeight.SemiBold,
                    TextAlignmentOptions.MidlineLeft,
                    uppercase: false,
                    allowOverflow: true);
                MaterialLayout.SetLayout(lbl, height: 22f, flexW: 0f, flexH: 0f);

                var slot = new HintSlot
                {
                    Root = item,
                    BadgeHost = badgeHost,
                    LabelTxt = lbl,
                };
                MaterialLayout.MakeInteractive(item, () => slot.ClickAction?.Invoke());
                _hintPool.Add(slot);
            }

            // Keep Strum pill positioned cleanly right after Green (index 1) like Stitch V3
            if (_strumHintSlot != null && count >= 1)
            {
                _strumHintSlot.SetSiblingIndex(1);
            }

            for (int i = 0; i < _hintPool.Count; i++)
            {
                var slot = _hintPool[i];
                if (i < count)
                {
                    var hint = props.Hints[i];
                    if (!slot.Root.gameObject.activeSelf) slot.Root.gameObject.SetActive(true);

                    var kind = hint.ExplicitKind ?? MaterialTokens.ClassifyFretColor(hint.FretColor);
                    if (slot.BoundKind != kind)
                    {
                        slot.BoundKind = kind;
                        for (int c = slot.BadgeHost.childCount - 1; c >= 0; c--)
                        {
                            UnityEngine.Object.Destroy(slot.BadgeHost.GetChild(c).gameObject);
                        }
                        MaterialLayout.CreateFretPromptBadge(slot.BadgeHost, kind, size: 26f);
                    }

                    if (!string.Equals(slot.LabelTxt.text, hint.Label, StringComparison.Ordinal))
                    {
                        slot.LabelTxt.text = hint.Label;
                    }
                    slot.ClickAction = hint.OnClick;
                    slot.Root.GetComponent<Graphic>().raycastTarget = hint.OnClick != null;
                }
                else if (slot.Root.gameObject.activeSelf)
                {
                    slot.ClickAction = null;
                    slot.Root.gameObject.SetActive(false);
                }
            }

            if (_strumHintSlot != null && count >= 1)
            {
                _strumHintSlot.SetSiblingIndex(1);
            }

            if (!string.Equals(_rightCaption.text, props.RightCaption, StringComparison.Ordinal))
            {
                _rightCaption.text = props.RightCaption;
            }
            bool hasCaption = !string.IsNullOrWhiteSpace(props.RightCaption);
            if (_rightWrap.gameObject.activeSelf != hasCaption)
            {
                _rightWrap.gameObject.SetActive(hasCaption);
            }
            if (hasCaption && props.RightCaption.IndexOf("FretShift", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                var mark = FretShiftBranding.GetMarkSprite();
                _brandMarkImg.sprite = mark;
                bool showMark = mark != null;
                if (_brandMarkImg.gameObject.activeSelf != showMark) _brandMarkImg.gameObject.SetActive(showMark);
            }
            else if (_brandMarkImg.gameObject.activeSelf)
            {
                _brandMarkImg.gameObject.SetActive(false);
            }
        }
    }
}
