#nullable enable
using System;
using YARG.Core;
using YARG.Core.Song;

namespace YARG.Menu.MusicLibrary
{
    public enum QuickplayQuickFilter
    {
        All = 0,
        RealGuitar = 1,
        AiCharted = 2,
        Vocals = 3,
    }

    /// <summary>
    /// Lightweight, pure C# song metadata view for zero-allocation Quickplay search &amp; filter matching
    /// (&lt; 5 ms across 3,700+ songs) and dynamic 4K/full-height viewport row sizing.
    /// </summary>
    public readonly struct QuickplaySongSearchMetadata
    {
        public readonly string Title;
        public readonly string Artist;
        public readonly string Album;
        public readonly string Genre;
        public readonly string Source;
        public readonly string Charter;
        public readonly string Location;
        public readonly bool HasRealGuitar;
        public readonly bool HasVocals;

        public QuickplaySongSearchMetadata(
            string? title,
            string? artist,
            string? album,
            string? genre,
            string? source,
            string? charter,
            string? location,
            bool hasRealGuitar,
            bool hasVocals)
        {
            Title = title ?? string.Empty;
            Artist = artist ?? string.Empty;
            Album = album ?? string.Empty;
            Genre = genre ?? string.Empty;
            Source = source ?? string.Empty;
            Charter = charter ?? string.Empty;
            Location = location ?? string.Empty;
            HasRealGuitar = hasRealGuitar;
            HasVocals = hasVocals;
        }
    }

    public static class QuickplayLibraryFilter
    {
        private static readonly char[] TokenSeparators = { ' ', '\t' };

        public static string FormatQuickFilterLabel(QuickplayQuickFilter filter) => filter switch
        {
            QuickplayQuickFilter.RealGuitar => "Real Guitar",
            QuickplayQuickFilter.AiCharted => "AI Charted",
            QuickplayQuickFilter.Vocals => "Vocals",
            _ => "All",
        };

        public static string[] TokenizeQuery(string? query)
        {
            if (string.IsNullOrWhiteSpace(query))
            {
                return Array.Empty<string>();
            }

            return query!.Trim().Split(TokenSeparators, StringSplitOptions.RemoveEmptyEntries);
        }

        public static bool HasRealGuitarPart(SongEntry? song)
        {
            if (song == null)
            {
                return false;
            }

            return song.HasInstrument(Instrument.ProGuitar_22Fret)
                || song.HasInstrument(Instrument.ProGuitar_17Fret)
                || song.HasInstrument(Instrument.ProBass_22Fret)
                || song.HasInstrument(Instrument.ProBass_17Fret);
        }

        public static bool HasVocalsPart(SongEntry? song)
        {
            if (song == null)
            {
                return false;
            }

            return song.HasInstrument(Instrument.Vocals)
                || song.HasInstrument(Instrument.Harmony);
        }

        public static bool IsAiChartedSong(SongEntry? song)
        {
            if (song == null)
            {
                return false;
            }

            return IsAiChartedMetadata(
                song.ActualLocation,
                song.Charter.Original,
                song.Source.Original);
        }

