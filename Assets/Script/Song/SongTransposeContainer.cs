#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
using YARG.Core.Chart.RealGuitar;
using YARG.Core.Logging;
using YARG.Core.Song;
using YARG.Helpers;
using YARG.Menu.Persistent;

namespace YARG.Song
{
    /// <summary>
    /// Persists per-song runtime key shift overrides (-6..+6 semitones) in
    /// <c>PathHelper.PersistentDataPath/song_transpose.json</c>.
    /// </summary>
    public static class SongTransposeContainer
    {
        public const int MIN_SEMITONES = RealGuitarTranspose.MIN_SEMITONES;
        public const int MAX_SEMITONES = RealGuitarTranspose.MAX_SEMITONES;

        private const string TRANSPOSE_FILENAME = "song_transpose.json";
        private static readonly string _transposePath = Path.Combine(PathHelper.PersistentDataPath, TRANSPOSE_FILENAME);
        private static readonly JsonSerializerSettings _jsonSettings = new() { Formatting = Formatting.Indented };

        private static readonly Regex _entryPattern = new(
            @"""(?<key>(?:[^""\\]|\\.)*)""\s*:\s*(?<value>-?\d+)",
            RegexOptions.Compiled);

        public static Dictionary<string, int> LoadTransposes()
        {
            if (!File.Exists(_transposePath))
            {
                return new Dictionary<string, int>();
            }

            string text = File.ReadAllText(_transposePath);
            try
            {
                var data = JsonConvert.DeserializeObject<Dictionary<string, int>>(text, _jsonSettings);
                return data ?? new Dictionary<string, int>();
            }
            catch (Exception ex)
            {
                YargLogger.LogException(ex, "Song transpose file is not valid JSON; recovering entries leniently");
                var recovered = new Dictionary<string, int>();
                foreach (Match match in _entryPattern.Matches(text))
                {
                    if (int.TryParse(match.Groups["value"].Value, out int value))
                    {
                        recovered[Regex.Unescape(match.Groups["key"].Value)] =
                            Math.Clamp(value, MIN_SEMITONES, MAX_SEMITONES);
                    }
                }
                return recovered;
            }
        }

        public static bool TryGetSavedTranspose(string hashKey, out int semitones)
        {
            var transposes = LoadTransposes();
            if (transposes.TryGetValue(hashKey, out int saved))
            {
                semitones = Math.Clamp(saved, MIN_SEMITONES, MAX_SEMITONES);
                return true;
            }

            semitones = 0;
            return false;
        }

        /// <summary>
        /// Returns the active runtime key shift for <paramref name="song"/>: the user's saved override
        /// in <c>song_transpose.json</c> if present, otherwise the song's <c>realguitar.json</c>
        /// <c>defaultTranspose</c> hint (or 0 if none).
        /// </summary>
        public static int GetTransposeSemitones(SongEntry? song)
        {
            if (song == null)
            {
                return 0;
            }

            if (TryGetSavedTranspose(song.Hash.ToString(), out int saved))
            {
                return saved;
            }

            if (song.RealGuitarDefaultTranspose.HasValue)
            {
                return Math.Clamp(song.RealGuitarDefaultTranspose.Value, MIN_SEMITONES, MAX_SEMITONES);
            }

            return 0;
        }

        public static void SetTransposeSemitones(string hashKey, int semitones, int? defaultTranspose = null)
        {
            int clamped = Math.Clamp(semitones, MIN_SEMITONES, MAX_SEMITONES);
            int songDefault = defaultTranspose.HasValue
                ? Math.Clamp(defaultTranspose.Value, MIN_SEMITONES, MAX_SEMITONES)
                : 0;

            var transposes = LoadTransposes();
            if (clamped == songDefault)
            {
                // Matches the song's built-in default (0 or realguitar.json defaultTranspose), so no override needed.
                transposes.Remove(hashKey);
            }
            else
            {
                // Explicitly store override (including 0 when overriding a non-zero defaultTranspose!).
                transposes[hashKey] = clamped;
            }

            SaveTransposes(transposes);
        }

        public static void SaveTransposes(Dictionary<string, int> transposes)
        {
            try
            {
                File.WriteAllText(_transposePath, JsonConvert.SerializeObject(transposes, _jsonSettings));
            }
            catch (Exception ex)
            {
                ToastManager.ToastError($"{ex} Failed to save song key shifts");
            }
        }

        public static string FormatSemitones(int semitones)
        {
            return semitones == 0 ? "Original (0)" : $"{semitones:+0;-0} st";
        }
    }
}
