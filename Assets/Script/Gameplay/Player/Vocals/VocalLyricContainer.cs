using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using YARG.Core.Chart;
using YARG.Gameplay.Visuals;
using YARG.Settings;
using static YARG.Gameplay.Player.VocalTrack;

namespace YARG.Gameplay.Player
{
    public class VocalLyricContainer : MonoBehaviour
    {
        public enum LyricSpawnResult
        {
            Spawned,
            Suppressed,
            PoolUnavailable
        }

        public const float LYRIC_SPACING            = 0.34f;
        public const float SMALL_GAP_PHRASE_SPACING = 0.58f;
        public const float NO_GAP_PHRASE_SPACING    = 0.14f;

        public const float BOTTOM_LANE_Z      = -0.740f;
        public const float MIDDLE_LANE_Z      = 0.675f;
        public const float TOP_TWO_LANE_Z     = 0.900f;
        public const float TOP_THREE_LANE_Z   = 0.900f;

        [Header("Index 0 should be bottom, 2 should be top.")]
        [SerializeField]
        private Pool[] _scrollingPools;

        [Header("Index 0 should be bottom, 2 should be top.")]
        [SerializeField]
        private Pool[] _staticPools;

        private readonly double[] _lastLyricEdgeTime =
        {
            double.NegativeInfinity, double.NegativeInfinity, double.NegativeInfinity
        };

        public float TrackSpeed { get; set; }
        public int IsolatedHarmonyPart { get; set; } = -1;

        private string _lastSecondHarmonyLyric;
        private TextMeshPro[] _scrollingWidthTesters;
        private TextMeshPro[] _staticWidthTesters;
        private Material _highContrastFadeMaterial;

        public Material GetHighContrastFadeMaterial()
        {
            if (_highContrastFadeMaterial != null)
            {
                return _highContrastFadeMaterial;
            }

            if (_scrollingPools != null && _scrollingPools.Length > 0 && _scrollingPools[0]?.Prefab != null)
            {
                var prefabTmp = _scrollingPools[0].Prefab.GetComponentInChildren<TextMeshPro>(true);
                if (prefabTmp != null && prefabTmp.fontSharedMaterial != null)
                {
                    _highContrastFadeMaterial = new Material(prefabTmp.fontSharedMaterial)
                    {
                        name = "VocalFade_Row13BoldContrast"
                    };
                    if (_highContrastFadeMaterial.HasProperty("_OutlineWidth"))
                    {
                        _highContrastFadeMaterial.SetFloat("_OutlineWidth", 0.135f);
                    }
                    if (_highContrastFadeMaterial.HasProperty("_OutlineColor"))
                    {
                        _highContrastFadeMaterial.SetColor("_OutlineColor", new Color(0.02f, 0.025f, 0.045f, 0.96f));
                    }
                    if (_highContrastFadeMaterial.HasProperty("_FaceDilate"))
                    {
                        _highContrastFadeMaterial.SetFloat("_FaceDilate", 0.06f);
                    }
                }
            }

            return _highContrastFadeMaterial;
        }

        public void ConfigureLanePositions(int lyricLaneCount)
        {
            float topZ = lyricLaneCount >= 3 ? TOP_THREE_LANE_Z : TOP_TWO_LANE_Z;
            if (_scrollingPools != null && _scrollingPools.Length >= 3)
            {
                _scrollingPools[0].transform.localPosition = _scrollingPools[0].transform.localPosition.WithZ(BOTTOM_LANE_Z);
                _scrollingPools[1].transform.localPosition = _scrollingPools[1].transform.localPosition.WithZ(MIDDLE_LANE_Z);
                _scrollingPools[2].transform.localPosition = _scrollingPools[2].transform.localPosition.WithZ(topZ);
            }

            if (_staticPools != null && _staticPools.Length >= 3)
            {
                _staticPools[0].transform.localPosition = _staticPools[0].transform.localPosition.WithZ(BOTTOM_LANE_Z);
                _staticPools[1].transform.localPosition = _staticPools[1].transform.localPosition.WithZ(MIDDLE_LANE_Z);
                _staticPools[2].transform.localPosition = _staticPools[2].transform.localPosition.WithZ(topZ);
            }
        }

