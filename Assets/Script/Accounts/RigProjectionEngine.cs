#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using YARG.Core;
using YARG.Core.Game;

namespace YARG.Accounts
{
    /// <summary>
    /// Pure C# adapter/projection engine bridging persistent Hardware Rigs (<see cref="InstrumentRigRecord"/>)
    /// and human Players (<see cref="PlayerAccountRecord"/> + <see cref="AccountModePreferenceRecord"/>) onto
    /// YARG's stable per-rig <see cref="YargProfile"/> instances with zero edits to YARG.Core.
    /// </summary>
    public static class RigProjectionEngine
    {
        public const string BACKFILL_META_KEY = "RigUnificationBackfillV1";

        private static readonly Guid DefaultColorProfileId = ColorProfile.Default.Id;
        private static readonly Guid DefaultCameraPresetId = CameraPreset.Default.Id;
        private static readonly Guid DefaultHighwayPresetId = HighwayPreset.Default.Id;
        private static readonly Guid DefaultRockMeterPresetId = RockMeterPreset.Normal.Id;

        /// <summary>
        /// Resolves the solo score key for <c>scores.db</c>.
        /// Returns <c>null</c> for explicit Guests so Guest runs contribute to Band Score/Fans
        /// without writing solo high scores into <c>scores.db</c>.
        /// </summary>
        public static Guid? ResolveEffectiveScorePlayerId(
            AccountDatabase? db,
            Guid profileId,
            Guid? activeAccountId,
            bool isExplicitGuest)
        {
            if (isExplicitGuest || !activeAccountId.HasValue || activeAccountId.Value == Guid.Empty)
            {
                return null;
            }

            if (db == null)
            {
                return activeAccountId.Value;
            }

            return db.GetEffectiveScorePlayerId(activeAccountId.Value);
        }

