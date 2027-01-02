using System;
using TMPro;
using UnityEngine;
using YARG.Core.Chart;
using YARG.UI.Material10Ft;

namespace YARG.Gameplay.Visuals
{
    public class VocalScrollingLyricSyllableElement : VocalElement
    {
        public const float SOLO_FONT_SIZE = 3.40f;
        public const float HARMONY_FONT_SIZE = 3.18f;
        public const float THREE_LANE_FONT_SIZE = 2.92f;

        public sealed class PreparedLyric
        {
            public readonly LyricEvent Lyric;
            public readonly string DisplayText;
            public readonly FontStyles FontStyle;
            public readonly float Width;
            public readonly bool IsHidden;

            public PreparedLyric(LyricEvent lyric, bool allowHiding, float width)
            {
                Lyric = lyric;
                DisplayText = lyric.HarmonyHidden && allowHiding ? string.Empty : lyric.Text;
                FontStyle = FontStyles.Bold | (lyric.NonPitched ? FontStyles.Italic : FontStyles.Normal);
                IsHidden = string.IsNullOrEmpty(DisplayText);
                Width = IsHidden ? 0f : width;
            }
        }

        private static readonly Color UpcomingAlabaster = new(0.965f, 0.953f, 0.925f, 1f); // #F6F3EC
        private static readonly Color StarPowerUpcoming = new(1.000f, 0.886f, 0.478f, 1f); // #FFE27A
        private static readonly Color NeutralPast       = new(0.431f, 0.451f, 0.502f, 0.92f);

        private LyricEvent _lyricRef;
        private PreparedLyric _preparedLyric;

        private double _minimumTime;
        private bool _isStarpower;

        private int _harmonyIndex;
        private bool _allowHiding;
        private bool _isMultiLaneHarmony;
        private bool _typographyApplied;

        public int HarmonyIndex => _harmonyIndex;
        public override double ElementTime => Math.Max(_lyricRef.Time, _minimumTime);

        [SerializeField]
        private TextMeshPro _lyricText;

        public float Width => _preparedLyric.Width;

        public static void ConfigureScrollingTypography(TextMeshPro tmp, bool multiLaneHarmony, Material sharedFadeMat = null, bool threeLaneHarmony = false)
        {
            if (tmp == null)
            {
                return;
            }

            tmp.fontSize = threeLaneHarmony
                ? THREE_LANE_FONT_SIZE
                : (multiLaneHarmony ? HARMONY_FONT_SIZE : SOLO_FONT_SIZE);
            tmp.fontStyle |= FontStyles.Bold;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.overflowMode = TextOverflowModes.Overflow;
            if (tmp.rectTransform != null)
            {
                tmp.rectTransform.sizeDelta = new Vector2(20f, 1.40f);
            }

            if (sharedFadeMat != null)
            {
                tmp.fontSharedMaterial = sharedFadeMat;
            }
        }

        public void Initialize(PreparedLyric preparedLyric, double minTime,
            bool isStarpower, int harmonyIndex, bool allowHiding, bool multiLaneHarmony = false, Material sharedFadeMat = null, bool threeLaneHarmony = false)
        {
            _preparedLyric = preparedLyric;
            _lyricRef = preparedLyric.Lyric;

            _minimumTime = minTime;
            _isStarpower = isStarpower;

            _harmonyIndex = harmonyIndex;
            _allowHiding = allowHiding;
            _isMultiLaneHarmony = multiLaneHarmony;

            if (!_typographyApplied || _lyricText != null)
            {
                ConfigureScrollingTypography(_lyricText, multiLaneHarmony, sharedFadeMat, threeLaneHarmony);
                _typographyApplied = true;
            }
        }

        protected override void InitializeElement()
        {
            if (VocalTrack != null && VocalTrack.IsHarmonyPartLyricsHidden(_harmonyIndex))
            {
                ParentPool.Return(this);
                return;
            }

            _lyricText.text = _preparedLyric.DisplayText;
            _lyricText.fontStyle = _preparedLyric.FontStyle;

            // Disable automatically if the text is just nothing
            if (string.IsNullOrEmpty(_lyricText.text))
            {
                ParentPool.Return(this);
            }
        }

        protected override void UpdateElement()
        {
            if (VocalTrack != null && VocalTrack.IsHarmonyPartLyricsHidden(_harmonyIndex))
            {
                ParentPool.Return(this);
                return;
            }

            Color accent = MaterialTokens.GetHarmonyPartAccent(_harmonyIndex);
            if (GameManager.VisualTime < _lyricRef.Time)
            {
                if (_isStarpower)
                {
                    _lyricText.color = StarPowerUpcoming;
                }
                else
                {
                    // Lead (Bottom rail) reads in crisp Warm Alabaster; Harmony (Top rail) gets a subtle warm gold tint
                    _lyricText.color = _harmonyIndex > 0
                        ? Color.Lerp(accent, UpcomingAlabaster, 0.52f)
                        : UpcomingAlabaster;
                }
            }
            else if (GameManager.VisualTime <= _lyricRef.TimeEnd)
            {
                _lyricText.color = Color.Lerp(accent, Color.white, 0.18f);
            }
            else
            {
                _lyricText.color = _isMultiLaneHarmony
                    ? Color.Lerp(NeutralPast, accent, 0.42f)
                    : NeutralPast;
            }
        }

        public bool TryGetRenderedGlyphWorldBounds(out Bounds worldBounds)
        {
            worldBounds = default;
            if (_lyricText == null || string.IsNullOrWhiteSpace(_lyricText.text))
            {
                return false;
            }

            _lyricText.ForceMeshUpdate();
            if (_lyricText.textInfo == null || _lyricText.textInfo.characterCount == 0)
            {
                return false;
            }

            Bounds tb = _lyricText.textBounds;
            if (tb.size.sqrMagnitude <= 0.00001f)
            {
                return false;
            }

            Transform t = _lyricText.transform;
            Vector3 c0 = t.TransformPoint(new Vector3(tb.min.x, tb.min.y, 0f));
            Vector3 c1 = t.TransformPoint(new Vector3(tb.max.x, tb.min.y, 0f));
            Vector3 c2 = t.TransformPoint(new Vector3(tb.min.x, tb.max.y, 0f));
            Vector3 c3 = t.TransformPoint(new Vector3(tb.max.x, tb.max.y, 0f));

            worldBounds = new Bounds(c0, Vector3.zero);
            worldBounds.Encapsulate(c1);
            worldBounds.Encapsulate(c2);
            worldBounds.Encapsulate(c3);
            return true;
        }

        protected override void HideElement()
        {
        }
    }
}
