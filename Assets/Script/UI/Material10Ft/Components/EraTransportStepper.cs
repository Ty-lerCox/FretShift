#nullable enable
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace YARG.UI.Material10Ft
{
    /// <summary>
    /// Reusable 4-Era Transport Progression Ladder (Era 1 Garage -> Era 2 Tour Van -> Era 3 Tour Bus -> Era 4 Private Jet).
    /// Binds active era in-place with Done (Stage Sage), Current (Studio Gold container), and Locked (quiet well) states.
    /// </summary>
    public sealed class EraTransportStepper : UiComponent<int>
    {
        private readonly SdfRoundedImage[] _bgs = new SdfRoundedImage[4];
        private readonly Image[] _checkIcons = new Image[4];
        private readonly TextMeshProUGUI[] _labels = new TextMeshProUGUI[4];

        private static readonly (int Era, string Name, string Req)[] Steps =
        {
            (1, "Era 1 · Garage", ""),
            (2, "Era 2 · Tour Van", ""),
            (3, "Era 3 · Tour Bus", "(2.5K)"),
            (4, "Era 4 · Private Jet", "(10K)"),
        };

        protected override void OnMount(RectTransform root)
        {
            MaterialLayout.SetLayout(root, height: 46f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(root, spacing: 6f, align: TextAnchor.MiddleCenter, expandWidth: true, expandHeight: true);

            for (int i = 0; i < Steps.Length; i++)
            {
                ConnectedSegment seg = i == 0
                    ? ConnectedSegment.Left
                    : i == Steps.Length - 1
                        ? ConnectedSegment.Right
                        : ConnectedSegment.Middle;

                var cell = MaterialLayout.CreateSdfSurface(
                    root,
                    $"EraStep_{i + 1}",
                    MaterialTokens.SurfaceContainer,
                    radius: MaterialTokens.RadiusFullPill,
                    segment: seg);
                MaterialLayout.SetLayout(cell, flexW: 1f, flexH: 1f);
                MaterialLayout.AddHLayout(cell, spacing: 7f, padding: new RectOffset(10, 10, 0, 0), align: TextAnchor.MiddleCenter);

                var ck = MaterialLayout.CreateChild(cell.rectTransform, "CheckIcon");
                MaterialLayout.SetLayout(ck, width: 15f, height: 15f, flexW: 0f, flexH: 0f);
                var ckImg = ck.gameObject.AddComponent<Image>();
                ckImg.sprite = MaterialTokens.GetCheckmarkSprite();
                ckImg.preserveAspect = true;
                ckImg.color = MaterialTokens.StageSage;
                ckImg.raycastTarget = false;
                ck.gameObject.SetActive(false);

                var lbl = MaterialLayout.CreateText(cell.rectTransform, string.Empty, 14f, MaterialTokens.OnSurfaceVariant, FontWeight.Bold, TextAlignmentOptions.Center, allowOverflow: true);
                MaterialLayout.SetLayout(lbl, height: 22f, flexW: 0f, flexH: 0f);

                _bgs[i] = cell;
                _checkIcons[i] = ckImg;
                _labels[i] = lbl;
            }
        }

        protected override void OnBind(int activeEra)
        {
            string dot = MaterialTokens.MidDot();

            for (int i = 0; i < Steps.Length; i++)
            {
                var step = Steps[i];
                string name = step.Name.Replace("·", dot);
                bool done = activeEra > step.Era;
                bool current = activeEra == step.Era;

                _checkIcons[i].gameObject.SetActive(done);
                if (done)
                {
                    _bgs[i].color = MaterialTokens.TertiaryContainer;
                    _bgs[i].SetBorder(0f, Color.clear);
                    _labels[i].color = MaterialTokens.StageSage;
                    _labels[i].fontWeight = FontWeight.Bold;
                    _labels[i].text = name;
                }
                else if (current)
                {
                    _bgs[i].color = MaterialTokens.PrimaryContainer;
                    _bgs[i].SetBorder(1.5f, MaterialTokens.PrimarySubtleRing);
                    _labels[i].color = MaterialTokens.OnPrimaryContainer;
                    _labels[i].fontWeight = FontWeight.Heavy;
                    _labels[i].text = name;
                }
                else
                {
                    _bgs[i].color = MaterialTokens.SurfaceContainer;
                    _bgs[i].SetBorder(0f, Color.clear);
                    _labels[i].color = MaterialTokens.OnSurfaceMuted;
                    _labels[i].fontWeight = FontWeight.SemiBold;
                    _labels[i].text = string.IsNullOrEmpty(step.Req) ? name : $"{name} {step.Req}";
                }
            }
        }
    }
}
