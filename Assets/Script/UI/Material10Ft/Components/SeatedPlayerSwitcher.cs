#nullable enable
using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using YARG.Helpers.Extensions;

namespace YARG.UI.Material10Ft
{
    public sealed class SeatedPlayerSwitcherProps
    {
        public IReadOnlyList<SeatedAccountEntry> Accounts = Array.Empty<SeatedAccountEntry>();
        public Guid ActiveAccountId;
        public string? RightHintText = "Yellow Fret switches account";
    }

    /// <summary>
    /// Reusable M3 Expressive Connected Account Switcher shared across Account Hub (V3-04A) and Gear Shop (V3-05B).
    /// </summary>
    public sealed class SeatedPlayerSwitcher : UiComponent<SeatedPlayerSwitcherProps>
    {
        private readonly int _padX;
        private RectTransform _pillsHost = null!;
        private TextMeshProUGUI _rightHint = null!;

        public event Action<Guid>? AccountSelected;

        public SeatedPlayerSwitcher(int padX = 48)
        {
            _padX = padX;
        }

        protected override void OnMount(RectTransform root)
        {
            MaterialLayout.SetLayout(root, flexW: 1f, flexH: 1f);
            MaterialLayout.AddHLayout(
                root,
                spacing: 12f,
                padding: new RectOffset(_padX, _padX, 0, 0),
                align: TextAnchor.MiddleLeft);

            MaterialLayout.CreateFretPromptBadge(root, FretPromptKind.Yellow, size: 24f);

            var lbl = MaterialLayout.CreateText(root, "Active Account", 13.5f, MaterialTokens.OnSurfaceVariant, FontWeight.Bold, allowOverflow: true);
            MaterialLayout.SetLayout(lbl, height: 22f, flexW: 0f, flexH: 0f);

            _pillsHost = MaterialLayout.CreateChild(root, "SeatsHost");
            MaterialLayout.SetLayout(_pillsHost, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(_pillsHost, spacing: 4f, align: TextAnchor.MiddleLeft);

            MaterialLayout.CreateSpacer(root, flexW: true);

            _rightHint = MaterialLayout.CreateText(root, string.Empty, 13.5f, MaterialTokens.OnSurfaceVariant, FontWeight.Medium, TextAlignmentOptions.MidlineRight, allowOverflow: true);
            MaterialLayout.SetLayout(_rightHint, height: 22f, flexW: 0f, flexH: 0f);
        }

        protected override void OnBind(SeatedPlayerSwitcherProps props)
        {
            _pillsHost.DestroyChildren();
            string dot = MaterialTokens.MidDot();
            int total = props.Accounts.Count;

            for (int i = 0; i < total; i++)
            {
                var entry = props.Accounts[i];
                bool active = entry.Account.Id == props.ActiveAccountId;
                ConnectedSegment seg = total <= 1
                    ? ConnectedSegment.Single
                    : i == 0
                        ? ConnectedSegment.Left
                        : i == total - 1
                            ? ConnectedSegment.Right
                            : ConnectedSegment.Middle;

                Color bg = active ? MaterialTokens.FocusSurface : MaterialTokens.SurfaceContainer;
                Color textCol = active ? MaterialTokens.OnFocusSurface : MaterialTokens.OnSurfaceVariant;

                var chip = MaterialLayout.CreateSdfSurface(
                    _pillsHost,
                    $"Seat_{entry.Account.DisplayName}",
                    bg,
                    radius: MaterialTokens.RadiusFullPill,
                    segment: seg,
                    raycastTarget: true).rectTransform;
                MaterialLayout.SetLayout(chip, height: 36f, flexW: 0f, flexH: 0f);
                MaterialLayout.AddHLayout(chip, spacing: 7f, padding: new RectOffset(18, 18, 0, 0), align: TextAnchor.MiddleCenter);

                var txt = MaterialLayout.CreateText(
                    chip,
                    $"{entry.Account.DisplayName} {dot} ${entry.Account.CurrencyBalance:N0}",
                    14.5f,
                    textCol,
                    active ? FontWeight.Heavy : FontWeight.SemiBold,
                    TextAlignmentOptions.Center,
                    allowOverflow: true);
                MaterialLayout.SetLayout(txt, height: 22f, flexW: 0f, flexH: 0f);

                Guid capturedId = entry.Account.Id;
                MaterialLayout.MakeInteractive(chip, () => AccountSelected?.Invoke(capturedId));
            }

            bool hasHint = !string.IsNullOrWhiteSpace(props.RightHintText);
            _rightHint.gameObject.SetActive(hasHint);
            if (hasHint)
            {
                _rightHint.text = props.RightHintText!;
            }
        }
    }
}
