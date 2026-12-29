#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using YARG.Core;

namespace YARG.Accounts
{
    /// <summary>
    /// Pure C# achievement catalog loader and rule evaluator. Evaluates both single-run
    /// performances and cumulative account stats, and computes live progress bars for UI display.
    /// </summary>
    public sealed class AchievementEngine
    {
        private readonly List<AchievementDefinition> _definitions;
        private readonly Dictionary<string, AccountBadgeInfo> _badgesById;

        public IReadOnlyList<AchievementDefinition> Definitions => _definitions;

        public AchievementEngine(IEnumerable<AchievementDefinition> definitions)
        {
            _definitions = definitions.Where(d => !string.IsNullOrWhiteSpace(d.Id)).ToList();
            _badgesById = BuildBadgeLookup(_definitions);
        }

        public AccountBadgeInfo? GetBadgeInfo(string? badgeId)
        {
            if (badgeId == null || string.IsNullOrWhiteSpace(badgeId))
            {
                return null;
            }

            return _badgesById.TryGetValue(badgeId.Trim(), out var info) ? info : null;
        }

        public IReadOnlyList<AccountBadgeInfo> GetAllBadges()
        {
            return _badgesById.Values
                .OrderBy(b => b.Name, StringComparer.CurrentCultureIgnoreCase)
                .ToList();
        }

        public static string ResolveMasteryTrack(AchievementDefinition def)
        {
            if (def.MasteryTrack != null && !string.IsNullOrWhiteSpace(def.MasteryTrack))
            {
                return def.MasteryTrack.Trim();
            }

            if (def.InstrumentFilter != null && !string.IsNullOrWhiteSpace(def.InstrumentFilter))
            {
                return def.InstrumentFilter.ToLowerInvariant() switch
                {
                    "guitar"     => "Guitar",
                    "bass"       => "Bass",
                    "drums"      => "Drums",
                    "vocals"     => "Vocals",
                    "keys"       => "Keys",
                    "realguitar" => "RealGuitar",
                    _            => def.Category,
                };
            }

            return (def.Category ?? "General").ToLowerInvariant() switch
            {
                "real guitar"      => "RealGuitar",
                "band & co-op"     => "Band",
                "multi-instrument" => "MultiInstrument",
                "performance"      => "Performance",
                "milestones"       => "Milestones",
                "economy"          => "Economy",
                _                  => "General",
            };
        }

        public static string FormatTrackDisplayName(string trackId) => trackId switch
        {
            "Guitar"          => "Guitar Mastery",
            "Bass"            => "Bass Mastery",
            "Drums"           => "Drums Mastery",
            "Vocals"          => "Vocals Mastery",
            "Keys"            => "Keys Mastery",
            "RealGuitar"      => "Real Guitar Mastery",
            "Band"            => "Band & Co-op",
            "MultiInstrument" => "Multi-Instrument Meta",
            "Performance"     => "Performance & Streaks",
            "Milestones"      => "Career Milestones",
            "Economy"         => "Economy & Unlocks",
            _                 => trackId,
        };

        public List<AchievementTrackSummary> BuildTrackSummaries(IReadOnlyList<AchievementProgress> progress)
        {
            var trackOrder = new[]
            {
                "RealGuitar", "Guitar", "Bass", "Drums", "Vocals", "Keys",
                "Band", "MultiInstrument", "Performance", "Milestones", "Economy",
            };

            var grouped = progress
                .GroupBy(p => ResolveMasteryTrack(p.Definition), StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);

            var summaries = new List<AchievementTrackSummary>();
            var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var trackId in trackOrder)
            {
                if (grouped.TryGetValue(trackId, out var items))
                {
                    visited.Add(trackId);
                    summaries.Add(new AchievementTrackSummary
                    {
                        TrackId = trackId,
                        DisplayName = FormatTrackDisplayName(trackId),
                        UnlockedCount = items.Count(i => i.Unlocked),
                        TotalCount = items.Count,
                    });
                }
            }

            foreach (var kv in grouped)
            {
                if (!visited.Contains(kv.Key))
                {
                    summaries.Add(new AchievementTrackSummary
                    {
                        TrackId = kv.Key,
                        DisplayName = FormatTrackDisplayName(kv.Key),
                        UnlockedCount = kv.Value.Count(i => i.Unlocked),
                        TotalCount = kv.Value.Count,
                    });
                }
            }

            return summaries;
        }