        /// <summary>
        /// Projects human Player preferences &amp; cosmetics (or clean Guest defaults) onto a Rig's
        /// stable in-memory <see cref="YargProfile"/> without touching its GUID or hardware bindings.
        /// </summary>
        public static void ProjectPlayerOntoProfile(
            AccountDatabase db,
            YargProfile rigProfile,
            Guid? accountId,
            bool isExplicitGuest,
            string? rigDisplayName = null)
        {
            if (rigProfile == null)
            {
                return;
            }

            bool isVocalRig = rigProfile.GameMode is GameMode.Vocals or GameMode.PartyVocals;
            if (isVocalRig)
            {
                VocalProfileMigration.SelectVocals(rigProfile);
            }

            if (isExplicitGuest || !accountId.HasValue || accountId.Value == Guid.Empty)
            {
                rigProfile.Name = string.IsNullOrWhiteSpace(rigDisplayName) ? "Guest" : $"Guest ({rigDisplayName})";
                rigProfile.LeftyFlip = false;
                rigProfile.NoteSpeed = 6f;
                rigProfile.VocalScrollSpeedMs = YargProfile.DEFAULT_VOCAL_SCROLL_SPEED_MS;
                rigProfile.HighwayLength = 1f;
                rigProfile.CurrentDifficulty = Difficulty.Medium;
                rigProfile.DifficultyFallback = Difficulty.Medium;
                if (isVocalRig)
                {
                    rigProfile.PartyVocalsChartPreference = PartyVocalsChartPreference.Harmony;
                    rigProfile.HarmonyIndex = 0;
                }
                ClearAllModifiers(rigProfile);
                rigProfile.StarPowerActivationType = StarPowerActivationType.RightmostNote;
                rigProfile.HighwayPreset = DefaultHighwayPresetId;
                rigProfile.ColorProfile = DefaultColorProfileId;
                rigProfile.CameraPreset = DefaultCameraPresetId;
                rigProfile.RockMeterPreset = DefaultRockMeterPresetId;
                rigProfile.EnginePreset = Guid.Empty;
                rigProfile.ThemePreset = Guid.Empty;
                rigProfile.CustomCharacter = null;
                rigProfile.CustomInstruments = null;
                return;
            }

            var acc = db.GetAccount(accountId.Value);
            if (acc == null)
            {
                ProjectPlayerOntoProfile(db, rigProfile, null, isExplicitGuest: true, rigDisplayName: rigDisplayName);
                return;
            }

            var family = InstrumentFamilyHelper.FromGameMode(rigProfile.GameMode);
            var pref = db.GetModePreference(acc.Id, family);

            rigProfile.Name = string.IsNullOrWhiteSpace(acc.DisplayName) ? rigProfile.Name : acc.DisplayName;
            rigProfile.LeftyFlip = acc.LeftyFlip;

            float speed = pref != null && pref.NoteSpeed > 0.5f
                ? pref.NoteSpeed
                : (acc.DefaultNoteSpeed > 0.5f ? acc.DefaultNoteSpeed : 6f);
            rigProfile.NoteSpeed = Math.Clamp(speed, 1f, 15f);

            int vocalScrollMs = pref != null && pref.VocalScrollSpeedMs >= 1000
                ? pref.VocalScrollSpeedMs
                : YargProfile.DEFAULT_VOCAL_SCROLL_SPEED_MS;
            rigProfile.VocalScrollSpeedMs = YARG.Gameplay.HUD.GameplayOvershellRules.NormalizeVocalScrollSpeedMs(vocalScrollMs);

            float length = pref != null && pref.HighwayLength > 0.1f
                ? pref.HighwayLength
                : (acc.DefaultHighwayLength > 0.1f ? acc.DefaultHighwayLength : 1f);
            rigProfile.HighwayLength = Math.Clamp(length, 0.25f, 4f);

            if (pref != null)
            {
                var diff = NormalizeDifficulty((Difficulty) pref.PreferredDifficulty);
                rigProfile.DifficultyFallback = diff;
                rigProfile.CurrentDifficulty = diff;
                rigProfile.HarmonyIndex = (byte) Math.Clamp(pref.HarmonyIndex, 0, 2);
                rigProfile.PartyVocalsChartPreference = (PartyVocalsChartPreference) pref.PartyVocalsChartPreference;
                rigProfile.StarPowerActivationType = (StarPowerActivationType) pref.StarPowerActivationType;
                ApplySavedModifiers(rigProfile, (Modifier) (ulong) pref.SavedModifiers);
            }
            else
            {
                // Preserve clean sensible default per account on first play of a new family
                if (rigProfile.CurrentDifficulty == Difficulty.Easy && rigProfile.DifficultyFallback == Difficulty.Easy)
                {
                    rigProfile.CurrentDifficulty = Difficulty.Medium;
                    rigProfile.DifficultyFallback = Difficulty.Medium;
                }

                if (isVocalRig)
                {
                    rigProfile.PartyVocalsChartPreference = PartyVocalsChartPreference.Harmony;
                }
            }

            rigProfile.HighwayPreset = ParseGuidOrDefault(acc.HighwayPresetId, DefaultHighwayPresetId);
            rigProfile.ColorProfile = ParseGuidOrDefault(acc.ColorProfileId, DefaultColorProfileId);
            rigProfile.CameraPreset = ParseGuidOrDefault(acc.CameraPresetId, DefaultCameraPresetId);
            rigProfile.RockMeterPreset = ParseGuidOrDefault(acc.RockMeterPresetId, DefaultRockMeterPresetId);
            rigProfile.EnginePreset = ParseGuidOrDefault(acc.EnginePresetId, Guid.Empty);
            rigProfile.ThemePreset = ParseGuidOrDefault(acc.ThemePresetId, Guid.Empty);

            rigProfile.CustomCharacter = string.IsNullOrWhiteSpace(acc.CustomCharacter) ? null : acc.CustomCharacter;
            rigProfile.CustomInstruments = DeserializeCustomInstruments(acc.CustomInstrumentsJson);
        }