        /// <summary>
        /// Maps a vocal/harmony part index onto canonical RB3 / RB4 / YARG physical highway lyric rails:
        /// - Solo / Unison (<c>totalHarms &lt;= 1</c>): single bottom lyric rail (<c>0</c>).
        /// - Dual-Edge Harmonies (<c>2</c> lanes): Lead / <c>HARM1</c> ALWAYS on bottom rail (<c>0</c>, Teal),
        ///   Harmony / <c>HARM2</c> (+ merged <c>HARM3</c>) on top rail (<c>2</c>, Warm Gold).
        /// - 3-Lane Harmonies (<c>3</c> lanes): Lead / <c>HARM1</c> on bottom rail (<c>0</c>),
        ///   <c>HARM2</c> on top rail (<c>2</c>), <c>HARM3</c> in middle rail (<c>1</c>).
        /// </summary>
        public static int GetLaneIndex(int totalHarms, int harmIndex)
        {
            if (totalHarms <= 1)
            {
                return 0;
            }

            var combineHarmonyLyrics = !SettingsManager.Settings.UseThreeLaneLyricsInHarmony.Value;
            if (combineHarmonyLyrics || totalHarms == 2)
            {
                return harmIndex switch
                {
                    0 => 0,
                    1 => 2,
                    2 => 2,
                    _ => throw new InvalidOperationException("Unexpected lyric lane count")
                };
            }

            return harmIndex switch
            {
                0 => 0,
                1 => 2,
                2 => 1,
                _ => throw new InvalidOperationException("Unexpected lyric lane count")
            };
        }

        public void PrewarmScrollingPool(int laneIndex, int targetTotalCount)
        {
            _scrollingPools[laneIndex].PrewarmTo(targetTotalCount);
        }

        public void PrewarmStaticPool(int laneIndex, int targetTotalCount)
        {
            _staticPools[laneIndex].PrewarmTo(targetTotalCount);
        }

        private bool ShouldAllowHarmonyHiding(int harmIndex)
        {
            if (IsolatedHarmonyPart >= 0 && IsolatedHarmonyPart == harmIndex)
            {
                // When isolating Harmony 2 or Harmony 3 in Practice Mode, never hide $-flagged unison syllables!
                return false;
            }

            var combineHarmonyLyrics = !SettingsManager.Settings.UseThreeLaneLyricsInHarmony.Value;
            return harmIndex != 0 && combineHarmonyLyrics;
        }

        public VocalScrollingLyricSyllableElement.PreparedLyric PrepareScrollingLyric(
            LyricEvent lyric, int totalHarms, int harmIndex)
        {
            bool allowHiding = ShouldAllowHarmonyHiding(harmIndex);
            string displayText = lyric.HarmonyHidden && allowHiding ? string.Empty : lyric.Text;
            bool multiLaneHarmony = totalHarms >= 2;

            float width = 0f;
            if (!string.IsNullOrEmpty(displayText))
            {
                var tester = GetScrollingWidthTester(GetLaneIndex(totalHarms, harmIndex), multiLaneHarmony);
                tester.fontStyle = FontStyles.Bold | (lyric.NonPitched ? FontStyles.Italic : FontStyles.Normal);
                tester.text = displayText;
                width = tester.GetPreferredValues().x;
            }

            return new VocalScrollingLyricSyllableElement.PreparedLyric(lyric, allowHiding, width);
        }

        public VocalStaticLyricPhraseElement.PreparedPhrase PrepareStaticLyricPhrase(
            VocalsPhrase phrase, List<VocalsPhrase> scoringPhrases, int totalHarms, int harmIndex)
        {
            bool allowHiding = ShouldAllowHarmonyHiding(harmIndex);
            var preparedPhrase = new VocalStaticLyricPhraseElement.PreparedPhrase(
                phrase, scoringPhrases, allowHiding, 0f);

            var tester = GetStaticWidthTester(GetLaneIndex(totalHarms, harmIndex));
            tester.fontStyle = FontStyles.Bold;
            tester.text = preparedPhrase.FutureText;
            var width = tester.GetPreferredValues().x;

            return preparedPhrase.WithWidth(width);
        }