        private static Dictionary<string, AccountBadgeInfo> BuildBadgeLookup(IEnumerable<AchievementDefinition> defs)
        {
            var map = new Dictionary<string, AccountBadgeInfo>(StringComparer.OrdinalIgnoreCase);
            foreach (var def in defs)
            {
                if (!string.Equals(def.RewardUnlockCategory, "Badge", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (def.RewardUnlockItemId == null || string.IsNullOrWhiteSpace(def.RewardUnlockItemId))
                {
                    continue;
                }

                string id = def.RewardUnlockItemId.Trim();
                string name = def.RewardUnlockName != null && !string.IsNullOrWhiteSpace(def.RewardUnlockName)
                    ? def.RewardUnlockName.Trim()
                    : def.Name;
                string tag = def.RewardBadgeTag != null && !string.IsNullOrWhiteSpace(def.RewardBadgeTag)
                    ? def.RewardBadgeTag.Trim()
                    : def.Name.ToUpperInvariant();
                string color = def.RewardBadgeColor != null && !string.IsNullOrWhiteSpace(def.RewardBadgeColor)
                    ? def.RewardBadgeColor.Trim()
                    : "#FACC15";

                map[id] = new AccountBadgeInfo
                {
                    Id = id,
                    Name = name,
                    Tag = tag,
                    ColorHex = color,
                    SourceAchievementId = def.Id,
                    Description = def.Description,
                    IconPath = !string.IsNullOrWhiteSpace(def.RewardBadgeIcon) ? def.RewardBadgeIcon!.Trim() : null,
                };
            }
            return map;
        }

        public static AchievementEngine LoadFromFileOrDefault(string? jsonPath)
        {
            if (!string.IsNullOrWhiteSpace(jsonPath) && File.Exists(jsonPath))
            {
                try
                {
                    var text = File.ReadAllText(jsonPath);
                    var catalog = JsonConvert.DeserializeObject<AchievementCatalogFile>(text);
                    if (catalog?.Achievements != null && catalog.Achievements.Count > 0)
                    {
                        return new AchievementEngine(catalog.Achievements);
                    }
                }
                catch
                {
                    // Fall back to built-in defaults if catalog JSON is malformed
                }
            }

            return new AchievementEngine(CreateFallbackDefinitions());
        }

        /// <summary>
        /// Returns all definitions that are newly satisfied by <paramref name="stats"/> and
        /// <paramref name="run"/> and not already present in <paramref name="alreadyUnlockedIds"/>.
        /// </summary>
        public List<AchievementDefinition> EvaluateNewUnlocks(
            AccountAggregateStats stats,
            AccountSongRunContext? run,
            IReadOnlyList<AccountRunSeatSummary> accountSeats,
            IReadOnlyCollection<string> alreadyUnlockedIds)
        {
            var unlocked = new List<AchievementDefinition>();
            foreach (var def in _definitions)
            {
                if (alreadyUnlockedIds.Contains(def.Id))
                {
                    continue;
                }

                if (IsSatisfied(def, stats, run, accountSeats))
                {
                    unlocked.Add(def);
                }
            }
            return unlocked;
        }

        public List<AchievementProgress> BuildProgressList(
            AccountAggregateStats stats,
            IReadOnlyDictionary<string, AccountAchievementRecord> unlockedRecords)
        {
            var list = new List<AchievementProgress>(_definitions.Count);
            foreach (var def in _definitions)
            {
                bool isUnlocked = unlockedRecords.TryGetValue(def.Id, out var rec);
                long target = Math.Max(1, def.TargetValue);
                long current = isUnlocked ? target : ComputeCumulativeProgress(def, stats, target);

                list.Add(new AchievementProgress
                {
                    Definition = def,
                    Unlocked = isUnlocked,
                    UnlockedAt = rec?.UnlockedAt,
                    CurrentValue = Math.Clamp(current, 0, target),
                    TargetValue = target,
                });
            }
            return list;
        }

        private static long ComputeCumulativeProgress(AchievementDefinition def, AccountAggregateStats stats, long target)
        {
            return def.RuleType switch
            {
                AchievementRuleType.SongsCompleted             => stats.TotalSongsCompleted,
                AchievementRuleType.UniqueSongsCompleted       => stats.UniqueSongsCompleted,
                AchievementRuleType.TotalStars                 => stats.TotalBestStars,
                AchievementRuleType.GoldStarSongs              => stats.TotalGoldStarSongs,
                AchievementRuleType.FiveStarSongs              => stats.TotalFiveStarSongs,
                AchievementRuleType.FcSongs                    => stats.TotalFcSongs,
                AchievementRuleType.NoteStreak                 => stats.MaxNoteStreak,
                AchievementRuleType.BandScore                  => stats.BestBandScore,
                AchievementRuleType.CoreFourInstruments        => stats.CoreFourCount,
                AchievementRuleType.DistinctInstrumentFamilies => stats.DistinctInstrumentFamiliesCount,
                AchievementRuleType.DifficultyLadder           => stats.DifficultyLadderCount,
                AchievementRuleType.SetlistLength              => stats.MaxSetlistLength,
                AchievementRuleType.LifetimeCurrency           => stats.LifetimeCurrencyEarned,
                AchievementRuleType.UnlocksOwned               => stats.UnlockedItemsCount,
                AchievementRuleType.BandRevive                 => stats.TotalRevives,
                _                                              => 0,
            };
        }

        private static bool IsSatisfied(
            AchievementDefinition def,
            AccountAggregateStats stats,
            AccountSongRunContext? run,
            IReadOnlyList<AccountRunSeatSummary> accountSeats)
        {
            long target = Math.Max(1, def.TargetValue);

            switch (def.RuleType)
            {
                case AchievementRuleType.SongsCompleted:
                    return stats.TotalSongsCompleted >= target;

                case AchievementRuleType.UniqueSongsCompleted:
                    return stats.UniqueSongsCompleted >= target;

                case AchievementRuleType.TotalStars:
                    return stats.TotalBestStars >= target;

                case AchievementRuleType.GoldStarSongs:
                    return stats.TotalGoldStarSongs >= target;

                case AchievementRuleType.FiveStarSongs:
                    return stats.TotalFiveStarSongs >= target;

                case AchievementRuleType.FcSongs:
                    return stats.TotalFcSongs >= target;

                case AchievementRuleType.NoteStreak:
                    return stats.MaxNoteStreak >= target ||
                        accountSeats.Any(s => s.MaxCombo >= target);

                case AchievementRuleType.BandScore:
                    return stats.BestBandScore >= target ||
                        (run != null && run.BandScore >= target);

                case AchievementRuleType.StarPowerActivations:
                    return accountSeats.Any(s => s.StarPowerActivations >= target);

                case AchievementRuleType.TimeInStarPower:
                    return accountSeats.Any(s => s.TimeInStarPower >= target);

                case AchievementRuleType.FullBandFc:
                    return run != null &&
                        run.HumanBandSize >= Math.Max(2, def.MinBandSize) &&
                        run.AllHumansFc;

                case AchievementRuleType.UnisonMaster:
                    return run != null &&
                        run.HumanBandSize >= 2 &&
                        run.TotalUnisonPhrases >= Math.Max(2, (int) target) &&
                        run.UnisonPhrasesHit >= run.TotalUnisonPhrases;

                case AchievementRuleType.BandRevive:
                    return accountSeats.Sum(s => Math.Max(0, s.StarPowerRevives)) >= target ||
                        stats.TotalRevives >= target;

                case AchievementRuleType.CoreFourInstruments:
                    return stats.CoreFourCount >= 4;

                case AchievementRuleType.DistinctInstrumentFamilies:
                    return stats.DistinctInstrumentFamiliesCount >= target;

                case AchievementRuleType.DualWield:
                    return accountSeats.Count >= Math.Max(2, (int) target);

                case AchievementRuleType.DifficultyLadder:
                    return stats.DifficultyLadderCount >= 3;

                case AchievementRuleType.SetlistLength:
                    return stats.MaxSetlistLength >= target ||
                        (run != null && run.SetlistSongsCompleted >= target);

                case AchievementRuleType.LifetimeCurrency:
                    return stats.LifetimeCurrencyEarned >= target;

                case AchievementRuleType.UnlocksOwned:
                    return stats.UnlockedItemsCount >= target;

                case AchievementRuleType.SingleRunPerformance:
                    return EvaluateSingleRunPerformance(def, run, accountSeats);

                default:
                    return false;
            }
        }

        private static bool EvaluateSingleRunPerformance(
            AchievementDefinition def,
            AccountSongRunContext? run,
            IReadOnlyList<AccountRunSeatSummary> accountSeats)
        {
            if (run == null || accountSeats.Count == 0)
            {
                return false;
            }

            if (def.MinBandSize > 0 && run.HumanBandSize < def.MinBandSize)
            {
                return false;
            }

            foreach (var seat in accountSeats)
            {
                if (!MatchesInstrumentFilter(seat, def.InstrumentFilter))
                {
                    continue;
                }

                if (!MatchesMinDifficulty(seat.Difficulty, def.MinDifficulty))
                {
                    continue;
                }

                if (def.MinStars > 0)
                {
                    int effectiveStars = def.MinBandSize >= 2 ? Math.Max(seat.Stars, run.BandStars) : seat.Stars;
                    if (effectiveStars < def.MinStars)
                    {
                        continue;
                    }
                }

                if (def.MinPercent > 0f && seat.Percent < def.MinPercent)
                {
                    continue;
                }

                if (def.RequireFc && !seat.IsFc)
                {
                    continue;
                }

                return true;
            }

            return false;
        }

        private static bool MatchesInstrumentFilter(AccountRunSeatSummary seat, string? filter)
        {
            if (filter == null || string.IsNullOrWhiteSpace(filter) || filter.Equals("Any", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            return filter.ToLowerInvariant() switch
            {
                "guitar" => seat.Instrument is Instrument.FiveFretGuitar or Instrument.SixFretGuitar
                    or Instrument.FiveFretRhythm or Instrument.SixFretRhythm
                    or Instrument.FiveFretCoopGuitar or Instrument.SixFretCoopGuitar
                    or Instrument.ProGuitar_17Fret or Instrument.ProGuitar_22Fret,

                "bass" => seat.Instrument is Instrument.FiveFretBass or Instrument.SixFretBass
                    or Instrument.ProBass_17Fret or Instrument.ProBass_22Fret,

                "drums" => seat.Instrument is Instrument.FourLaneDrums or Instrument.FiveLaneDrums
                    or Instrument.ProDrums or Instrument.EliteDrums,

                "vocals" => seat.Instrument is Instrument.Vocals or Instrument.Harmony or Instrument.PartyVocals,

                "keys" => seat.Instrument is Instrument.Keys or Instrument.ProKeys or Instrument.SixLaneKeys,

                "realguitar" => seat.GameMode == GameMode.ProGuitar ||
                    seat.Instrument is Instrument.ProGuitar_17Fret or Instrument.ProGuitar_22Fret
                    or Instrument.ProBass_17Fret or Instrument.ProBass_22Fret,

                _ => string.Equals(seat.Instrument.ToString(), filter, StringComparison.OrdinalIgnoreCase),
            };
        }

        private static bool MatchesMinDifficulty(Difficulty actual, string? minDiff)
        {
            if (string.IsNullOrWhiteSpace(minDiff))
            {
                return true;
            }

            if (!Enum.TryParse<Difficulty>(minDiff, ignoreCase: true, out var required))
            {
                return true;
            }

            return (int) actual >= (int) required;
        }

        private static List<AchievementDefinition> CreateFallbackDefinitions() => new()
        {
            new AchievementDefinition
            {
                Id = "first_gig",
                Name = "First Gig",
                Description = "Complete your first song on a Player Account.",
                Category = "Milestones",
                RewardCurrency = 150,
                RuleType = AchievementRuleType.SongsCompleted,
                TargetValue = 1,
            },
            new AchievementDefinition
            {
                Id = "solid_gold_baby",
                Name = "Solid Gold, Baby!",
                Description = "Earn Gold Stars on any song.",
                Category = "Performance",
                RewardCurrency = 500,
                RuleType = AchievementRuleType.GoldStarSongs,
                TargetValue = 1,
            },
            new AchievementDefinition
            {
                Id = "flawless_fretwork",
                Name = "Flawless Fretwork",
                Description = "Score a 100% Full Combo on Guitar on Expert.",
                Category = "Instrument Mastery",
                RewardCurrency = 1000,
                RuleType = AchievementRuleType.SingleRunPerformance,
                InstrumentFilter = "Guitar",
                MinDifficulty = "Expert",
                RequireFc = true,
            },
            new AchievementDefinition
            {
                Id = "renaissance_rocker",
                Name = "Renaissance Rocker",
                Description = "Complete songs on Guitar, Bass, Drums, and Vocals on one account.",
                Category = "Multi-Instrument",
                RewardCurrency = 1500,
                RuleType = AchievementRuleType.CoreFourInstruments,
                TargetValue = 4,
            },
        };
    }
}