        /// <summary>
        /// Captures human gameplay feel &amp; cosmetic edits from a Rig's <see cref="YargProfile"/>
        /// back onto the active <see cref="PlayerAccountRecord"/> and its per-family
        /// <see cref="AccountModePreferenceRecord"/>. Completely ignored for Guests.
        /// </summary>
        public static void CaptureProfileFeelToAccount(
            AccountDatabase db,
            YargProfile rigProfile,
            Guid? activeAccountId,
            bool isExplicitGuest)
        {
            if (rigProfile == null || isExplicitGuest || !activeAccountId.HasValue || activeAccountId.Value == Guid.Empty)
            {
                return;
            }

            var accId = activeAccountId.Value;
            if (db.GetAccount(accId) == null)
            {
                return;
            }

            float clampedSpeed = Math.Clamp(rigProfile.NoteSpeed > 0.5f ? rigProfile.NoteSpeed : 6f, 1f, 15f);
            int normalizedVocalScrollMs = YARG.Gameplay.HUD.GameplayOvershellRules.NormalizeVocalScrollSpeedMs(
                rigProfile.VocalScrollSpeedMs > 0 ? rigProfile.VocalScrollSpeedMs : YargProfile.DEFAULT_VOCAL_SCROLL_SPEED_MS);
            float clampedLength = Math.Clamp(rigProfile.HighwayLength > 0.1f ? rigProfile.HighwayLength : 1f, 0.25f, 4f);
            string customInstJson = SerializeCustomInstruments(rigProfile.CustomInstruments);

            db.UpdateAccountFeelAndPresets(accId, acc =>
            {
                acc.LeftyFlip = rigProfile.LeftyFlip;
                if (acc.DefaultNoteSpeed <= 0.5f)
                {
                    acc.DefaultNoteSpeed = clampedSpeed;
                }
                if (acc.DefaultHighwayLength <= 0.1f)
                {
                    acc.DefaultHighwayLength = clampedLength;
                }
                acc.HighwayPresetId = GuidToStringOrEmpty(rigProfile.HighwayPreset);
                acc.ColorProfileId = GuidToStringOrEmpty(rigProfile.ColorProfile);
                acc.CameraPresetId = GuidToStringOrEmpty(rigProfile.CameraPreset);
                acc.EnginePresetId = GuidToStringOrEmpty(rigProfile.EnginePreset);
                acc.ThemePresetId = GuidToStringOrEmpty(rigProfile.ThemePreset);
                acc.RockMeterPresetId = GuidToStringOrEmpty(rigProfile.RockMeterPreset);
                acc.CustomCharacter = rigProfile.CustomCharacter ?? string.Empty;
                acc.CustomInstrumentsJson = customInstJson;
            });

            var family = InstrumentFamilyHelper.FromGameMode(rigProfile.GameMode);
            var existingPref = db.GetModePreference(accId, family);
            var prefDiff = NormalizeDifficulty(rigProfile.CurrentDifficulty);
            rigProfile.DifficultyFallback = prefDiff;

            db.UpsertModePreference(new AccountModePreferenceRecord
            {
                PreferenceKey = AccountModePreferenceRecord.BuildKey(accId, family),
                AccountId = accId,
                InstrumentFamily = (int) family,
                PreferredDifficulty = (int) prefDiff,
                NoteSpeed = clampedSpeed,
                VocalScrollSpeedMs = normalizedVocalScrollMs,
                HighwayLength = clampedLength,
                SavedModifiers = (long) (ulong) rigProfile.CurrentModifiers,
                StarPowerActivationType = (int) rigProfile.StarPowerActivationType,
                HarmonyIndex = rigProfile.HarmonyIndex,
                PartyVocalsChartPreference = (int) rigProfile.PartyVocalsChartPreference,
                UpdatedAt = DateTime.UtcNow,
            });

            // Keep account default speed initialized cleanly if it was created fresh
            if (existingPref == null)
            {
                db.UpdateAccountFeelAndPresets(accId, acc =>
                {
                    acc.DefaultNoteSpeed = clampedSpeed;
                    acc.DefaultHighwayLength = clampedLength;
                });
            }
        }

