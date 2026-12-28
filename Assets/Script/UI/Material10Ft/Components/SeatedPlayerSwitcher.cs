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
        public string? RightHintText = "[YELLOW] CYCLES SEATS";
    }

    /// <summary>
    /// Reusable top-bar couch co-op [YELLOW] Active Player / Shopper Switcher
    /// shared across Account Hub (04), Gear Shop (05), and Main Menu (07).
    /// </summary>
    public sealed class SeatedPlayerSwitcher : UiComponent<SeatedPlayerSwitcherProps>
    {
        private readonly int _padX;
        private RectTransform _pillsHost = null!;
        private TextMeshProUGUI _rightHint = null!;

        public event Action<Guid>? AccountSelected;

        public SeatedPlayerSwitcher(int padX = 36)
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

            MaterialLayout.CreateFretDot(root, MaterialTokens.Gold, width: 18f, height: 11f);

            var lbl = MaterialLayout.CreateText(root, "ACTIVE PLAYER:", 13f, MaterialTokens.TextMuted, FontWeight.Bold, uppercase: true, allowOverflow: true);
            lbl.characterSpacing = 1.6f;
            MaterialLayout.SetLayout(lbl, height: 20f, flexW: 0f, flexH: 0f);

            _pillsHost = MaterialLayout.CreateChild(root, "SeatsHost");
            MaterialLayout.SetLayout(_pillsHost, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(_pillsHost, spacing: 8f, align: TextAnchor.MiddleLeft);

            MaterialLayout.CreateSpacer(root, flexW: true);

            _rightHint = MaterialLayout.CreateText(root, string.Empty, 13f, MaterialTokens.TextMuted, FontWeight.SemiBold, TextAlignmentOptions.MidlineRight, uppercase: true, allowOverflow: true);
            _rightHint.characterSpacing = 1.4f;
            MaterialLayout.SetLayout(_rightHint, height: 20f, flexW: 0f, flexH: 0f);
        }

        protected override void OnBind(SeatedPlayerSwitcherProps props)
        {
            _pillsHost.DestroyChildren();
            string dot = MaterialTokens.MidDot();

            foreach (var entry in props.Accounts)
            {
                bool active = entry.Account.Id == props.ActiveAccountId;
                Color bg = active ? MaterialTokens.WithAlpha(MaterialTokens.Cyan, 0.20f) : MaterialTokens.BgChipIdle;
                Color? border = active ? MaterialTokens.Cyan : null;
                Color textCol = active ? Color.white : MaterialTokens.TextSecondary;

                var chip = MaterialLayout.CreatePanel(
                    _pillsHost,
                    $"Seat_{entry.Account.DisplayName}",
                    bg,
                    radius: 15,
                    borderColor: border,
                    borderThickness: active ? 2 : 0,
                    raycastTarget: true);
                MaterialLayout.SetLayout(chip, height: 30f, flexW: 0f, flexH: 0f);
                MaterialLayout.AddHLayout(chip, spacing: 7f, padding: new RectOffset(13, 13, 0, 0), align: TextAnchor.MiddleCenter);

                if (active)
                {
                    MaterialLayout.CreateStatusDot(chip, MaterialTokens.Cyan, size: 7f);
                }

                var txt = MaterialLayout.CreateText(
                    chip,
                    $"{entry.Account.DisplayName} {dot} ${entry.Account.CurrencyBalance:N0}",
                    13.5f,
                    textCol,
                    active ? FontWeight.Bold : FontWeight.Medium,
                    TextAlignmentOptions.Center,
                    allowOverflow: true);
                MaterialLayout.SetLayout(txt, height: 20f, flexW: 0f, flexH: 0f);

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
