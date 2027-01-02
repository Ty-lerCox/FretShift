using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using YARG.Core.Chart;
using YARG.Gameplay.HUD;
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

        public const float BOTTOM_LANE_Z      = -0.905f;
        public const float MIDDLE_LANE_Z      = 0.768f;
        public const float TOP_TWO_LANE_Z     = 1.060f;
        public const float TOP_THREE_LANE_Z   = 1.065f;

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

        private HashSet<LyricEvent> _suppressedCombinedHarm3Lyrics = new();
        private HashSet<(int PartIndex, uint Tick)> _syntheticIsolationLyricKeys = new();
        private TextMeshPro[] _scrollingWidthTesters;
        private TextMeshPro[] _staticWidthTesters;
        private Material _highContrastFadeMaterial;

        public void SetSyntheticIsolationLyricKeys(HashSet<(int PartIndex, uint Tick)> keys)
        {
            _syntheticIsolationLyricKeys = keys ?? new HashSet<(int PartIndex, uint Tick)>();
        }

        public void RebuildSuppressedHarm3Set(IReadOnlyList<VocalsPart> parts)
        {
            if (parts != null && parts.Count >= 3)
            {
                _suppressedCombinedHarm3Lyrics = GameplayOvershellRules.BuildSuppressedCombinedHarm3Lyrics(parts[1], parts[2]);
            }
            else
            {
                _suppressedCombinedHarm3Lyrics.Clear();
            }
        }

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
        /// Maps a vocal/harmony part index onto canonical RB3 / RB4 physical highway lyric rails:
        /// - Solo / Unison (<c>totalHarms &lt;= 1</c>): single bottom lyric rail (<c>0</c>).
        /// - Dual-Edge Harmonies (<c>2</c> lanes): Lead / <c>HARM1</c> on bottom rail (<c>0</c>, Teal),
        ///   Harmony / <c>HARM2</c> (+ merged <c>HARM3</c>) on top rail (<c>2</c>, Orange).
        /// - 3-Lane Harmonies (<c>3</c> lanes / View All Tracks): Lead / <c>HARM1</c> on bottom rail (<c>0</c>, Teal),
        ///   <c>HARM2</c> in middle rail (<c>1</c>, Orange), and <c>HARM3</c> on top rail (<c>2</c>, Gold),
        ///   matching the [H3 Top, H2 Middle, H1 Bottom] HUD bar stacking order 1:1.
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
                1 => 1,
                2 => 2,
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

        private bool IsSyntheticIsolationHidden(int harmIndex, LyricEvent lyric)
        {
            if (lyric == null || _syntheticIsolationLyricKeys.Count == 0)
            {
                return false;
            }

            if (!_syntheticIsolationLyricKeys.Contains((harmIndex, lyric.Tick)))
            {
                return false;
            }

            return !(IsolatedHarmonyPart >= 0 && IsolatedHarmonyPart == harmIndex);
        }

        private bool ShouldAllowHarmonyHiding(int harmIndex, LyricEvent lyric = null)
        {
            // Real chart-authored $-prefixed lyrics (HarmonyHidden) are always unhidden with '$' stripped;
            // only synthetic isolation backfill copies from Lead are hidden outside single-part isolation.
            return lyric != null && IsSyntheticIsolationHidden(harmIndex, lyric);
        }

        public VocalScrollingLyricSyllableElement.PreparedLyric PrepareScrollingLyric(
            LyricEvent lyric, int totalHarms, int harmIndex)
        {
            bool allowHiding = ShouldAllowHarmonyHiding(harmIndex, lyric);
            string displayText = lyric.HarmonyHidden && allowHiding ? string.Empty : lyric.Text;
            bool multiLaneHarmony = totalHarms >= 2;
            bool threeLaneHarmony = totalHarms >= 3 && SettingsManager.Settings.UseThreeLaneLyricsInHarmony.Value;

            float width = 0f;
            if (!string.IsNullOrEmpty(displayText))
            {
                var tester = GetScrollingWidthTester(GetLaneIndex(totalHarms, harmIndex), multiLaneHarmony, threeLaneHarmony);
                tester.fontStyle = FontStyles.Bold | (lyric.NonPitched ? FontStyles.Italic : FontStyles.Normal);
                tester.text = displayText;
                width = tester.GetPreferredValues().x;
            }

            return new VocalScrollingLyricSyllableElement.PreparedLyric(lyric, allowHiding, width);
        }

        public VocalStaticLyricPhraseElement.PreparedPhrase PrepareStaticLyricPhrase(
            VocalsPhrase phrase, List<VocalsPhrase> scoringPhrases, int totalHarms, int harmIndex)
        {
            bool allowHiding = phrase?.Lyrics != null && phrase.Lyrics.Count > 0 &&
                IsSyntheticIsolationHidden(harmIndex, phrase.Lyrics[0]);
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
            bool threeLaneHarmony = totalHarms >= 3 && !combineHarmonyLyrics;

            // When combining HARM2 + HARM3 onto the shared 2-lane top rail (and not isolating HARM3 alone),
            // suppress duplicate HARM3 lyrics where HARM2 plays the same note timing/duration and lyric text.
            if (combineHarmonyLyrics && IsolatedHarmonyPart != 2 && harmIndex == 2 &&
                _suppressedCombinedHarm3Lyrics.Contains(lyric))
            {
                return LyricSpawnResult.Suppressed;
            }

            if (preparedLyric.IsHidden)
            {
                return LyricSpawnResult.Suppressed;
            }

            // Skip this frame if the pool is full
            if (!_scrollingPools[laneIndex].CanSpawnAmount(1))
            {
                return LyricSpawnResult.PoolUnavailable;
            }

            // Spawn the vocal lyric
            bool allowHiding = ShouldAllowHarmonyHiding(harmIndex, lyric);
            var obj = (VocalScrollingLyricSyllableElement) _scrollingPools[laneIndex].TakeWithoutEnabling();
            obj.Initialize(
                preparedLyric,
                _lastLyricEdgeTime[laneIndex],
                isStarpower,
                harmIndex,
                allowHiding,
                multiLaneHarmony,
                GetHighContrastFadeMaterial(),
                threeLaneHarmony);
            obj.EnableFromPool();

            // Set the edge time
            _lastLyricEdgeTime[laneIndex] = obj.ElementTime + (preparedLyric.Width + LYRIC_SPACING) / TrackSpeed;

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

        private TextMeshPro GetScrollingWidthTester(int laneIndex, bool multiLaneHarmony, bool threeLaneHarmony = false)
        {
            _scrollingWidthTesters ??= new TextMeshPro[_scrollingPools.Length];
            var tester = _scrollingWidthTesters[laneIndex] ??=
                CreateWidthTester(_scrollingPools[laneIndex].Prefab, $"Scrolling Lyric Width Tester {laneIndex}");
            VocalScrollingLyricSyllableElement.ConfigureScrollingTypography(tester, multiLaneHarmony, GetHighContrastFadeMaterial(), threeLaneHarmony);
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