        /// <summary>
        /// Idempotently backfills <c>ScorePlayerId</c>, per-family <c>AccountModePreferences</c>,
        /// account feel/preset fields, and missing <c>InstrumentRigs</c> rows from existing
        /// <c>profiles.json</c> + <c>AccountProfileLinks</c>. Safe to call on every app startup.
        /// </summary>
        public static int BackfillRigsAndPreferences(
            AccountDatabase db,
            IReadOnlyList<YargProfile> profiles,
            Func<Guid, string?>? deviceNameLookup = null)
        {
            var allAccounts = db.GetAllAccounts();
            var primaryAccount = allAccounts
                .OrderByDescending(a => a.LifetimeCurrencyEarned)
                .ThenBy(a => a.CreatedAt)
                .FirstOrDefault();

            // 1. Ensure every PlayerAccount has a stable ScorePlayerId preserving existing scores.db rows
            foreach (var acc in allAccounts)
            {
                if (!string.IsNullOrWhiteSpace(acc.ScorePlayerId) && Guid.TryParse(acc.ScorePlayerId, out var parsed) && parsed != Guid.Empty)
                {
                    continue;
                }

                var linked = db.GetLinkedProfileIds(acc.Id);
                Guid scoreId = linked.Count > 0 && linked[0] != Guid.Empty ? linked[0] : acc.Id;
                db.UpdateAccountFeelAndPresets(acc.Id, a =>
                {
                    a.ScorePlayerId = scoreId.ToString("D");
                });
            }

            // 2. One-time backfill of human feel, presets, and per-family preferences from linked profiles
            bool didInitialBackfill = string.Equals(db.GetMeta(BACKFILL_META_KEY), "1", StringComparison.Ordinal);
            if (!didInitialBackfill)
            {
                foreach (var acc in allAccounts)
                {
                    var linkedIds = db.GetLinkedProfileIds(acc.Id);
                    var linkedProfiles = profiles
                        .Where(p => p != null && !p.IsBot && linkedIds.Contains(p.Id))
                        .OrderByDescending(p => p.LastUsed)
                        .ToList();

                    if (linkedProfiles.Count > 0)
                    {
                        var primaryProf = linkedProfiles[0];
                        db.UpdateAccountFeelAndPresets(acc.Id, a =>
                        {
                            a.LeftyFlip = primaryProf.LeftyFlip;
                            a.DefaultNoteSpeed = Math.Clamp(primaryProf.NoteSpeed > 0.5f ? primaryProf.NoteSpeed : 6f, 1f, 15f);
                            a.DefaultHighwayLength = Math.Clamp(primaryProf.HighwayLength > 0.1f ? primaryProf.HighwayLength : 1f, 0.25f, 4f);
                            a.HighwayPresetId = GuidToStringOrEmpty(primaryProf.HighwayPreset);
                            a.ColorProfileId = GuidToStringOrEmpty(primaryProf.ColorProfile);
                            a.CameraPresetId = GuidToStringOrEmpty(primaryProf.CameraPreset);
                            a.EnginePresetId = GuidToStringOrEmpty(primaryProf.EnginePreset);
                            a.ThemePresetId = GuidToStringOrEmpty(primaryProf.ThemePreset);
                            a.RockMeterPresetId = GuidToStringOrEmpty(primaryProf.RockMeterPreset);
                            a.CustomCharacter = primaryProf.CustomCharacter ?? string.Empty;
                            a.CustomInstrumentsJson = SerializeCustomInstruments(primaryProf.CustomInstruments);
                        });

                        var seenFamilies = new HashSet<InstrumentFamily>();
                        foreach (var lp in linkedProfiles)
                        {
                            var fam = InstrumentFamilyHelper.FromGameMode(lp.GameMode);
                            if (!seenFamilies.Add(fam))
                            {
                                continue;
                            }

                            var diff = NormalizeDifficulty(lp.DifficultyFallback != 0 ? lp.DifficultyFallback : lp.CurrentDifficulty);
                            db.UpsertModePreference(new AccountModePreferenceRecord
                            {
                                PreferenceKey = AccountModePreferenceRecord.BuildKey(acc.Id, fam),
                                AccountId = acc.Id,
                                InstrumentFamily = (int) fam,
                                PreferredDifficulty = (int) diff,
                                NoteSpeed = Math.Clamp(lp.NoteSpeed > 0.5f ? lp.NoteSpeed : 6f, 1f, 15f),
                                HighwayLength = Math.Clamp(lp.HighwayLength > 0.1f ? lp.HighwayLength : 1f, 0.25f, 4f),
                                SavedModifiers = (long) (ulong) lp.CurrentModifiers,
                                StarPowerActivationType = (int) lp.StarPowerActivationType,
                                HarmonyIndex = lp.HarmonyIndex,
                                PartyVocalsChartPreference = (int) lp.PartyVocalsChartPreference,
                                UpdatedAt = DateTime.UtcNow,
                            });
                        }
                    }
                }

                db.SetMeta(BACKFILL_META_KEY, "1");
            }

            // 3. Ensure every non-bot YargProfile has an InstrumentRigRecord and never sits orphaned
            var accountNames = new HashSet<string>(
                allAccounts.Select(a => a.DisplayName.Trim()),
                StringComparer.OrdinalIgnoreCase);

            int createdRigs = 0;
            int sortOrder = db.GetAllInstrumentRigs().Count;
            foreach (var prof in profiles)
            {
                if (prof == null || prof.IsBot)
                {
                    continue;
                }

                if (prof.GameMode is GameMode.Vocals or GameMode.PartyVocals)
                {
                    VocalProfileMigration.SelectVocals(prof);
                }

                var existingRig = db.GetInstrumentRig(prof.Id);
                if (existingRig != null)
                {
                    // Repair unlinked orphan rigs if we have a primary account
                    if (existingRig.LastAccountId == Guid.Empty && primaryAccount != null)
                    {
                        var linkedId = db.GetDefaultAccountIdForProfile(prof.Id) ?? primaryAccount.Id;
                        db.LinkProfileToAccount(prof.Id, linkedId);
                        db.UpdateRigLastAccount(prof.Id, linkedId);
                    }
                    continue;
                }

                Guid? defaultAccId = db.GetDefaultAccountIdForProfile(prof.Id);
                if (!defaultAccId.HasValue && primaryAccount != null)
                {
                    // Close the unlinked "$0" guest progression trap for orphaned profiles
                    defaultAccId = primaryAccount.Id;
                    db.LinkProfileToAccount(prof.Id, primaryAccount.Id);
                }

                string? deviceName = deviceNameLookup?.Invoke(prof.Id);
                var kind = InferHardwareKind(prof.GameMode, deviceName);
                string rigName = DeriveRigName(prof.Name, prof.GameMode, deviceName, accountNames);

                db.UpsertInstrumentRig(new InstrumentRigRecord
                {
                    ProfileId = prof.Id,
                    RigName = rigName,
                    HardwareKind = (int) kind,
                    LastKnownDeviceName = deviceName ?? string.Empty,
                    LastAccountId = defaultAccId ?? Guid.Empty,
                    IsPinned = true,
                    SortOrder = sortOrder++,
                    UpdatedAt = DateTime.UtcNow,
                });
                createdRigs++;
            }

            return createdRigs;
        }

