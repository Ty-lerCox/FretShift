#nullable enable
using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using YARG.Core.Chart.RealGuitar;
using YARG.Helpers.Extensions;

namespace YARG.UI.Material10Ft
{
    /// <summary>
    /// Reusable GPU-SDF 2D Fretboard Neck + Studio Gold Capo Clamp Bar strip for Pre-Song Lobby,
    /// Quickplay Detail Stage, and the 60-Second Real Guitar Capo Lab.
    /// Shows physical nut + frets 1..N, locked behind-capo shading, sculptural Studio Gold Capo Bar at
    /// <c>EffectiveCapo</c> (plus ghost marker at <c>OriginalCapo</c> when Move Physical Capo slid/removed it),
    /// active 4-fret hand zone with physical + capo-relative labels, Drop-Pedal badge, and optional Lab CTA.
    /// </summary>
    public sealed class RealGuitarCapoStripWidget
    {
        private readonly bool _compact;
        private readonly int _fretCount;

        private RectTransform _root = null!;
        private TextMeshProUGUI _physicalActionTxt = null!;
        private BadgePill _pedalBadge = null!;
        private BadgePill _virtualTuningBadge = null!;
        private BadgePill _trimBadge = null!;
        private SdfRoundedImage _labBtn = null!;
        private Action? _onOpenLab;
        private RectTransform _neckHost = null!;

        public RectTransform Root => _root;

        public RealGuitarCapoStripWidget(bool compact = false)
        {
            _compact = compact;
            _fretCount = compact ? 8 : 10;
        }

