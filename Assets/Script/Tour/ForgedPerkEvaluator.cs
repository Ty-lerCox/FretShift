#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;

namespace YARG.Tour
{
    /// <summary>
    /// Execution context for evaluating 1-of-1 Forged Gear perks.
    /// HARD INVARIANT: When <see cref="IsTourMode"/> is <c>false</c> (Quickplay, Practice, Replays,
    /// standalone Setlists, or Leaderboards), <see cref="ForgedPerkEvaluator"/> ALWAYS yields zero bonus.
    /// </summary>
    public sealed class ForgedPerkContext
    {
        public bool IsTourMode { get; set; }
        public bool IsWager { get; set; }
        public bool IsHeadliner { get; set; }
        public bool HasRowdyCrowd { get; set; }
        public string TrackMode { get; set; } = string.Empty;
        public bool UsesRealGuitar { get; set; }
        public IReadOnlyList<string> Genres { get; set; } = Array.Empty<string>();
        public IReadOnlyList<int> SongYears { get; set; } = Array.Empty<int>();
        public string CampaignOrTourTags { get; set; } = string.Empty;
    }

    public sealed class ForgedPerkEvaluationResult
    {
        public static readonly ForgedPerkEvaluationResult Zero = new ForgedPerkEvaluationResult();

        public float CashBonusFraction { get; set; }
        public float FansBonusFraction { get; set; }
        public float CrowdDrainReductionFraction { get; set; }
        public List<string> ActivePerkSummaries { get; set; } = new List<string>();

        public bool HasAnyActivePerk =>
            CashBonusFraction > 0.0001f ||
            FansBonusFraction > 0.0001f ||
            CrowdDrainReductionFraction > 0.0001f;

        public long ApplyCash(long baseCash)
        {
            if (baseCash <= 0 || CashBonusFraction <= 0f)
            {
                return Math.Max(0L, baseCash);
            }

            long bonus = (long) Math.Round(baseCash * Math.Clamp(CashBonusFraction, 0f, ForgedPerkEvaluator.MaxPerkBonusFraction), MidpointRounding.AwayFromZero);
            return baseCash + Math.Max(0L, bonus);
        }

        public long ComputeCashBonusDelta(long baseCash)
        {
            return Math.Max(0L, ApplyCash(baseCash) - Math.Max(0L, baseCash));
        }

        public long ApplyFans(long baseFans)
        {
            if (baseFans <= 0 || FansBonusFraction <= 0f)
            {
                return Math.Max(0L, baseFans);
            }

            long bonus = (long) Math.Round(baseFans * Math.Clamp(FansBonusFraction, 0f, ForgedPerkEvaluator.MaxPerkBonusFraction), MidpointRounding.AwayFromZero);
            return baseFans + Math.Max(0L, bonus);
        }

        public long ComputeFansBonusDelta(long baseFans)
        {
            return Math.Max(0L, ApplyFans(baseFans) - Math.Max(0L, baseFans));
        }

        public float ApplyCrowdDamageMultiplier(float baseDamageMultiplier)
        {
            if (baseDamageMultiplier <= 0f || CrowdDrainReductionFraction <= 0f)
            {
                return baseDamageMultiplier;
            }

            float clamped = Math.Clamp(CrowdDrainReductionFraction, 0f, ForgedPerkEvaluator.MaxPerkBonusFraction);
            return baseDamageMultiplier * (1f - clamped);
        }
    }

    /// <summary>
    /// Pure C# evaluator for Milestone 6 Tour-only light RPG perks on 1-of-1 Forged Signature Gear.
    /// Enforces the strict Tour-only boundary and [0%, 15%] per-category cap so Quickplay scoring,
    /// hit windows, Star Power, and leaderboards remain 100% pure.
    /// </summary>
    public static class ForgedPerkEvaluator
    {
        public const float MinRolledPerkFraction = 0.10f;
        public const float MaxPerkBonusFraction = 0.15f;

        public static ForgedPerkEvaluationResult Evaluate(
            IReadOnlyCollection<ForgedItemRecord>? equippedItems,
            ForgedPerkContext? context)
        {
            // HARD INVARIANT: Strictly ZERO effect outside active Tour Mode!
            if (context == null || !context.IsTourMode || equippedItems == null || equippedItems.Count == 0)
            {
                return ForgedPerkEvaluationResult.Zero;
            }

            float bestCash = 0f;
            float bestFans = 0f;
            float bestShield = 0f;
            var summaries = new List<string>();

            foreach (var item in equippedItems)
            {
                if (item == null || !item.IsEquipped)
                {
                    continue;
                }

                AccumulateSlot(item.Perk1Kind, item.Perk1Value, item.Perk1Filter, context, ref bestCash, ref bestFans, ref bestShield, summaries);
                AccumulateSlot(item.Perk2Kind, item.Perk2Value, item.Perk2Filter, context, ref bestCash, ref bestFans, ref bestShield, summaries);
            }

            if (bestCash <= 0f && bestFans <= 0f && bestShield <= 0f)
            {
                return ForgedPerkEvaluationResult.Zero;
            }

            return new ForgedPerkEvaluationResult
            {
                CashBonusFraction = Math.Clamp(bestCash, 0f, MaxPerkBonusFraction),
                FansBonusFraction = Math.Clamp(bestFans, 0f, MaxPerkBonusFraction),
                CrowdDrainReductionFraction = Math.Clamp(bestShield, 0f, MaxPerkBonusFraction),
                ActivePerkSummaries = summaries,
            };
        }