        /// <summary>
        /// Ranks rigs for the Main Menu 4-slot strip (Decision #3):
        /// Seated first -> Plugged In (Standby) second -> most recently used Unplugged third.
        /// </summary>
        public static (List<RigStatusSnapshot> Visible, int OverflowCount) RankRigsForStrip(
            IReadOnlyList<RigStatusSnapshot> rigs,
            int maxVisible = 4)
        {
            if (rigs == null || rigs.Count == 0 || maxVisible <= 0)
            {
                return (new List<RigStatusSnapshot>(), rigs?.Count ?? 0);
            }

            var ordered = rigs
                .OrderByDescending(r => r.IsSeated ? 1 : 0)
                .ThenBy(r => GetStripStateRank(r.ConnectionState))
                .ThenBy(r => r.IsSeated ? r.SeatIndex : int.MaxValue)
                .ThenByDescending(r => r.LastUsedUtc)
                .ThenBy(r => r.SortOrder)
                .ThenBy(r => r.RigName, StringComparer.OrdinalIgnoreCase)
                .ToList();

            var visible = ordered.Take(maxVisible).ToList();
            int overflow = Math.Max(0, ordered.Count - visible.Count);
            return (visible, overflow);
        }

        private static int GetStripStateRank(RigConnectionState state) => state switch
        {
            RigConnectionState.SeatedConnected => 0,
            RigConnectionState.SeatedDisconnected => 1,
            RigConnectionState.StandbyConnected => 2,
            RigConnectionState.NeedsSetup => 3,
            RigConnectionState.Unplugged => 4,
            _ => 5,
        };