        public LyricSpawnResult TrySpawnScrollingLyric(VocalScrollingLyricSyllableElement.PreparedLyric preparedLyric,
            bool isStarpower, int totalHarms, int harmIndex)
        {
            if (IsolatedHarmonyPart >= 0 && harmIndex != IsolatedHarmonyPart)
            {
                return LyricSpawnResult.Suppressed;
            }

            var combineHarmonyLyrics = !SettingsManager.Settings.UseThreeLaneLyricsInHarmony.Value;
            var lyric = preparedLyric.Lyric;
            int laneIndex = GetLaneIndex(totalHarms, harmIndex);
            bool multiLaneHarmony = totalHarms >= 2;

            // When combining lyrics (and not isolating HARM3 alone), suppress duplicate HARM3 lyrics matching HARM2
            if (combineHarmonyLyrics && IsolatedHarmonyPart != 2 && harmIndex == 2 && _lastSecondHarmonyLyric == lyric.Text)
            {
                _lastSecondHarmonyLyric = null;
                return LyricSpawnResult.Suppressed;
            }

            if (preparedLyric.IsHidden)
            {
                _lastLyricEdgeTime[laneIndex] = Math.Max(lyric.Time, _lastLyricEdgeTime[laneIndex]) +
                    LYRIC_SPACING / TrackSpeed;

                if (combineHarmonyLyrics && harmIndex == 1)
                {
                    _lastSecondHarmonyLyric = lyric.Text;
                }

                return LyricSpawnResult.Suppressed;
            }

            // Skip this frame if the pool is full
            if (!_scrollingPools[laneIndex].CanSpawnAmount(1))
            {
                return LyricSpawnResult.PoolUnavailable;
            }

            // Spawn the vocal lyric
            bool allowHiding = ShouldAllowHarmonyHiding(harmIndex);
            var obj = (VocalScrollingLyricSyllableElement) _scrollingPools[laneIndex].TakeWithoutEnabling();
            obj.Initialize(
                preparedLyric,
                _lastLyricEdgeTime[laneIndex],
                isStarpower,
                harmIndex,
                allowHiding,
                multiLaneHarmony,
                GetHighContrastFadeMaterial());
            obj.EnableFromPool();

            // Set the edge time
            _lastLyricEdgeTime[laneIndex] = obj.ElementTime + (preparedLyric.Width + LYRIC_SPACING) / TrackSpeed;

            // When combining lyrics, prevent duplicates on HARM3
            if (combineHarmonyLyrics && harmIndex == 1)
            {
                _lastSecondHarmonyLyric = lyric.Text;
            }

            return LyricSpawnResult.Spawned;
        }

        #nullable enable
        public VocalStaticLyricPhraseElement? TrySpawnStaticLyricPhrase(
            VocalStaticLyricPhraseElement.PreparedPhrase preparedPhrase, int totalHarms, int harmIndex, float x)
        {
            if (IsolatedHarmonyPart >= 0 && harmIndex != IsolatedHarmonyPart)
            {
                return null;
            }

            int laneIndex = GetLaneIndex(totalHarms, harmIndex);

            // Skip this frame if the pool is full
            if (!_staticPools[laneIndex].CanSpawnAmount(1))
            {
                return null;
            }

            // Spawn the vocal lyric
            var obj = (VocalStaticLyricPhraseElement) _staticPools[laneIndex].TakeWithoutEnabling();
            obj.Initialize(preparedPhrase, x, harmIndex, GetHighContrastFadeMaterial());
            obj.EnableFromPool();

            return obj;
        }
        #nullable disable

        public int CountActiveLyricsForPart(int harmonyIndex)
        {
            int count = 0;
            if (_scrollingPools != null)
            {
                foreach (var pool in _scrollingPools)
                {
                    if (pool == null) continue;
                    foreach (var item in pool.AllSpawned)
                    {
                        if (item is VocalScrollingLyricSyllableElement el &&
                            el.gameObject.activeInHierarchy &&
                            el.HarmonyIndex == harmonyIndex)
                        {
                            count++;
                        }
                    }
                }
            }

            if (_staticPools != null)
            {
                foreach (var pool in _staticPools)
                {
                    if (pool == null) continue;
                    foreach (var item in pool.AllSpawned)
                    {
                        if (item is VocalStaticLyricPhraseElement st &&
                            st.gameObject.activeInHierarchy &&
                            st.HarmonyIndex == harmonyIndex)
                        {
                            count++;
                        }
                    }
                }
            }

            return count;
        }