        private static void AccumulateSlot(
            string? kind,
            float rawValue,
            string? filter,
            ForgedPerkContext context,
            ref float bestCash,
            ref float bestFans,
            ref float bestShield,
            List<string> summaries)
        {
            if (kind == null || string.IsNullOrWhiteSpace(kind) || rawValue <= 0f)
            {
                return;
            }

            if (!MatchesFilter(filter, context))
            {
                return;
            }

            float clamped = Math.Clamp(rawValue, 0f, MaxPerkBonusFraction);
            string trimmedKind = kind.Trim();

            if (string.Equals(trimmedKind, ForgedPerkKinds.TourCashBonus, StringComparison.OrdinalIgnoreCase))
            {
                if (clamped > bestCash)
                {
                    bestCash = clamped;
                }
                summaries.Add(FormatPerkBadgeText(trimmedKind, clamped, filter));
            }
            else if (string.Equals(trimmedKind, ForgedPerkKinds.TourFansBonus, StringComparison.OrdinalIgnoreCase))
            {
                if (clamped > bestFans)
                {
                    bestFans = clamped;
                }
                summaries.Add(FormatPerkBadgeText(trimmedKind, clamped, filter));
            }
            else if (string.Equals(trimmedKind, ForgedPerkKinds.TourCrowdDrainShield, StringComparison.OrdinalIgnoreCase))
            {
                if (clamped > bestShield)
                {
                    bestShield = clamped;
                }
                summaries.Add(FormatPerkBadgeText(trimmedKind, clamped, filter));
            }
        }

