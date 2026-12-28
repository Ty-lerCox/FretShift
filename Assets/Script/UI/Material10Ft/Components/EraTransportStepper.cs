#nullable enable
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace YARG.UI.Material10Ft
{
    /// <summary>
    /// Reusable 4-Era Transport Progression Ladder (Era 1 Garage -> Era 2 Tour Van -> Era 3 Bus -> Era 4 Jet).
    /// Binds active era in-place with Done (emerald), Current (solid cyan), and Locked (quiet well) states.
    /// </summary>
    public sealed class EraTransportStepper : UiComponent<int>
    {
        private readonly Image[] _bgs = new Image[4];
        private readonly Image[] _checkIcons = new Image[4];
        private readonly TextMeshProUGUI[] _labels = new TextMeshProUGUI[4];

        private static readonly (int Era, string Name, string Req)[] Steps =
        {
            (1, "Era 1 · Garage", ""),
            (2, "Era 2 · Tour Van", ""),
            (3, "Era 3 · Bus", "(2.5K)"),
            (4, "Era 4 · Jet", "(10K)"),
        };

        protected override void OnMount(RectTransform root)
        {
            MaterialLayout.SetLayout(root, height: 42f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(root, spacing: 10f, align: TextAnchor.MiddleCenter, expandWidth: true, expandHeight: true);

            for (int i = 0; i < Steps.Length; i++)
            {
                var cell = MaterialLayout.CreatePanel(root, $"EraStep_{i + 1}", MaterialTokens.BgWell, radius: 11);
                MaterialLayout.SetLayout(cell, flexW: 1f, flexH: 1f);
                MaterialLayout.AddHLayout(cell, spacing: 6f, padding: new RectOffset(8, 8, 0, 0), align: TextAnchor.MiddleCenter);

                var ck = MaterialLayout.CreateChild(cell, "CheckIcon");
                MaterialLayout.SetLayout(ck, width: 14f, height: 14f, flexW: 0f, flexH: 0f);
                var ckImg = ck.gameObject.AddComponent<Image>();
                ckImg.sprite = MaterialTokens.GetCheckmarkSprite();
                ckImg.color = MaterialTokens.EmeraldBright;
                ckImg.raycastTarget = false;
                ck.gameObject.SetActive(false);

                var lbl = MaterialLayout.CreateText(cell, string.Empty, 13.5f, MaterialTokens.TextMuted, FontWeight.Bold, TextAlignmentOptions.Center, allowOverflow: true);
                MaterialLayout.SetLayout(lbl, height: 22f, flexW: 0f, flexH: 0f);

                _bgs[i] = cell.GetComponent<Image>();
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
                    _bgs[i].color = MaterialTokens.WithAlpha(MaterialTokens.Emerald, 0.14f);
                    _labels[i].color = MaterialTokens.EmeraldBright;
                    _labels[i].fontWeight = FontWeight.Bold;
                    _labels[i].text = name;
                }
                else if (current)
                {
                    _bgs[i].color = MaterialTokens.Cyan;
                    _labels[i].color = MaterialTokens.CyanDarkText;
                    _labels[i].fontWeight = FontWeight.Heavy;
                    _labels[i].text = name;
                }
                else
                {
                    _bgs[i].color = MaterialTokens.BgWell;
                    _labels[i].color = MaterialTokens.TextMuted;
                    _labels[i].fontWeight = FontWeight.SemiBold;
                    _labels[i].text = string.IsNullOrEmpty(step.Req) ? name : $"{name} {step.Req}";
                }
            }
        }
    }
}
