#nullable enable
using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using YARG.Helpers.Extensions;

namespace YARG.UI.Material10Ft
{
    public readonly struct HeaderPillItem
    {
        public readonly string Text;
        public readonly Color TextColor;
        public readonly Color BackgroundColor;
        public readonly Action? OnClick;

        public HeaderPillItem(string text, Color textColor, Color? backgroundColor = null, Action? onClick = null)
        {
            Text = text;
            TextColor = textColor;
            BackgroundColor = backgroundColor ?? MaterialTokens.SurfaceContainerLow;
            OnClick = onClick;
        }
    }

    public readonly struct HeaderStatItem
    {
        public readonly string Label;
        public readonly string Value;
        public readonly Color ValueColor;
        public readonly Action? OnClick;

        public HeaderStatItem(string label, string value, Color valueColor, Action? onClick = null)
        {
            Label = label;
            Value = value;
            ValueColor = valueColor;
            OnClick = onClick;
        }
    }

    public sealed class TopHeaderProps
    {
        public string Title = string.Empty;
        public float TitleFontSize = 36f;
        public string? LeftSubtitle;
        public string? LeftChipText;
        public Color LeftChipTextColor = MaterialTokens.OnPrimaryContainer;
        public Color LeftChipBgColor = MaterialTokens.PrimaryContainer;
        public string? LeftInlineRichText;
        public string? RightSubtitle;
        public IReadOnlyList<HeaderPillItem>? RightPills;
        public IReadOnlyList<HeaderStatItem>? RightStats;
        public Action? OnBackClick;
    }

    /// <summary>
    /// Reusable M3 Expressive 10-foot page header supporting optional circular Back button,
    /// sculptural <c>Outfit</c> Headline, warm tonal status pills, and tabular stat capsules.
    /// </summary>
    public sealed class TopHeaderBar : UiComponent<TopHeaderProps>
    {
        private readonly int _padX;
        private RectTransform _backBtnRt = null!;
        private Action? _backClick;
        private TextMeshProUGUI _titleTxt = null!;
        private TextMeshProUGUI _leftSubTxt = null!;
        private BadgePill _leftChip = null!;
        private TextMeshProUGUI _leftInlineTxt = null!;
        private TextMeshProUGUI _rightSubTxt = null!;
        private RectTransform _rightItemsHost = null!;

        public TopHeaderBar(int padX = 48)
        {
            _padX = padX;
        }