        public int CountActiveLyricsInLane(int laneIndex)
        {
            int count = 0;
            if (_scrollingPools != null && laneIndex >= 0 && laneIndex < _scrollingPools.Length && _scrollingPools[laneIndex] != null)
            {
                foreach (var item in _scrollingPools[laneIndex].AllSpawned)
                {
                    if (item is VocalScrollingLyricSyllableElement el && el.gameObject.activeInHierarchy)
                    {
                        count++;
                    }
                }
            }

            if (_staticPools != null && laneIndex >= 0 && laneIndex < _staticPools.Length && _staticPools[laneIndex] != null)
            {
                foreach (var item in _staticPools[laneIndex].AllSpawned)
                {
                    if (item is VocalStaticLyricPhraseElement st && st.gameObject.activeInHierarchy)
                    {
                        count++;
                    }
                }
            }

            return count;
        }

        public void CollectActiveLyricWorldBounds(int harmonyIndex, List<Bounds> output)
        {
            if (output == null)
            {
                return;
            }

            if (_scrollingPools != null)
            {
                foreach (var pool in _scrollingPools)
                {
                    if (pool == null) continue;
                    foreach (var item in pool.AllSpawned)
                    {
                        if (item is VocalScrollingLyricSyllableElement el &&
                            el.gameObject.activeInHierarchy &&
                            el.HarmonyIndex == harmonyIndex &&
                            el.TryGetRenderedGlyphWorldBounds(out var wb))
                        {
                            output.Add(wb);
                        }
                    }
                }
            }

            if (_staticPools != null)
            {
                foreach (var pool in _staticPools)
                {
                    if (pool == null) continue;
                    foreach (var item in pool.AllSpawned)
                    {
                        if (item is VocalStaticLyricPhraseElement st &&
                            st.gameObject.activeInHierarchy &&
                            st.HarmonyIndex == harmonyIndex &&
                            st.TryGetRenderedGlyphWorldBounds(out var wb))
                        {
                            output.Add(wb);
                        }
                    }
                }
            }
        }

        public void ResetVisuals()
        {
            _lastLyricEdgeTime[0] = double.NegativeInfinity;
            _lastLyricEdgeTime[1] = double.NegativeInfinity;
            _lastLyricEdgeTime[2] = double.NegativeInfinity;
            _lastSecondHarmonyLyric = null;

            foreach (var pool in _scrollingPools)
            {
                pool.ReturnAllObjects();
            }

            foreach (var pool in _staticPools)
            {
                pool.ReturnAllObjects();
            }
        }

        private void OnDestroy()
        {
            if (_highContrastFadeMaterial != null)
            {
                Destroy(_highContrastFadeMaterial);
                _highContrastFadeMaterial = null;
            }
        }

        private TextMeshPro GetScrollingWidthTester(int laneIndex, bool multiLaneHarmony)
        {
            _scrollingWidthTesters ??= new TextMeshPro[_scrollingPools.Length];
            var tester = _scrollingWidthTesters[laneIndex] ??=
                CreateWidthTester(_scrollingPools[laneIndex].Prefab, $"Scrolling Lyric Width Tester {laneIndex}");
            VocalScrollingLyricSyllableElement.ConfigureScrollingTypography(tester, multiLaneHarmony, GetHighContrastFadeMaterial());
            return tester;
        }

        private TextMeshPro GetStaticWidthTester(int laneIndex)
        {
            _staticWidthTesters ??= new TextMeshPro[_staticPools.Length];
            var tester = _staticWidthTesters[laneIndex] ??=
                CreateWidthTester(_staticPools[laneIndex].Prefab, $"Static Lyric Width Tester {laneIndex}");
            VocalStaticLyricPhraseElement.ConfigureStaticTypography(tester, GetHighContrastFadeMaterial());
            return tester;
        }

        private TextMeshPro CreateWidthTester(GameObject prefab, string name)
        {
            var instance = Instantiate(prefab, transform);
            instance.name = name;
            instance.SetActive(false);

            return instance.GetComponentInChildren<TextMeshPro>(true);
        }
    }
}
