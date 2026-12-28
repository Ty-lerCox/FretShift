#nullable enable
using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using YARG.Helpers.Extensions;

namespace YARG.UI.Material10Ft
{
    public readonly struct FretHintItem
    {
        public readonly Color FretColor;
        public readonly string Label;
        public readonly Action? OnClick;

        public FretHintItem(Color fretColor, string label, Action? onClick = null)
        {
            FretColor = fretColor;
            Label = label;
            OnClick = onClick;
        }
    }

    public sealed class FretFooterProps
    {
        public IReadOnlyList<FretHintItem> Hints = Array.Empty<FretHintItem>();
        public string RightCaption = string.Empty;
    }

    /// <summary>
    /// Locked 5-Fret Semantic Footer Dock (52px) shared by all 12 Material10Ft screens.
    /// Green=Confirm/Play, Red=Back, Yellow=Switch/Utility, Blue=Category/Filter, Orange=Options/Shop.
    /// </summary>
    public sealed class FretFooterDock : UiComponent<FretFooterProps>
    {
        private sealed class HintSlot
        {
            public RectTransform Root = null!;
            public Image DotImg = null!;
            public TextMeshProUGUI LabelTxt = null!;
            public Action? ClickAction;
        }

        private readonly float _height;
        private readonly int _padX;
        private readonly List<HintSlot> _hintPool = new();
        private RectTransform _hintsHost = null!;
        private RectTransform _rightWrap = null!;
        private Image _brandMarkImg = null!;
        private TextMeshProUGUI _rightCaption = null!;

        public FretFooterDock(float height = 52f, int padX = 40)
        {
            _height = height;
            _padX = padX;
        }

        protected override void OnMount(RectTransform root)
        {
            var bg = root.gameObject.AddComponent<Image>();
            bg.color = MaterialTokens.BgFooter;
            bg.raycastTarget = true;
            MaterialLayout.SetLayout(root, height: _height, flexW: 1f, flexH: 0f);

            MaterialLayout.AddHLayout(
                root,
                spacing: 20f,
                padding: new RectOffset(_padX, _padX, 0, 0),
                align: TextAnchor.MiddleLeft);

            _hintsHost = MaterialLayout.CreateChild(root, "FretHints");
            MaterialLayout.SetLayout(_hintsHost, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(_hintsHost, spacing: 24f, align: TextAnchor.MiddleLeft);

            MaterialLayout.CreateSpacer(root, flexW: true);

            _rightWrap = MaterialLayout.CreateChild(root, "RightBrandWrap");
            MaterialLayout.SetLayout(_rightWrap, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(_rightWrap, spacing: 8f, align: TextAnchor.MiddleRight);

            var markRt = MaterialLayout.CreateChild(_rightWrap, "FretShiftMark");
            MaterialLayout.SetLayout(markRt, width: 18f, height: 18f, flexW: 0f, flexH: 0f);
            _brandMarkImg = markRt.gameObject.AddComponent<Image>();
            _brandMarkImg.preserveAspect = true;
            _brandMarkImg.raycastTarget = false;
            markRt.gameObject.SetActive(false);

            _rightCaption = MaterialLayout.CreateText(
                _rightWrap,
                string.Empty,
                13f,
                MaterialTokens.TextMuted,
                FontWeight.SemiBold,
                TextAlignmentOptions.MidlineRight,
                uppercase: true,
                allowOverflow: true);
            _rightCaption.characterSpacing = 1.6f;
            MaterialLayout.SetLayout(_rightCaption, height: 20f, flexW: 0f, flexH: 0f);
        }

        protected override void OnBind(FretFooterProps props)
        {
            int count = props.Hints.Count;
            while (_hintPool.Count < count)
            {
                int slotIdx = _hintPool.Count;
                var item = MaterialLayout.CreatePanel(
                    _hintsHost,
                    $"Hint_{slotIdx}",
                    Color.clear,
                    radius: 8,
                    raycastTarget: true);
                MaterialLayout.SetLayout(item, flexW: 0f, flexH: 0f);
                MaterialLayout.AddHLayout(item, spacing: 9f, padding: new RectOffset(4, 6, 6, 6), align: TextAnchor.MiddleLeft);

                var dot = MaterialLayout.CreateFretDot(item, MaterialTokens.Emerald, width: 24f, height: 14f);

                var lbl = MaterialLayout.CreateText(
                    item,
                    string.Empty,
                    16f,
                    MaterialTokens.TextLight,
                    FontWeight.Bold,
                    TextAlignmentOptions.MidlineLeft,
                    uppercase: true,
                    allowOverflow: true);
                lbl.characterSpacing = 1.8f;
                MaterialLayout.SetLayout(lbl, height: 22f, flexW: 0f, flexH: 0f);

                var slot = new HintSlot
                {
                    Root = item,
                    DotImg = dot.GetComponent<Image>(),
                    LabelTxt = lbl,
                };
                MaterialLayout.MakeInteractive(item, () => slot.ClickAction?.Invoke());
                _hintPool.Add(slot);
            }

            for (int i = 0; i < _hintPool.Count; i++)
            {
                var slot = _hintPool[i];
                if (i < count)
                {
                    var hint = props.Hints[i];
                    if (!slot.Root.gameObject.activeSelf) slot.Root.gameObject.SetActive(true);
                    slot.DotImg.color = hint.FretColor;
                    if (!string.Equals(slot.LabelTxt.text, hint.Label, StringComparison.Ordinal))
                    {
                        slot.LabelTxt.text = hint.Label;
                    }
                    slot.ClickAction = hint.OnClick;
                    slot.Root.GetComponent<Image>().raycastTarget = hint.OnClick != null;
                }
                else if (slot.Root.gameObject.activeSelf)
                {
                    slot.ClickAction = null;
                    slot.Root.gameObject.SetActive(false);
                }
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
            if (hasCaption && props.RightCaption.IndexOf("FRETSHIFT", StringComparison.OrdinalIgnoreCase) >= 0)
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
