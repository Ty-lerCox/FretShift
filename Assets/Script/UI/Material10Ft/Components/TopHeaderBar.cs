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
            BackgroundColor = backgroundColor ?? MaterialTokens.BgTonal;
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
        public float TitleFontSize = 38f;
        public string? LeftSubtitle;
        public string? LeftChipText;
        public Color LeftChipTextColor = MaterialTokens.Cyan;
        public Color LeftChipBgColor = MaterialTokens.WithAlpha(MaterialTokens.Cyan, 0.14f);
        public string? LeftInlineRichText;
        public string? RightSubtitle;
        public IReadOnlyList<HeaderPillItem>? RightPills;
        public IReadOnlyList<HeaderStatItem>? RightStats;
    }

    /// <summary>
    /// Reusable quiet 10-foot page header (64-74px) supporting page title, era pill, inline fans readout,
    /// muted right caption, pill buttons (01b), and tabular stat readouts (03b, 04, 05).
    /// </summary>
    public sealed class TopHeaderBar : UiComponent<TopHeaderProps>
    {
        private readonly int _padX;
        private TextMeshProUGUI _titleTxt = null!;
        private TextMeshProUGUI _leftSubTxt = null!;
        private BadgePill _leftChip = null!;
        private TextMeshProUGUI _leftInlineTxt = null!;
        private TextMeshProUGUI _rightSubTxt = null!;
        private RectTransform _rightItemsHost = null!;

        public TopHeaderBar(int padX = 40)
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

            _titleTxt = MaterialLayout.CreateText(
                root,
                string.Empty,
                38f,
                MaterialTokens.TextPrimary,
                FontWeight.Heavy,
                TextAlignmentOptions.MidlineLeft,
                uppercase: true,
                allowOverflow: true);
            _titleTxt.characterSpacing = 2.2f;
            MaterialLayout.SetLayout(_titleTxt, height: MaterialLayout.SafeLineHeight(40f), flexW: 0f, flexH: 0f);

            _leftSubTxt = MaterialLayout.CreateText(
                root,
                string.Empty,
                14f,
                MaterialTokens.TextMuted,
                FontWeight.Bold,
                TextAlignmentOptions.MidlineLeft,
                uppercase: true,
                allowOverflow: true);
            _leftSubTxt.characterSpacing = 1.6f;
            MaterialLayout.SetLayout(_leftSubTxt, height: 22f, flexW: 0f, flexH: 0f);

            _leftChip = new BadgePill(fontSize: 13f, padX: 13, padY: 5, radius: 14);
            _leftChip.Mount(root);

            _leftInlineTxt = MaterialLayout.CreateText(
                root,
                string.Empty,
                15f,
                MaterialTokens.TextSecondary,
                FontWeight.Medium,
                TextAlignmentOptions.MidlineLeft,
                allowOverflow: true);
            MaterialLayout.SetLayout(_leftInlineTxt, height: 22f, flexW: 0f, flexH: 0f);

            MaterialLayout.CreateSpacer(root, flexW: true);

            _rightSubTxt = MaterialLayout.CreateText(
                root,
                string.Empty,
                15f,
                MaterialTokens.TextSecondary,
                FontWeight.Medium,
                TextAlignmentOptions.MidlineRight,
                allowOverflow: true);
            MaterialLayout.SetLayout(_rightSubTxt, height: 22f, flexW: 0f, flexH: 0f);

            _rightItemsHost = MaterialLayout.CreateChild(root, "RightItems");
            MaterialLayout.SetLayout(_rightItemsHost, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(_rightItemsHost, spacing: 18f, align: TextAnchor.MiddleRight);
        }

        protected override void OnBind(TopHeaderProps props)
        {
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
                    var badge = new BadgePill(fontSize: 14f, padX: 14, padY: 6, radius: 16);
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
                    var statRow = MaterialLayout.CreateChild(_rightItemsHost, $"Stat_{stat.Label}");
                    MaterialLayout.SetLayout(statRow, flexW: 0f, flexH: 0f);
                    MaterialLayout.AddHLayout(statRow, spacing: 8f, padding: new RectOffset(4, 4, 4, 4), align: TextAnchor.MiddleRight);

                    var k = MaterialLayout.CreateText(statRow, stat.Label, 13f, MaterialTokens.TextMuted, FontWeight.Bold, uppercase: true, allowOverflow: true);
                    k.characterSpacing = 1.6f;
                    MaterialLayout.SetLayout(k, height: 20f, flexW: 0f, flexH: 0f);

                    var v = MaterialLayout.CreateText(statRow, stat.Value, 21f, stat.ValueColor, FontWeight.Heavy, allowOverflow: true);
                    MaterialLayout.SetLayout(v, height: MaterialLayout.SafeLineHeight(21f), flexW: 0f, flexH: 0f);

                    if (stat.OnClick != null)
                    {
                        var click = stat.OnClick;
                        MaterialLayout.MakeInteractive(statRow, click);
                    }
                }
            }

            _rightItemsHost.gameObject.SetActive(hasRightItems);
        }
    }
}