        public static bool MatchesFilter(string? filter, ForgedPerkContext context)
        {
            if (context == null || !context.IsTourMode)
            {
                return false;
            }

            if (filter == null || string.IsNullOrWhiteSpace(filter))
            {
                return true;
            }

            string f = filter.Trim();
            if (string.Equals(f, "All", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(f, "Tour", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(f, "Any", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (string.Equals(f, "Wager", StringComparison.OrdinalIgnoreCase))
            {
                return context.IsWager;
            }

            if (string.Equals(f, "Headliner", StringComparison.OrdinalIgnoreCase))
            {
                return context.IsHeadliner;
            }

            if (string.Equals(f, "RowdyCrowd", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(f, "RowdyOrWager", StringComparison.OrdinalIgnoreCase))
            {
                return context.HasRowdyCrowd || context.IsWager;
            }

            if (string.Equals(f, "RealGuitar", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(f, "SessionPro", StringComparison.OrdinalIgnoreCase))
            {
                return context.UsesRealGuitar ||
                    string.Equals(context.TrackMode, "SessionPro", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(context.TrackMode, "Hybrid", StringComparison.OrdinalIgnoreCase) ||
                    ContainsIgnoreCase(context.CampaignOrTourTags, "real_guitar") ||
                    ContainsIgnoreCase(context.CampaignOrTourTags, "acoustic");
            }

            if (string.Equals(f, "Arena", StringComparison.OrdinalIgnoreCase))
            {
                return string.IsNullOrWhiteSpace(context.TrackMode) ||
                    string.Equals(context.TrackMode, "Arena", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(context.TrackMode, "Hybrid", StringComparison.OrdinalIgnoreCase);
            }

            // Decade filters ("70s", "80s", "90s", "00s"/"2000s", "10s"/"2010s", "20s"/"2020s")
            if (TryGetDecadeBounds(f, out int minYear, out int maxYear))
            {
                if (context.SongYears != null)
                {
                    for (int i = 0; i < context.SongYears.Count; i++)
                    {
                        int yr = context.SongYears[i];
                        if (yr >= minYear && yr <= maxYear)
                        {
                            return true;
                        }
                    }
                }

                if (ContainsIgnoreCase(context.CampaignOrTourTags, f))
                {
                    return true;
                }

                return false;
            }

            // Genre / Tour tag substring match
            if (context.Genres != null)
            {
                for (int i = 0; i < context.Genres.Count; i++)
                {
                    string g = context.Genres[i];
                    if (ContainsIgnoreCase(g, f))
                    {
                        return true;
                    }
                }
            }

            return ContainsIgnoreCase(context.CampaignOrTourTags, f);
        }

        public static List<string> GetItemPerkBadges(ForgedItemRecord? item)
        {
            var list = new List<string>(2);
            if (item == null)
            {
                return list;
            }

            if (!string.IsNullOrWhiteSpace(item.Perk1Kind) && item.Perk1Value > 0f)
            {
                list.Add(FormatPerkBadgeText(item.Perk1Kind, item.Perk1Value, item.Perk1Filter));
            }

            if (!string.IsNullOrWhiteSpace(item.Perk2Kind) && item.Perk2Value > 0f)
            {
                list.Add(FormatPerkBadgeText(item.Perk2Kind, item.Perk2Value, item.Perk2Filter));
            }

            return list;
        }

        public static string FormatPerkBadgeText(string? kind, float value, string? filter)
        {
            int pct = (int) Math.Round(Math.Clamp(value, 0f, MaxPerkBonusFraction) * 100f, MidpointRounding.AwayFromZero);
            string scope = FormatFilterLabel(filter);

            if (string.Equals(kind, ForgedPerkKinds.TourCashBonus, StringComparison.OrdinalIgnoreCase))
            {
                return string.IsNullOrEmpty(scope)
                    ? string.Format(CultureInfo.InvariantCulture, "+{0}% TOUR CASH", pct)
                    : string.Format(CultureInfo.InvariantCulture, "+{0}% TOUR CASH · {1}", pct, scope);
            }

            if (string.Equals(kind, ForgedPerkKinds.TourFansBonus, StringComparison.OrdinalIgnoreCase))
            {
                return string.IsNullOrEmpty(scope)
                    ? string.Format(CultureInfo.InvariantCulture, "+{0}% TOUR FANS", pct)
                    : string.Format(CultureInfo.InvariantCulture, "+{0}% TOUR FANS · {1}", pct, scope);
            }

            if (string.Equals(kind, ForgedPerkKinds.TourCrowdDrainShield, StringComparison.OrdinalIgnoreCase))
            {
                return string.IsNullOrEmpty(scope)
                    ? string.Format(CultureInfo.InvariantCulture, "{0}% SLOWER CROWD DRAIN", pct)
                    : string.Format(CultureInfo.InvariantCulture, "{0}% CROWD SHIELD · {1}", pct, scope);
            }

            return string.Format(CultureInfo.InvariantCulture, "+{0}% TOUR PERK", pct);
        }

        private static string FormatFilterLabel(string? filter)
        {
            if (filter == null || string.IsNullOrWhiteSpace(filter))
            {
                return string.Empty;
            }

            string f = filter.Trim();
            if (string.Equals(f, "All", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(f, "Any", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(f, "Tour", StringComparison.OrdinalIgnoreCase))
            {
                return "ALL TOUR GIGS";
            }

            if (string.Equals(f, "RealGuitar", StringComparison.OrdinalIgnoreCase)) return "REAL GUITAR";
            if (string.Equals(f, "SessionPro", StringComparison.OrdinalIgnoreCase)) return "SESSION PRO";
            if (string.Equals(f, "RowdyCrowd", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(f, "RowdyOrWager", StringComparison.OrdinalIgnoreCase))
            {
                return "ROWDY / WAGER";
            }

            return f.ToUpperInvariant();
        }

        private static bool TryGetDecadeBounds(string filter, out int minYear, out int maxYear)
        {
            minYear = 0;
            maxYear = 0;
            string clean = filter.Trim().TrimStart('\'').ToLowerInvariant();
            switch (clean)
            {
                case "60s":
                case "1960s":
                    minYear = 1960;
                    maxYear = 1969;
                    return true;
                case "70s":
                case "1970s":
                    minYear = 1970;
                    maxYear = 1979;
                    return true;
                case "80s":
                case "1980s":
                    minYear = 1980;
                    maxYear = 1989;
                    return true;
                case "90s":
                case "1990s":
                    minYear = 1990;
                    maxYear = 1999;
                    return true;
                case "00s":
                case "2000s":
                    minYear = 2000;
                    maxYear = 2009;
                    return true;
                case "10s":
                case "2010s":
                    minYear = 2010;
                    maxYear = 2019;
                    return true;
                case "20s":
                case "2020s":
                    minYear = 2020;
                    maxYear = 2029;
                    return true;
                default:
                    return false;
            }
        }

        private static bool ContainsIgnoreCase(string? haystack, string needle)
        {
            if (haystack == null || string.IsNullOrEmpty(haystack) || string.IsNullOrEmpty(needle))
            {
                return false;
            }

            return haystack.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}