        /// <summary>
        /// Determines how an unclaimed physical device should be handled (Decision #2):
        /// Dedicated unambiguous peripherals auto-provision a Rig; standard Gamepads &amp; MIDI
        /// wait for Start press and prompt the user; Mouse/Keyboard/Bluetooth HFP are ignored.
        /// </summary>
        public static UnclaimedDevicePolicy ClassifyUnclaimedDevice(
            string? controllerFamilyName,
            string? displayName,
            bool isKeyboard,
            bool isMouse,
            bool isRealToneCable,
            bool isNonBluetoothMic)
        {
            if (isMouse || isKeyboard)
            {
                return UnclaimedDevicePolicy.Ignore;
            }

            if (isRealToneCable)
            {
                return UnclaimedDevicePolicy.AutoProvisionRig;
            }

            if (isNonBluetoothMic)
            {
                return UnclaimedDevicePolicy.AutoProvisionRig;
            }

            string name = displayName ?? string.Empty;
            if (name.IndexOf("Hands-Free", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("Headset", StringComparison.OrdinalIgnoreCase) >= 0 &&
                name.IndexOf("Bluetooth", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return UnclaimedDevicePolicy.Ignore;
            }

            string fam = controllerFamilyName ?? string.Empty;
            return fam switch
            {
                "FiveFretGuitar" => UnclaimedDevicePolicy.AutoProvisionRig,
                "SixFretGuitar" => UnclaimedDevicePolicy.AutoProvisionRig,
                "FourLaneDrumkit" => UnclaimedDevicePolicy.AutoProvisionRig,
                "FiveLaneDrumkit" => UnclaimedDevicePolicy.AutoProvisionRig,
                "ProKeyboard" => UnclaimedDevicePolicy.AutoProvisionRig,
                "ProGuitar" => UnclaimedDevicePolicy.AutoProvisionRig,
                "Gamepad" => UnclaimedDevicePolicy.PromptGamepadOnStart,
                "MidiDevice" => UnclaimedDevicePolicy.PromptGamepadOnStart,
                _ => UnclaimedDevicePolicy.Ignore,
            };
        }

        public static InstrumentHardwareKind InferHardwareKind(GameMode mode, string? deviceName)
        {
            if (mode == GameMode.ProGuitar)
            {
                return InstrumentHardwareKind.RealGuitarAudio;
            }

            if (mode is GameMode.Vocals or GameMode.PartyVocals)
            {
                return InstrumentHardwareKind.Microphone;
            }

            string lower = (deviceName ?? string.Empty).ToLowerInvariant();
            if (lower.Contains("keyboard"))
            {
                return InstrumentHardwareKind.Keyboard;
            }
            if (lower.Contains("xbox") || lower.Contains("dualshock") || lower.Contains("dualsense") ||
                lower.Contains("gamepad") || lower.Contains("xinput"))
            {
                if (!lower.Contains("riffmaster") && !lower.Contains("guitar") && !lower.Contains("drum") && !lower.Contains("santroller"))
                {
                    return InstrumentHardwareKind.Gamepad;
                }
            }

            return InstrumentHardwareKind.Controller;
        }

        public static string DeriveRigName(
            string? profileName,
            GameMode mode,
            string? deviceName,
            ISet<string>? accountDisplayNames = null)
        {
            string cleanProfile = (profileName ?? string.Empty).Trim();
            bool isGenericOrPerson =
                string.IsNullOrWhiteSpace(cleanProfile) ||
                string.Equals(cleanProfile, "Default", StringComparison.OrdinalIgnoreCase) ||
                cleanProfile.StartsWith("New Player", StringComparison.OrdinalIgnoreCase) ||
                cleanProfile.StartsWith("New Bandmate", StringComparison.OrdinalIgnoreCase) ||
                cleanProfile.StartsWith("Player ", StringComparison.OrdinalIgnoreCase) ||
                (accountDisplayNames != null && accountDisplayNames.Contains(cleanProfile));

            if (!isGenericOrPerson)
            {
                return cleanProfile;
            }

            if (!string.IsNullOrWhiteSpace(deviceName))
            {
                string trimmedDev = deviceName!.Trim();
                if (trimmedDev.Length > 28)
                {
                    trimmedDev = trimmedDev.Substring(0, 28).Trim();
                }
                return trimmedDev;
            }

            return mode switch
            {
                GameMode.ProGuitar => "Real Guitar Audio",
                GameMode.Vocals or GameMode.PartyVocals => "Vocal Mic",
                GameMode.FourLaneDrums or GameMode.FiveLaneDrums or GameMode.EliteDrums => "Drum Kit",
                GameMode.ProKeys => "Pro Keys",
                GameMode.SixFretGuitar => "6-Fret Guitar",
                _ => "5-Fret Guitar",
            };
        }

        public static Difficulty NormalizeDifficulty(Difficulty diff) => diff switch
        {
            Difficulty.Easy or Difficulty.Medium or Difficulty.Hard or Difficulty.Expert or Difficulty.ExpertPlus => diff,
            _ => Difficulty.Medium,
        };

        private static void ClearAllModifiers(YargProfile profile)
        {
            var current = profile.CurrentModifiers;
            if (current != Modifier.None)
            {
                profile.RemoveModifiers(current);
            }
        }

        private static void ApplySavedModifiers(YargProfile profile, Modifier saved)
        {
            ClearAllModifiers(profile);
            foreach (Modifier flag in Enum.GetValues(typeof(Modifier)))
            {
                if (flag == Modifier.None) continue;
                if ((saved & flag) == flag)
                {
                    profile.AddSingleModifier(flag);
                }
            }
        }

        private static Guid ParseGuidOrDefault(string? raw, Guid fallback) =>
            !string.IsNullOrWhiteSpace(raw) && Guid.TryParse(raw, out var parsed) && parsed != Guid.Empty
                ? parsed
                : fallback;

        private static string GuidToStringOrEmpty(Guid id) =>
            id == Guid.Empty ? string.Empty : id.ToString("D");

        private static string SerializeCustomInstruments(Dictionary<string, string>? dict)
        {
            if (dict == null || dict.Count == 0)
            {
                return string.Empty;
            }

            try
            {
                return JsonConvert.SerializeObject(dict, Formatting.None);
            }
            catch
            {
                return string.Empty;
            }
        }

        private static Dictionary<string, string>? DeserializeCustomInstruments(string? json)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                return null;
            }

            try
            {
                var parsed = JsonConvert.DeserializeObject<Dictionary<string, string>>(json!);
                return parsed != null && parsed.Count > 0 ? parsed : null;
            }
            catch
            {
                return null;
            }
        }
    }
}