        public void Mount(Transform parent)
        {
            _root = MaterialLayout.CreateSdfSurface(
                parent,
                "RealGuitarCapoStrip",
                MaterialTokens.SurfaceContainerLow,
                radius: _compact ? 20f : 26f,
                borderColor: MaterialTokens.OutlineVariant,
                borderThickness: 1f).rectTransform;
            MaterialLayout.SetLayout(_root, height: _compact ? 94f : 104f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(
                _root,
                spacing: _compact ? 6f : 8f,
                padding: _compact ? new RectOffset(16, 16, 10, 10) : new RectOffset(22, 22, 11, 11),
                align: TextAnchor.UpperLeft,
                expandWidth: true,
                expandHeight: false);

            // Top summary row: Physical Capo placement + Drop-Pedal badge + Virtual E-Std badge + Capo Lab CTA
            var headRow = MaterialLayout.CreateChild(_root, "CapoStripHeader");
            MaterialLayout.SetLayout(headRow, height: _compact ? 26f : 30f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(headRow, spacing: 10f, align: TextAnchor.MiddleLeft);

            MaterialLayout.CreateIcon(headRow, "straighten", _compact ? 16f : 18f, MaterialTokens.Primary);

            _physicalActionTxt = MaterialLayout.CreateText(
                headRow,
                "Open Neck (No Capo)",
                _compact ? 13.5f : 15f,
                MaterialTokens.OnSurface,
                FontWeight.Bold,
                allowOverflow: true);
            MaterialLayout.SetLayout(_physicalActionTxt, height: 22f, flexW: 1f, flexH: 0f);

            _virtualTuningBadge = new BadgePill(_compact ? 11.5f : 12.5f, 12, 4, MaterialTokens.RadiusFullPill, FontWeight.Bold);
            _virtualTuningBadge.Mount(headRow);
            _virtualTuningBadge.SetVisible(false);

            _trimBadge = new BadgePill(_compact ? 11.5f : 12.5f, 12, 4, MaterialTokens.RadiusFullPill, FontWeight.Bold);
            _trimBadge.Mount(headRow);
            _trimBadge.SetVisible(false);

            _pedalBadge = new BadgePill(_compact ? 12f : 13f, 14, 5, MaterialTokens.RadiusFullPill, FontWeight.Bold);
            _pedalBadge.Mount(headRow);

            _labBtn = MaterialLayout.CreateSdfPill(
                headRow,
                "OpenCapoLabPill",
                MaterialTokens.PrimaryContainer,
                borderColor: MaterialTokens.PrimarySubtleRing,
                borderThickness: 1f,
                raycastTarget: true);
            MaterialLayout.SetLayout(_labBtn, height: _compact ? 26f : 30f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(_labBtn, spacing: 6f, padding: new RectOffset(12, 14, 0, 0), align: TextAnchor.MiddleCenter);
            MaterialLayout.CreateIcon(_labBtn.rectTransform, "tune", 14f, MaterialTokens.Primary);
            var labTxt = MaterialLayout.CreateText(
                _labBtn.rectTransform,
                _compact ? "Capo Lab" : "60s Capo & Tuner Lab",
                _compact ? 12f : 12.5f,
                MaterialTokens.OnPrimaryContainer,
                FontWeight.Bold,
                allowOverflow: true);
            MaterialLayout.SetLayout(labTxt, height: 18f, flexW: 0f, flexH: 0f);
            MaterialLayout.MakeInteractive(_labBtn.rectTransform, () => _onOpenLab?.Invoke());
            _labBtn.gameObject.SetActive(false);

            // Bottom visual 10-fret neck diagram
            _neckHost = MaterialLayout.CreateSdfSurface(
                _root,
                "VisualNeckBoard",
                MaterialTokens.SurfaceContainerLowest,
                radius: 14f).rectTransform;
            MaterialLayout.SetLayout(_neckHost, height: _compact ? 42f : 46f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(_neckHost, spacing: 3f, padding: new RectOffset(8, 8, 4, 4), align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: true);
        }

        public void SetVisible(bool visible)
        {
            if (_root != null && _root.gameObject.activeSelf != visible)
            {
                _root.gameObject.SetActive(visible);
            }
        }

        public void Bind(
            RealGuitarTransposePlan plan,
            bool capoRelativePrimary,
            double activeTrimCents = 0.0,
            Action? onOpenCapoLab = null)
        {
            _onOpenLab = onOpenCapoLab;
            _labBtn.gameObject.SetActive(onOpenCapoLab != null);

            string dot = MaterialTokens.MidDot();
            _physicalActionTxt.text = $"{plan.FormatPhysicalCapoAction()}  <color=#B8B2A8>{dot}  {plan.FormatModeLabel()}</color>";

            bool hasShift = plan.GuitarMonitorShift != 0;
            _pedalBadge.Bind(new BadgePillProps(
                plan.FormatDropPedalSummary(),
                hasShift ? MaterialTokens.PrimaryContainer : MaterialTokens.TertiaryContainer,
                hasShift ? MaterialTokens.OnPrimaryContainer : MaterialTokens.StageSage));

            string virtualBadge = plan.FormatVirtualTuningBadge();
            bool showVirtual = !string.IsNullOrEmpty(virtualBadge);
            _virtualTuningBadge.SetVisible(showVirtual);
            if (showVirtual)
            {
                _virtualTuningBadge.Bind(new BadgePillProps(
                    virtualBadge,
                    MaterialTokens.TertiaryContainer,
                    MaterialTokens.StageSage));
            }

            bool showTrim = plan.EffectiveCapo > 0 && Math.Abs(activeTrimCents) >= 1.0;
            _trimBadge.SetVisible(showTrim);
            if (showTrim)
            {
                _trimBadge.Bind(new BadgePillProps(
                    $"Trim {Math.Round(activeTrimCents):+0;-0}c",
                    MaterialTokens.PrimaryContainer,
                    MaterialTokens.Primary));
            }

            RebuildNeckCells(plan, capoRelativePrimary);
        }

        private void RebuildNeckCells(RealGuitarTransposePlan plan, bool capoRelativePrimary)
        {
            _neckHost.DestroyChildren();

            int effCapo = Math.Max(0, plan.EffectiveCapo);
            int origCapo = Math.Max(0, plan.OriginalCapo);
            int maxFret = Math.Max(_fretCount, Math.Max(effCapo + 4, origCapo + 2));
            maxFret = Math.Min(maxFret, 14);

            // Nut [0] Pill
            bool isOpenActive = effCapo == 0;
            var nut = MaterialLayout.CreateSdfSurface(
                _neckHost,
                "Nut_0",
                isOpenActive ? MaterialTokens.TertiaryContainer : MaterialTokens.SurfaceContainer,
                radius: 9f,
                borderColor: isOpenActive ? MaterialTokens.StageSage : MaterialTokens.OutlineVariant,
                borderThickness: isOpenActive ? 1.5f : 1f).rectTransform;
            MaterialLayout.SetLayout(nut, width: _compact ? 54f : 66f, flexW: 0f, flexH: 1f);
            MaterialLayout.AddHLayout(nut, align: TextAnchor.MiddleCenter);
            var nutTxt = MaterialLayout.CreateText(
                nut,
                isOpenActive ? "OPEN" : "NUT 0",
                _compact ? 11f : 11.5f,
                isOpenActive ? MaterialTokens.StageSage : MaterialTokens.OnSurfaceMuted,
                FontWeight.Heavy,
                TextAlignmentOptions.Center,
                allowOverflow: true);
            MaterialLayout.SetLayout(nutTxt, flexW: 1f, flexH: 1f);

            for (int f = 1; f <= maxFret; f++)
            {
                bool isCapoClamp = effCapo > 0 && f == effCapo;
                bool isBehindCapo = effCapo > 0 && f < effCapo;
                bool isOriginalGhost = plan.CapoDrop > 0 && f == origCapo && f != effCapo;
                bool isInHandZone = f > effCapo && f <= effCapo + 4;
                bool isInlayFret = f is 3 or 5 or 7 or 9 or 12;

                Color cellBg;
                Color? borderCol = null;
                float borderW = 0f;
                Color txtCol;
                string label;

                if (isCapoClamp)
                {
                    cellBg = MaterialTokens.Primary;
                    txtCol = MaterialTokens.OnPrimary;
                    label = $"CAPO {f}";
                }
                else if (isOriginalGhost)
                {
                    cellBg = MaterialTokens.SurfaceContainer;
                    borderCol = MaterialTokens.PrimarySubtleRing;
                    borderW = 1.5f;
                    txtCol = MaterialTokens.Primary;
                    label = $"WAS {f}";
                }
                else if (isBehindCapo)
                {
                    cellBg = MaterialTokens.WithAlpha(MaterialTokens.SurfaceContainer, 0.35f);
                    txtCol = MaterialTokens.WithAlpha(MaterialTokens.OnSurfaceMuted, 0.42f);
                    label = f.ToString();
                }
                else if (isInHandZone)
                {
                    cellBg = MaterialTokens.SurfaceContainerHigh;
                    borderCol = MaterialTokens.WithAlpha(MaterialTokens.StageSage, 0.30f);
                    borderW = 1f;
                    txtCol = MaterialTokens.OnSurface;
                    string prim = RealGuitarTranspose.FormatPrimaryFretLabel(f, effCapo, capoRelativePrimary);
                    string hint = RealGuitarTranspose.FormatSecondaryFretHint(f, effCapo, capoRelativePrimary);
                    label = !_compact && hint.Length > 0 ? $"{prim} <color=#B8B2A8>{hint}</color>" : prim;
                }
                else
                {
                    cellBg = MaterialTokens.SurfaceContainer;
                    txtCol = isInlayFret ? MaterialTokens.OnSurfaceVariant : MaterialTokens.OnSurfaceMuted;
                    label = RealGuitarTranspose.FormatPrimaryFretLabel(f, effCapo, capoRelativePrimary);
                }

                var cell = MaterialLayout.CreateSdfSurface(
                    _neckHost,
                    $"FretCell_{f}",
                    cellBg,
                    radius: 9f,
                    gradientEndColor: isCapoClamp ? MaterialTokens.PrimaryGradientEnd : null,
                    borderColor: borderCol,
                    borderThickness: borderW,
                    shadowSoftness: isCapoClamp ? 12f : 0f,
                    shadowOffsetY: -3f,
                    shadowAlpha: isCapoClamp ? 0.42f : 0f,
                    shadowIsGoldGlow: isCapoClamp).rectTransform;
                MaterialLayout.SetLayout(cell, width: isCapoClamp ? (_compact ? 68f : 80f) : 32f, flexW: isCapoClamp ? 0f : 1f, flexH: 1f);
                MaterialLayout.AddHLayout(cell, align: TextAnchor.MiddleCenter);

                var cellTxt = MaterialLayout.CreateText(
                    cell,
                    label,
                    isCapoClamp ? (_compact ? 11.5f : 12.5f) : (_compact ? 11.5f : 12f),
                    txtCol,
                    isCapoClamp || isInHandZone ? FontWeight.Heavy : FontWeight.SemiBold,
                    TextAlignmentOptions.Center,
                    allowOverflow: true);
                MaterialLayout.SetLayout(cellTxt, flexW: 1f, flexH: 1f);
            }
        }
    }
}