        protected override void OnMount(RectTransform root)
        {
            MaterialLayout.SetLayout(root, flexW: 1f, flexH: 1f);
            MaterialLayout.AddHLayout(
                root,
                spacing: 16f,
                padding: new RectOffset(_padX, _padX, 0, 0),
                align: TextAnchor.MiddleLeft);

            var backSdf = MaterialLayout.CreateSdfPill(
                root,
                "BackCircleBtn",
                MaterialTokens.SurfaceContainer,
                raycastTarget: true);
            _backBtnRt = backSdf.rectTransform;
            MaterialLayout.SetLayout(_backBtnRt, width: 46f, height: 46f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(_backBtnRt, align: TextAnchor.MiddleCenter);
            if (MaterialLayout.CreateIcon(_backBtnRt, "arrow_back", 22f, MaterialTokens.OnSurface) == null)
            {
                var arrow = MaterialLayout.CreateDisplayText(_backBtnRt, MaterialTokens.ArrowLeft(), 20f, MaterialTokens.OnSurface, FontWeight.Bold, TextAlignmentOptions.Center, allowOverflow: true);
                MaterialLayout.SetLayout(arrow, width: 24f, height: 24f);
            }
            MaterialLayout.MakeInteractive(_backBtnRt, () => _backClick?.Invoke());
            _backBtnRt.gameObject.SetActive(false);

            _titleTxt = MaterialLayout.CreateDisplayText(
                root,
                string.Empty,
                36f,
                MaterialTokens.OnSurface,
                FontWeight.Bold,
                TextAlignmentOptions.MidlineLeft,
                uppercase: false,
                allowOverflow: true);
            _titleTxt.characterSpacing = -0.3f;
            MaterialLayout.SetLayout(_titleTxt, height: MaterialLayout.SafeLineHeight(38f), flexW: 0f, flexH: 0f);

            _leftSubTxt = MaterialLayout.CreateText(
                root,
                string.Empty,
                14.5f,
                MaterialTokens.OnSurfaceVariant,
                FontWeight.SemiBold,
                TextAlignmentOptions.MidlineLeft,
                uppercase: false,
                allowOverflow: true);
            MaterialLayout.SetLayout(_leftSubTxt, height: 22f, flexW: 0f, flexH: 0f);

            _leftChip = new BadgePill(fontSize: 13.5f, padX: 15, padY: 6, radius: MaterialTokens.RadiusFullPill);
            _leftChip.Mount(root);

            _leftInlineTxt = MaterialLayout.CreateText(
                root,
                string.Empty,
                15f,
                MaterialTokens.OnSurfaceVariant,
                FontWeight.Medium,
                TextAlignmentOptions.MidlineLeft,
                allowOverflow: true);
            MaterialLayout.SetLayout(_leftInlineTxt, height: 22f, flexW: 0f, flexH: 0f);

            MaterialLayout.CreateSpacer(root, flexW: true);

            _rightSubTxt = MaterialLayout.CreateText(
                root,
                string.Empty,
                15f,
                MaterialTokens.OnSurfaceVariant,
                FontWeight.Medium,
                TextAlignmentOptions.MidlineRight,
                allowOverflow: true);
            MaterialLayout.SetLayout(_rightSubTxt, height: 22f, flexW: 0f, flexH: 0f);

            _rightItemsHost = MaterialLayout.CreateChild(root, "RightItems");
            MaterialLayout.SetLayout(_rightItemsHost, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(_rightItemsHost, spacing: 14f, align: TextAnchor.MiddleRight);
        }

        protected override void OnBind(TopHeaderProps props)
        {
            _backClick = props.OnBackClick;
            _backBtnRt.gameObject.SetActive(_backClick != null);

            _titleTxt.fontSize = props.TitleFontSize;
            _titleTxt.text = props.Title;
            MaterialLayout.SetLayout(_titleTxt, height: MaterialLayout.SafeLineHeight(props.TitleFontSize), flexW: 0f, flexH: 0f);

            bool hasLeftSub = !string.IsNullOrWhiteSpace(props.LeftSubtitle);
            _leftSubTxt.gameObject.SetActive(hasLeftSub);
            if (hasLeftSub)
            {
                _leftSubTxt.text = props.LeftSubtitle!;
            }

            bool hasChip = !string.IsNullOrWhiteSpace(props.LeftChipText);
            _leftChip.SetVisible(hasChip);
            if (hasChip)
            {
                _leftChip.Bind(new BadgePillProps(props.LeftChipText!, props.LeftChipBgColor, props.LeftChipTextColor));
            }

            bool hasInline = !string.IsNullOrWhiteSpace(props.LeftInlineRichText);
            _leftInlineTxt.gameObject.SetActive(hasInline);
            if (hasInline)
            {
                _leftInlineTxt.text = props.LeftInlineRichText!;
            }

            bool hasRightSub = !string.IsNullOrWhiteSpace(props.RightSubtitle);
            _rightSubTxt.gameObject.SetActive(hasRightSub);
            if (hasRightSub)
            {
                _rightSubTxt.text = props.RightSubtitle!;
            }

            _rightItemsHost.DestroyChildren();

            bool hasRightItems = false;
            if (props.RightPills != null && props.RightPills.Count > 0)
            {
                hasRightItems = true;
                foreach (var pill in props.RightPills)
                {
                    var badge = new BadgePill(fontSize: 14.5f, padX: 16, padY: 8, radius: MaterialTokens.RadiusFullPill);
                    badge.Mount(_rightItemsHost);
                    badge.Bind(new BadgePillProps(pill.Text, pill.BackgroundColor, pill.TextColor));
                    if (pill.OnClick != null)
                    {
                        var click = pill.OnClick;
                        MaterialLayout.MakeInteractive(badge.Root, click);
                    }
                }
            }

            if (props.RightStats != null && props.RightStats.Count > 0)
            {
                hasRightItems = true;
                foreach (var stat in props.RightStats)
                {
                    var statPill = MaterialLayout.CreateSdfPill(_rightItemsHost, $"Stat_{stat.Label}", MaterialTokens.GlassChip, raycastTarget: stat.OnClick != null).rectTransform;
                    MaterialLayout.SetLayout(statPill, height: 42f, flexW: 0f, flexH: 0f);
                    MaterialLayout.AddHLayout(statPill, spacing: 8f, padding: new RectOffset(18, 18, 0, 0), align: TextAnchor.MiddleCenter);

                    var k = MaterialLayout.CreateText(statPill, stat.Label, 13.5f, MaterialTokens.OnSurfaceVariant, FontWeight.SemiBold, allowOverflow: true);
                    MaterialLayout.SetLayout(k, height: 20f, flexW: 0f, flexH: 0f);

                    var v = MaterialLayout.CreateDisplayText(statPill, stat.Value, 17f, stat.ValueColor, FontWeight.Bold, allowOverflow: true);
                    MaterialLayout.SetLayout(v, height: MaterialLayout.SafeLineHeight(17f), flexW: 0f, flexH: 0f);

                    if (stat.OnClick != null)
                    {
                        var click = stat.OnClick;
                        MaterialLayout.MakeInteractive(statPill, click);
                    }
                }
            }

            _rightItemsHost.gameObject.SetActive(hasRightItems);
        }
    }
}