        public static bool IsAiChartedMetadata(string? actualLocation, string? charter, string? source)
        {
            if (!string.IsNullOrEmpty(actualLocation) &&
                actualLocation!.IndexOf("Charted Songs AI", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }

            if (!string.IsNullOrEmpty(charter))
            {
                string c = charter!;
                if (c.IndexOf("Gold Standard", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    c.IndexOf("OCTAVE", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    c.IndexOf("STRUM", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    c.IndexOf("AI Auto-Chart", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }

            if (!string.IsNullOrEmpty(source))
            {
                string s = source!.Trim();
                if (string.Equals(s, "ai", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(s, "charted_ai", StringComparison.OrdinalIgnoreCase) ||
                    s.IndexOf("octave", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    s.IndexOf("charted songs ai", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }

            return false;
        }

        public static bool MatchesQuickFilter(SongEntry? song, QuickplayQuickFilter filter)
        {
            if (song == null)
            {
                return false;
            }

            return filter switch
            {
                QuickplayQuickFilter.All => true,
                QuickplayQuickFilter.RealGuitar => HasRealGuitarPart(song),
                QuickplayQuickFilter.AiCharted => IsAiChartedSong(song),
                QuickplayQuickFilter.Vocals => HasVocalsPart(song),
                _ => true,
            };
        }

        public static bool MatchesQuickFilter(in QuickplaySongSearchMetadata meta, QuickplayQuickFilter filter)
        {
            return filter switch
            {
                QuickplayQuickFilter.All => true,
                QuickplayQuickFilter.RealGuitar => meta.HasRealGuitar,
                QuickplayQuickFilter.AiCharted => IsAiChartedMetadata(meta.Location, meta.Charter, meta.Source),
                QuickplayQuickFilter.Vocals => meta.HasVocals,
                _ => true,
            };
        }

        public static bool MatchesSearchTokens(SongEntry? song, string[] tokens)
        {
            if (song == null)
            {
                return false;
            }

            if (tokens == null || tokens.Length == 0)
            {
                return true;
            }

            return MatchesFields(
                tokens,
                song.Name.Original,
                song.Artist.Original,
                song.Album.Original,
                song.Genre.Original,
                song.Source.Original,
                song.Charter.Original);
        }

        public static bool MatchesSearchTokens(in QuickplaySongSearchMetadata meta, string[] tokens)
        {
            if (tokens == null || tokens.Length == 0)
            {
                return true;
            }

            return MatchesFields(
                tokens,
                meta.Title,
                meta.Artist,
                meta.Album,
                meta.Genre,
                meta.Source,
                meta.Charter);
        }

        public static bool Matches(in QuickplaySongSearchMetadata meta, QuickplayQuickFilter filter, string[] tokens)
        {
            return MatchesQuickFilter(in meta, filter) && MatchesSearchTokens(in meta, tokens);
        }

        private static bool MatchesFields(
            string[] tokens,
            string? title,
            string? artist,
            string? album,
            string? genre,
            string? source,
            string? charter)
        {
            for (int i = 0; i < tokens.Length; i++)
            {
                string tok = tokens[i];
                bool hit =
                    (!string.IsNullOrEmpty(title) && title!.IndexOf(tok, StringComparison.OrdinalIgnoreCase) >= 0) ||
                    (!string.IsNullOrEmpty(artist) && artist!.IndexOf(tok, StringComparison.OrdinalIgnoreCase) >= 0) ||
                    (!string.IsNullOrEmpty(album) && album!.IndexOf(tok, StringComparison.OrdinalIgnoreCase) >= 0) ||
                    (!string.IsNullOrEmpty(genre) && genre!.IndexOf(tok, StringComparison.OrdinalIgnoreCase) >= 0) ||
                    (!string.IsNullOrEmpty(source) && source!.IndexOf(tok, StringComparison.OrdinalIgnoreCase) >= 0) ||
                    (!string.IsNullOrEmpty(charter) && charter!.IndexOf(tok, StringComparison.OrdinalIgnoreCase) >= 0);

                if (!hit)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// Dynamically calculates how many full song rows fit cleanly inside the left spine viewport
        /// without clipping or leaving a wasted bottom gap on 1080p, 1440p, ultrawide, or 4K displays.
        /// </summary>
        public static int ComputeVisibleWindowSize(
            float availableViewportHeight,
            float rowHeight,
            float rowSpacing,
            int minRows = 8,
            int maxRows = 18)
        {
            if (availableViewportHeight <= 0f || rowHeight <= 0f)
            {
                return 11;
            }

            float stride = rowHeight + Math.Max(0f, rowSpacing);
            int fit = (int) Math.Floor((availableViewportHeight + Math.Max(0f, rowSpacing)) / stride);
            return Math.Clamp(fit, minRows, maxRows);
        }
    }
}
