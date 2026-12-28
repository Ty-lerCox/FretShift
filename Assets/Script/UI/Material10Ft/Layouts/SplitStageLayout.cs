#nullable enable
using UnityEngine;

namespace YARG.UI.Material10Ft
{
    public sealed class SplitStageLayoutOptions
    {
        public float LeftWidth = 470f;
        public float Gap = 32f;
        public RectOffset Padding = new(40, 40, 8, 20);
        public bool CenterLeftVertically = false;
        public bool MountStageCard = true;
        public RectOffset StagePadding = new(32, 32, 26, 26);
        public float StageSpacing = 18f;
        public int StageRadius = MaterialTokens.RadiusStage;
    }

    /// <summary>
    /// Signature "10-Foot Guitar Material" 2-column layout (1D Left Strum Spine + 65% Right Live Stage),
    /// shared across 9 of the 12 approved Stitch screens (01b, 02b, 03b, 04, 05, 07, 08, 10, 11).
    /// </summary>
    public sealed class SplitStageLayout : UiComponent
    {
        private readonly SplitStageLayoutOptions _options;

        public RectTransform LeftSlot { get; private set; } = null!;
        public RectTransform RightSlot { get; private set; } = null!;
        public StageSurfaceCard? StageCard { get; private set; }

        public SplitStageLayout(SplitStageLayoutOptions? options = null)
        {
            _options = options ?? new SplitStageLayoutOptions();
        }

        protected override void OnMount(RectTransform root)
        {
            MaterialLayout.SetLayout(root, flexW: 1f, flexH: 1f, minH: 0f);
            MaterialLayout.AddHLayout(
                root,
                spacing: _options.Gap,
                padding: _options.Padding,
                align: TextAnchor.UpperLeft,
                expandWidth: false,
                expandHeight: true);

            // Left 1D Strum Spine Slot
            LeftSlot = MaterialLayout.CreateChild(root, "LeftSpineSlot");
            MaterialLayout.SetLayout(LeftSlot, width: _options.LeftWidth, flexW: 0f, flexH: 1f, minH: 0f);
            MaterialLayout.AddVLayout(
                LeftSlot,
                spacing: 0f,
                padding: null,
                align: _options.CenterLeftVertically ? TextAnchor.MiddleLeft : TextAnchor.UpperLeft,
                expandWidth: true,
                expandHeight: !_options.CenterLeftVertically);

            // Right 65% Live Context / Showroom Stage Slot
            RightSlot = MaterialLayout.CreateChild(root, "RightStageSlot");
            MaterialLayout.SetLayout(RightSlot, flexW: 1f, flexH: 1f, minW: 420f, minH: 0f);
            MaterialLayout.AddVLayout(
                RightSlot,
                spacing: 0f,
                padding: null,
                align: TextAnchor.UpperLeft,
                expandWidth: true,
                expandHeight: true);

            if (_options.MountStageCard)
            {
                StageCard = new StageSurfaceCard(
                    fillColor: MaterialTokens.BgTonal,
                    radius: _options.StageRadius,
                    padding: _options.StagePadding,
                    spacing: _options.StageSpacing);
                StageCard.Mount(RightSlot);
                MaterialLayout.SetLayout(StageCard.Root, flexW: 1f, flexH: 1f, minH: 0f);
            }
        }
    }
}
