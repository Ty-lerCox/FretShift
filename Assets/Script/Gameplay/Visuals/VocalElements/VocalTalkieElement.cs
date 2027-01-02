using System;
using UnityEngine;
using YARG.Core.Chart;
using YARG.Helpers.Extensions;

namespace YARG.Gameplay.Visuals
{
    public class VocalTalkieElement : VocalElement
    {
        private const float ALPHA_VALUE = 0.20f;
        private const float HIT_ALPHA_BASE = 0.46f;
        private const float HIT_ALPHA_PULSE = 0.14f;

        public VocalNote NoteRef { get; set; }
        public bool IsCurrentlyHitHighlighted { get; private set; }

        public override double ElementTime => NoteRef.Time;

        protected override float RemovePointOffset => VocalTrack.GetPosForTime(NoteRef.TotalTimeLength);

        [SerializeField]
        private MeshRenderer _oneLaneTalkie;
        [SerializeField]
        private MeshRenderer _twoLaneTalkie;
        [SerializeField]
        private MeshRenderer _threeLaneTalkie;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private bool _wasHitHighlighted;

        protected override void InitializeElement()
        {
            // Get the right talkie mesh
            int lanes = GameManager.VocalTrack.LyricLaneCount;
            var mesh = GetLaneMesh(lanes);

            // Hide all of the other meshes
            _oneLaneTalkie.gameObject.SetActive(lanes == 1);
            _twoLaneTalkie.gameObject.SetActive(lanes == 2);
            _threeLaneTalkie.gameObject.SetActive(lanes == 3);

            IsCurrentlyHitHighlighted = false;
            _wasHitHighlighted = false;

            // Set the color
            RefreshColor();

            // Update the size of the talkie
            var transform = mesh.transform;
            float length = VocalTrack.GetPosForTime(NoteRef.TotalTimeEnd) - VocalTrack.GetPosForTime(NoteRef.Time);
            transform.localScale = transform.localScale.WithX(length);
            transform.localPosition = transform.localPosition.WithX(length / 2f);

            // Prevent Z-fighting (Y acts as the "Z" coordinate here)
            // All values must be under 0.1 (minimum forward offset for vocal pipes)
            float yPos = NoteRef.HarmonyPart switch
            {
                2 => 0f,
                1 => 0.025f,
                0 => 0.05f,
                _ => 0f,
            } + 100f;
            transform.position = transform.position.WithY(yPos);
        }

        /// <summary>
        /// Re-applies the part color to the active talkie mesh. Called on spawn and when the
        /// practice guide pitch part changes, so talkies already on screen re-tint.
        /// </summary>
        public void RefreshColor()
        {
            var mesh = GetLaneMesh(GameManager.VocalTrack.LyricLaneCount);
            var color = VocalTrack.GetPartColor(NoteRef.HarmonyPart);

            // Multiply (not overwrite) the talkie's base alpha so the unselected-part
            // transparency from VocalTrack.GetPartColor composes with it.
            mesh.material.SetColor(BaseColorId, color.WithAlpha(color.a * ALPHA_VALUE));
        }

        private MeshRenderer GetLaneMesh(int lanes)
        {
            return lanes switch
            {
                1 => _oneLaneTalkie,
                2 => _twoLaneTalkie,
                3 => _threeLaneTalkie,
                _ => throw new Exception("Unreachable.")
            };
        }

        protected override void UpdateElement()
        {
            if (NoteRef == null || GameManager == null || GameManager.VocalTrack == null)
            {
                return;
            }

            double t = GameManager.VisualTime;
            bool inActiveSpan = t >= NoteRef.Time - 0.04 && t <= NoteRef.TotalTimeEnd + 0.04;
            bool hittingTalkie = inActiveSpan && GameManager.VocalTrack.IsTalkiePartActivelyHit(NoteRef.HarmonyPart);
            IsCurrentlyHitHighlighted = hittingTalkie;

            if (hittingTalkie)
            {
                var mesh = GetLaneMesh(GameManager.VocalTrack.LyricLaneCount);
                var basePartColor = VocalTrack.GetPartColor(NoteRef.HarmonyPart);
                float shimmer = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 26f);
                Color litColor = Color.Lerp(basePartColor, Color.white, 0.35f + (0.20f * shimmer));
                float alpha = basePartColor.a * (HIT_ALPHA_BASE + (HIT_ALPHA_PULSE * shimmer));
                mesh.material.SetColor(BaseColorId, litColor.WithAlpha(Mathf.Clamp01(alpha)));
                _wasHitHighlighted = true;
            }
            else if (_wasHitHighlighted)
            {
                _wasHitHighlighted = false;
                RefreshColor();
            }
        }

        protected override void HideElement()
        {
            IsCurrentlyHitHighlighted = false;
            _wasHitHighlighted = false;
        }
    }
}
