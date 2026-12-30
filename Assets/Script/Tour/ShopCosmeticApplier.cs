#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using YARG.Accounts;
using YARG.Core.Game;
using YARG.Core.Logging;
using YARG.Helpers;
using YARG.Player;
using YARG.Settings;
using YARG.Settings.Customization;
using YARG.Venue;
using YARG.Venue.Characters;
using YARG.Venue.Instruments;

namespace YARG.Tour
{
    /// <summary>
    /// Applies purchased Gear Shop cosmetics directly to YARG's live <see cref="CustomContentManager"/>
    /// (<see cref="HighwayPreset"/>, <see cref="ColorProfile"/>), <see cref="InstrumentRegistry"/> (`.yarginst`),
    /// <see cref="VenueLoader"/> (`1920x1080` Stage Noir Era Venue Backdrops), and linked/active <see cref="YargProfile"/> rigs.
    /// </summary>
    public static class ShopCosmeticApplier
    {
        public static bool ApplyItemToAccount(Guid accountId, ShopItemDefinition item, out string statusMessage)
        {
            statusMessage = string.Empty;
            if (accountId == Guid.Empty || item == null)
            {
                return false;
            }

            if (string.Equals(item.Category, "Badge", StringComparison.OrdinalIgnoreCase))
            {
                bool ok = AccountContainer.SetEquippedBadge(accountId, item.Id);
                statusMessage = ok ? $"Equipped badge [{item.BadgeTag ?? item.Name}]" : "Could not equip badge.";
                return ok;
            }

            if (string.Equals(item.Category, "Highway", StringComparison.OrdinalIgnoreCase))
            {
                UnequipForgedItemsOfType(accountId, ForgedItemTypes.Highway);
                var preset = EnsureHighwayPreset(item);
                int updated = ApplyPresetToAccountProfiles(accountId, profile => profile.HighwayPreset = preset.Id);
                statusMessage = $"Equipped highway '{item.Name}' on {updated} rig(s)";
                return true;
            }

            if (string.Equals(item.Category, "ColorProfile", StringComparison.OrdinalIgnoreCase))
            {
                UnequipForgedItemsOfType(accountId, ForgedItemTypes.GuitarFinish);
                var profilePreset = EnsureColorProfile(item);
                int updated = ApplyPresetToAccountProfiles(accountId, profile => profile.ColorProfile = profilePreset.Id);
                statusMessage = $"Equipped gem palette '{item.Name}' on {updated} rig(s)";
                return true;
            }

            if (IsInstrumentCategory(item.Category))
            {
                return ApplyInstrumentToAccount(accountId, item, out statusMessage);
            }

            if (IsCharacterCategory(item.Category))
            {
                return ApplyCharacterToAccount(accountId, item, out statusMessage);
            }

            if (IsVenueCategory(item.Category))
            {
                return ApplyVenueBackdrop(item, out statusMessage);
            }

            return false;
        }

        public static bool IsCharacterCategory(string? category)
        {
            return string.Equals(category, "Character", StringComparison.OrdinalIgnoreCase)
                || string.Equals(category, "Characters", StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsInstrumentCategory(string? category)
        {
            return string.Equals(category, "Guitar", StringComparison.OrdinalIgnoreCase)
                || string.Equals(category, "Bass", StringComparison.OrdinalIgnoreCase)
                || string.Equals(category, "Vocals", StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsVenueCategory(string? category)
        {
            return string.Equals(category, "Venue", StringComparison.OrdinalIgnoreCase)
                || string.Equals(category, "VenueBackdrop", StringComparison.OrdinalIgnoreCase);
        }

        public static bool TryGetInstrumentRole(ShopItemDefinition item, out VenueCharacter.CharacterType role)
        {
            string raw = !string.IsNullOrWhiteSpace(item.InstrumentRole) ? item.InstrumentRole! : item.Category;
            return Enum.TryParse(raw.Trim(), ignoreCase: true, out role);
        }

        public static string? GetInstalledInstrumentIdentifier(ShopItemDefinition item)
        {
            string? pkg = item.GetEffectiveInstrumentPackage();
            if (string.IsNullOrWhiteSpace(pkg))
            {
                return null;
            }

            return Path.GetFileName(pkg!.Trim());
        }

        public static string? GetInstalledVenueIdentifier(ShopItemDefinition item)
        {
            string? backdrop = item.GetEffectiveVenueBackdrop();
            if (string.IsNullOrWhiteSpace(backdrop))
            {
                return null;
            }

            return Path.GetFileName(backdrop!.Trim());
        }

        public static bool IsVenueEquipped(ShopItemDefinition item)
        {
            if (!IsVenueCategory(item.Category))
            {
                return false;
            }

            string? fileName = GetInstalledVenueIdentifier(item);
            if (string.IsNullOrWhiteSpace(fileName))
            {
                return false;
            }

            string destPath = Path.Combine(VenueLoader.VenueFolder, fileName);
            if (!File.Exists(destPath))
            {
                return false;
            }

            var pinned = SettingsManager.Settings?.PinnedVenue ?? default;
            if (pinned.Source == VenueEntrySource.LocalFile)
            {
                return string.Equals(pinned.Identifier, fileName, StringComparison.OrdinalIgnoreCase);
            }

            return pinned.Source == VenueEntrySource.None;
        }

        public static bool ApplyVenueBackdrop(ShopItemDefinition item, out string statusMessage)
        {
            statusMessage = string.Empty;
            string? relPath = item.GetEffectiveVenueBackdrop();
            string? fileName = GetInstalledVenueIdentifier(item);
            if (string.IsNullOrWhiteSpace(relPath) || string.IsNullOrWhiteSpace(fileName))
            {
                statusMessage = $"Shop venue '{item.Name}' is missing its backdrop image path.";
                return false;
            }

            string? srcPath = ResolveVenueSourcePath(relPath!, fileName!);
            if (srcPath == null)
            {
                YargLogger.LogWarning($"Shop venue backdrop missing for '{item.Name}' ({relPath}).");
                statusMessage = $"Venue backdrop '{fileName}' is missing from StreamingAssets.";
                return false;
            }

            try
            {
                string destFolder = VenueLoader.VenueFolder;
                Directory.CreateDirectory(destFolder);

                // Remove any other previously staged Stage Noir shop venue backdrops so only the newly
                // equipped Era backdrop is active in VenueLoader's local folder.
                foreach (var existing in Directory.EnumerateFiles(destFolder, "venue_era*.png", PathHelper.SafeSearchOptions))
                {
                    if (!string.Equals(Path.GetFileName(existing), fileName, StringComparison.OrdinalIgnoreCase))
                    {
                        try { File.Delete(existing); } catch { }
                    }
                }

                string destPath = Path.Combine(destFolder, fileName!);
                if (!File.Exists(destPath) || new FileInfo(destPath).Length != new FileInfo(srcPath).Length)
                {
                    File.Copy(srcPath, destPath, overwrite: true);
                }

                if (SettingsManager.Settings != null)
                {
                    var venueInfo = new VenueSelectionInfo
                    {
                        Source = VenueEntrySource.LocalFile,
                        Identifier = fileName!,
                    };
                    SettingsManager.Settings.PinnedVenue = venueInfo;
                    SettingsManager.Settings.HiddenVenues.Remove(venueInfo);
                    SettingsManager.SaveSettings();
                }

                statusMessage = $"Equipped Stage Venue '{item.Name}' in VenueLoader!";
                return true;
            }
            catch (Exception ex)
            {
                YargLogger.LogException(ex, $"Failed to install shop venue backdrop '{srcPath}'");
                statusMessage = $"Could not install stage venue '{item.Name}'.";
                return false;
            }
        }

        public static bool UnequipVenueBackdrop(ShopItemDefinition? item, out string statusMessage)
        {
            statusMessage = string.Empty;
            string? targetFile = item != null ? GetInstalledVenueIdentifier(item) : null;

            try
            {
                string destFolder = VenueLoader.VenueFolder;
                if (Directory.Exists(destFolder))
                {
                    if (!string.IsNullOrWhiteSpace(targetFile))
                    {
                        string p = Path.Combine(destFolder, targetFile!);
                        if (File.Exists(p)) File.Delete(p);
                    }
                    else
                    {
                        foreach (var f in Directory.EnumerateFiles(destFolder, "venue_era*.png", PathHelper.SafeSearchOptions))
                        {
                            try { File.Delete(f); } catch { }
                        }
                    }
                }

                if (SettingsManager.Settings != null)
                {
                    var pinned = SettingsManager.Settings.PinnedVenue;
                    if (pinned.Source == VenueEntrySource.LocalFile && !string.IsNullOrWhiteSpace(pinned.Identifier))
                    {
                        bool matchesTarget = !string.IsNullOrWhiteSpace(targetFile)
                            ? string.Equals(pinned.Identifier, targetFile, StringComparison.OrdinalIgnoreCase)
                            : pinned.Identifier.StartsWith("venue_era", StringComparison.OrdinalIgnoreCase);
                        if (matchesTarget)
                        {
                            SettingsManager.Settings.PinnedVenue = default;
                            SettingsManager.SaveSettings();
                        }
                    }
                }

                statusMessage = item != null
                    ? $"Unequipped '{item.Name}' (restored 3D stage venue)."
                    : "Restored default 3D stage venue.";
                return true;
            }
            catch (Exception ex)
            {
                YargLogger.LogException(ex, "Failed to unequip shop venue backdrop");
                statusMessage = "Could not unequip stage venue.";
                return false;
            }
        }

        private static string? ResolveVenueSourcePath(string rawRelativePath, string fileName)
        {
            string normalized = rawRelativePath.Trim().Replace('/', Path.DirectorySeparatorChar);
            string directStreaming = Path.Combine(PathHelper.StreamingAssetsPath, normalized);
            if (File.Exists(directStreaming)) return directStreaming;

            string shopArtVenues = Path.Combine(PathHelper.StreamingAssetsPath, "shop_art", "venues", fileName);
            if (File.Exists(shopArtVenues)) return shopArtVenues;

            return null;
        }

        public static string? GetInstalledCharacterIdentifier(ShopItemDefinition item)
        {
            string? pkg = item.GetEffectiveCharacterPackage();
            if (string.IsNullOrWhiteSpace(pkg))
            {
                return null;
            }

            return Path.GetFileName(pkg!.Trim());
        }

        public static string GetCharacterDestinationFolder() =>
            Path.Combine(CustomContentManager.CustomizationDirectory, "characters");

        public static bool IsCharacterEquipped(Guid accountId, ShopItemDefinition item)
        {
            if (!IsCharacterCategory(item.Category))
            {
                return false;
            }

            string? fileName = GetInstalledCharacterIdentifier(item);
            if (string.IsNullOrWhiteSpace(fileName))
            {
                return false;
            }

            string destPath = Path.Combine(GetCharacterDestinationFolder(), fileName!);
            if (!File.Exists(destPath))
            {
                return false;
            }

            var globalChars = SettingsManager.Settings?.CustomCharacters;
            if (globalChars != null &&
                globalChars.TryGetValue(VenueCharacter.CharacterType.Vocals, out var vocChar) &&
                vocChar.Source == CustomCharacterSource.File &&
                !string.IsNullOrWhiteSpace(vocChar.Identifier) &&
                string.Equals(Path.GetFileName(vocChar.Identifier), fileName, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            foreach (var profile in PlayerContainer.Profiles)
            {
                if (profile.IsBot) continue;
                if (AccountContainer.GetActiveAccountId(profile.Id) != accountId &&
                    AccountContainer.GetDefaultAccountId(profile.Id) != accountId)
                {
                    continue;
                }

                var profChar = ProfileCustomization.GetCharacter(profile);
                if (profChar is { Source: CustomCharacterSource.File } pc &&
                    !string.IsNullOrWhiteSpace(pc.Identifier) &&
                    string.Equals(Path.GetFileName(pc.Identifier), fileName, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        public static bool ApplyCharacterToAccount(Guid accountId, ShopItemDefinition item, out string statusMessage)
        {
            statusMessage = string.Empty;
            string? relPath = item.GetEffectiveCharacterPackage();
            string? fileName = GetInstalledCharacterIdentifier(item);
            if (string.IsNullOrWhiteSpace(relPath) || string.IsNullOrWhiteSpace(fileName))
            {
                statusMessage = $"Shop character '{item.Name}' is missing its .yargchar package path.";
                return false;
            }

            string destFolder = GetCharacterDestinationFolder();
            Directory.CreateDirectory(destFolder);
            string destPath = Path.Combine(destFolder, fileName!);

            string? srcPath = ResolveCharacterSourcePath(relPath!, fileName!);
            if (srcPath != null)
            {
                try
                {
                    if (!File.Exists(destPath) || new FileInfo(destPath).Length != new FileInfo(srcPath).Length)
                    {
                        File.Copy(srcPath, destPath, overwrite: true);
                    }
                }
                catch (Exception ex)
                {
                    YargLogger.LogException(ex, $"Failed to install shop character '{srcPath}' -> '{destPath}'");
                    statusMessage = $"Could not install 3D character '{item.Name}'.";
                    return false;
                }
            }
            else if (!File.Exists(destPath))
            {
                YargLogger.LogWarning($"Shop character package missing for '{item.Name}' ({relPath}).");
                statusMessage = $"3D character pack '{fileName}' is missing from StreamingAssets.";
                return false;
            }

            var customCharInfo = new CustomCharacterInfo
            {
                Source = CustomCharacterSource.File,
                Identifier = Path.GetFullPath(destPath),
            };

            if (SettingsManager.Settings != null)
            {
                SettingsManager.Settings.CustomCharacters[VenueCharacter.CharacterType.Vocals] = customCharInfo;
                SettingsManager.Settings.HiddenCharacters.Remove(customCharInfo);
                SettingsManager.SaveSettings();
            }

            int updated = ApplyPresetToAccountProfiles(accountId, profile =>
            {
                ProfileCustomization.SetCharacter(profile, customCharInfo);
            });

            statusMessage = $"Equipped 3D Stage Character '{item.Name}' on stage & {updated} rig(s)";
            return true;
        }

        public static bool UnequipCharacterFromAccount(Guid accountId, ShopItemDefinition? item, out string statusMessage)
        {
            statusMessage = string.Empty;
            string? targetFile = item != null ? GetInstalledCharacterIdentifier(item) : null;

            ApplyPresetToAccountProfiles(accountId, profile =>
            {
                if (string.IsNullOrWhiteSpace(targetFile))
                {
                    ProfileCustomization.SetCharacter(profile, null);
                    return;
                }

                var current = ProfileCustomization.GetCharacter(profile);
                if (current is { Source: CustomCharacterSource.File } pc &&
                    !string.IsNullOrWhiteSpace(pc.Identifier) &&
                    string.Equals(Path.GetFileName(pc.Identifier), targetFile, StringComparison.OrdinalIgnoreCase))
                {
                    ProfileCustomization.SetCharacter(profile, null);
                }
            });

            if (SettingsManager.Settings != null)
            {
                if (SettingsManager.Settings.CustomCharacters.TryGetValue(VenueCharacter.CharacterType.Vocals, out var vocChar) &&
                    vocChar.Source == CustomCharacterSource.File)
                {
                    bool matches = string.IsNullOrWhiteSpace(targetFile) ||
                        (!string.IsNullOrWhiteSpace(vocChar.Identifier) &&
                         string.Equals(Path.GetFileName(vocChar.Identifier), targetFile, StringComparison.OrdinalIgnoreCase));
                    if (matches)
                    {
                        SettingsManager.Settings.CustomCharacters.Remove(VenueCharacter.CharacterType.Vocals);
                        SettingsManager.SaveSettings();
                    }
                }
            }

            statusMessage = item != null
                ? $"Unequipped 3D Stage Character '{item.Name}'."
                : "Restored default stage character.";
            return true;
        }

        private static string? ResolveCharacterSourcePath(string rawPackagePath, string fileName)
        {
            string normalized = rawPackagePath.Trim().Replace('/', Path.DirectorySeparatorChar);
            string directStreaming = Path.Combine(PathHelper.StreamingAssetsPath, normalized);
            if (File.Exists(directStreaming)) return directStreaming;

            string charactersStreaming = Path.Combine(PathHelper.StreamingAssetsPath, "characters", fileName);
            if (File.Exists(charactersStreaming)) return charactersStreaming;

            string shopArtCharacters = Path.Combine(PathHelper.StreamingAssetsPath, "shop_art", "characters", fileName);
            if (File.Exists(shopArtCharacters)) return shopArtCharacters;

            return null;
        }

        public static void ResetAccountCosmeticsToDefault(Guid accountId)
        {
            AccountContainer.UnequipAllForgedItems(accountId);
            ApplyPresetToAccountProfiles(accountId, profile =>
            {
                profile.HighwayPreset = HighwayPreset.Default.Id;
                profile.ColorProfile = ColorProfile.Default.Id;
                ProfileCustomization.SetInstrument(profile, VenueCharacter.CharacterType.Guitar, null);
                ProfileCustomization.SetInstrument(profile, VenueCharacter.CharacterType.Bass, null);
                ProfileCustomization.SetInstrument(profile, VenueCharacter.CharacterType.Vocals, null);
                ProfileCustomization.SetCharacter(profile, null);
            });
            InstrumentRegistry.UnsetGlobal(VenueCharacter.CharacterType.Guitar);
            InstrumentRegistry.UnsetGlobal(VenueCharacter.CharacterType.Bass);
            InstrumentRegistry.UnsetGlobal(VenueCharacter.CharacterType.Vocals);
            UnequipCharacterFromAccount(accountId, null, out _);
            UnequipVenueBackdrop(null, out _);
        }

        public static bool ApplyForgedItemToAccount(Guid accountId, ForgedItemRecord item, out string statusMessage)
        {
            statusMessage = string.Empty;
            if (accountId == Guid.Empty || item == null)
            {
                return false;
            }

            if (!AccountContainer.SetForgedItemEquipped(accountId, item.Id, equipped: true))
            {
                statusMessage = "Could not equip 1-of-1 forged item.";
                return false;
            }

            string cleanType = ForgedItemTypes.Normalize(item.ItemType);
            if (cleanType == ForgedItemTypes.Badge)
            {
                statusMessage = $"Equipped 1-of-1 Badge [{item.GetEffectiveBadgeTag()}] + Tour Perks!";
                return true;
            }

            if (cleanType == ForgedItemTypes.Highway)
            {
                var preset = EnsureForgedHighwayPreset(item);
                int updated = ApplyPresetToAccountProfiles(accountId, profile => profile.HighwayPreset = preset.Id);
                statusMessage = $"Equipped 1-of-1 Highway '{item.Title}' on {updated} rig(s) + Tour Perks!";
                return true;
            }

            var cp = EnsureForgedColorProfile(item);
            int cpUpdated = ApplyPresetToAccountProfiles(accountId, profile => profile.ColorProfile = cp.Id);
            statusMessage = $"Equipped 1-of-1 Finish '{item.Title}' on {cpUpdated} rig(s) + Tour Perks!";
            return true;
        }

        public static bool UnequipForgedItemFromAccount(Guid accountId, ForgedItemRecord item, out string statusMessage)
        {
            statusMessage = string.Empty;
            if (accountId == Guid.Empty || item == null)
            {
                return false;
            }

            if (!AccountContainer.SetForgedItemEquipped(accountId, item.Id, equipped: false))
            {
                statusMessage = "Could not unequip forged item.";
                return false;
            }

            string cleanType = ForgedItemTypes.Normalize(item.ItemType);
            if (cleanType == ForgedItemTypes.Highway)
            {
                ApplyPresetToAccountProfiles(accountId, profile =>
                {
                    if (profile.HighwayPreset == item.Id)
                    {
                        profile.HighwayPreset = HighwayPreset.Default.Id;
                    }
                });
            }
            else if (cleanType == ForgedItemTypes.GuitarFinish)
            {
                ApplyPresetToAccountProfiles(accountId, profile =>
                {
                    if (profile.ColorProfile == item.Id)
                    {
                        profile.ColorProfile = ColorProfile.Default.Id;
                    }
                });
            }

            statusMessage = $"Unequipped '{item.Title}'.";
            return true;
        }

        private static void UnequipForgedItemsOfType(Guid accountId, string forgedType)
        {
            var equipped = AccountContainer.GetEquippedForgedItems(accountId);
            foreach (var f in equipped)
            {
                if (string.Equals(ForgedItemTypes.Normalize(f.ItemType), forgedType, StringComparison.OrdinalIgnoreCase))
                {
                    AccountContainer.SetForgedItemEquipped(accountId, f.Id, equipped: false);
                }
            }
        }

        private static HighwayPreset EnsureForgedHighwayPreset(ForgedItemRecord item)
        {
            Guid presetId = item.Id;
            bool hasForgedTex = !string.IsNullOrWhiteSpace(item.AssetRelativePath);
            string srcPath = hasForgedTex
                ? Path.Combine(PathHelper.PersistentDataPath, item.AssetRelativePath.Replace('/', Path.DirectorySeparatorChar))
                : string.Empty;
            bool texExists = !string.IsNullOrEmpty(srcPath) && File.Exists(srcPath);

            var pal = new ShopHighwayPalette
            {
                StarPower = item.AccentColorHex,
                Base1 = "#090E1A",
                Base2 = item.PrimaryColorHex,
                Pattern = item.AccentColorHex,
                Groove1 = "#060A14",
                Groove2 = item.PrimaryColorHex,
                GroovePattern = item.AccentColorHex,
                BaseWaviness = 0.01f,
                SideWaviness = 0.01f,
            };

            int base2Alpha = texExists ? 255 : 150;
            int patternAlpha = texExists ? 0 : 210;

            var preset = CustomContentManager.HighwayPresets.GetPresetById(presetId);
            if (preset == null)
            {
                preset = new HighwayPreset($"[1-of-1] {item.Title}", defaultPreset: false)
                {
                    Id = presetId,
                };
                ApplyHighwayPaletteFields(preset, pal, base2Alpha, patternAlpha, base2Alpha, patternAlpha);
                CustomContentManager.HighwayPresets.AddPreset(preset);
            }
            else
            {
                ApplyHighwayPaletteFields(preset, pal, base2Alpha, patternAlpha, base2Alpha, patternAlpha);
            }

            if (texExists)
            {
                string? extraFolder = preset.GetExtraContentFolder();
                if (!string.IsNullOrEmpty(extraFolder))
                {
                    try
                    {
                        Directory.CreateDirectory(extraFolder);
                        string dstBg = Path.Combine(extraFolder, "background.png");
                        File.Copy(srcPath, dstBg, overwrite: true);
                        preset.BackgroundImage = new FileInfo("background.png");
                    }
                    catch (Exception ex)
                    {
                        YargLogger.LogException(ex, $"Failed to stage forged highway texture '{srcPath}'");
                    }
                }
            }

            CustomContentManager.HighwayPresets.SavePresetFile(preset);
            return preset;
        }

        private static ColorProfile EnsureForgedColorProfile(ForgedItemRecord item)
        {
            Guid presetId = item.Id;
            var existing = CustomContentManager.ColorProfiles.GetPresetById(presetId);
            if (existing != null)
            {
                return existing;
            }

            var syntheticItem = new ShopItemDefinition
            {
                Id = item.Id.ToString("N"),
                Name = item.Title,
                Category = "ColorProfile",
                Gems = new ShopGemPalette
                {
                    Green = "#22C55E",
                    Red = "#EF4444",
                    Yellow = item.AccentColorHex,
                    Blue = item.PrimaryColorHex,
                    Orange = "#F97316",
                    Open = item.PrimaryColorHex,
                    StarPower = item.AccentColorHex,
                },
            };

            var gems = syntheticItem.Gems!;
            var g = ParseHex(gems.Green, Color.FromArgb(255, 34, 197, 94));
            var r = ParseHex(gems.Red, Color.FromArgb(255, 239, 68, 68));
            var y = ParseHex(gems.Yellow, Color.FromArgb(255, 250, 204, 21));
            var b = ParseHex(gems.Blue, Color.FromArgb(255, 59, 130, 246));
            var o = ParseHex(gems.Orange, Color.FromArgb(255, 249, 115, 22));
            var open = ParseHex(gems.Open, Color.FromArgb(255, 168, 85, 247));
            var sp = ParseHex(gems.StarPower, Color.FromArgb(255, 56, 189, 248));

            var cp = new ColorProfile($"[1-of-1] {item.Title}", defaultPreset: false)
            {
                Id = presetId,
            };

            cp.FiveFretGuitar.GreenFret = g;
            cp.FiveFretGuitar.GreenFretInner = g;
            cp.FiveFretGuitar.GreenParticles = g;
            cp.FiveFretGuitar.GreenNote = g;
            cp.FiveFretGuitar.GreenNoteStarPower = sp;

            cp.FiveFretGuitar.RedFret = r;
            cp.FiveFretGuitar.RedFretInner = r;
            cp.FiveFretGuitar.RedParticles = r;
            cp.FiveFretGuitar.RedNote = r;
            cp.FiveFretGuitar.RedNoteStarPower = sp;

            cp.FiveFretGuitar.YellowFret = y;
            cp.FiveFretGuitar.YellowFretInner = y;
            cp.FiveFretGuitar.YellowParticles = y;
            cp.FiveFretGuitar.YellowNote = y;
            cp.FiveFretGuitar.YellowNoteStarPower = sp;

            cp.FiveFretGuitar.BlueFret = b;
            cp.FiveFretGuitar.BlueFretInner = b;
            cp.FiveFretGuitar.BlueParticles = b;
            cp.FiveFretGuitar.BlueNote = b;
            cp.FiveFretGuitar.BlueNoteStarPower = sp;

            cp.FiveFretGuitar.OrangeFret = o;
            cp.FiveFretGuitar.OrangeFretInner = o;
            cp.FiveFretGuitar.OrangeParticles = o;
            cp.FiveFretGuitar.OrangeNote = o;
            cp.FiveFretGuitar.OrangeNoteStarPower = sp;

            cp.FiveFretGuitar.OpenFret = open;
            cp.FiveFretGuitar.OpenFretInner = open;
            cp.FiveFretGuitar.OpenParticles = open;
            cp.FiveFretGuitar.OpenNote = open;
            cp.FiveFretGuitar.OpenNoteStarPower = sp;

            cp.FourLaneDrums.RedDrum = r;
            cp.FourLaneDrums.YellowDrum = y;
            cp.FourLaneDrums.BlueDrum = b;
            cp.FourLaneDrums.GreenDrum = g;
            cp.FourLaneDrums.KickNote = o;
            cp.FourLaneDrums.RedCymbal = r;
            cp.FourLaneDrums.YellowCymbal = y;
            cp.FourLaneDrums.BlueCymbal = b;
            cp.FourLaneDrums.GreenCymbal = g;
            cp.FourLaneDrums.RedDrumStarpower = sp;
            cp.FourLaneDrums.YellowDrumStarpower = sp;
            cp.FourLaneDrums.BlueDrumStarpower = sp;
            cp.FourLaneDrums.GreenDrumStarpower = sp;
            cp.FourLaneDrums.RedCymbalStarpower = sp;
            cp.FourLaneDrums.YellowCymbalStarpower = sp;
            cp.FourLaneDrums.BlueCymbalStarpower = sp;
            cp.FourLaneDrums.GreenCymbalStarpower = sp;
            cp.FourLaneDrums.KickStarpower = sp;

            CustomContentManager.ColorProfiles.AddPreset(cp);
            CustomContentManager.ColorProfiles.SaveAll();
            return cp;
        }

        private static bool ApplyInstrumentToAccount(Guid accountId, ShopItemDefinition item, out string statusMessage)
        {
            statusMessage = string.Empty;
            string? pkg = item.GetEffectiveInstrumentPackage();
            if (string.IsNullOrWhiteSpace(pkg) || !TryGetInstrumentRole(item, out var role))
            {
                statusMessage = $"Shop instrument '{item.Name}' is missing its .yarginst package metadata.";
                return false;
            }

            string? fileName = GetInstalledInstrumentIdentifier(item);
            if (string.IsNullOrWhiteSpace(fileName))
            {
                statusMessage = $"Invalid .yarginst path for '{item.Name}'.";
                return false;
            }

            string destFolder = InstrumentRegistry.InstrumentFolder;
            Directory.CreateDirectory(destFolder);
            string destPath = Path.Combine(destFolder, fileName);

            string? srcPath = ResolveInstrumentSourcePath(pkg!, fileName);
            if (srcPath != null)
            {
                try
                {
                    if (!File.Exists(destPath) || new FileInfo(destPath).Length != new FileInfo(srcPath).Length)
                    {
                        File.Copy(srcPath, destPath, overwrite: true);
                    }
                }
                catch (Exception ex)
                {
                    YargLogger.LogException(ex, $"Failed to install shop instrument '{srcPath}' -> '{destPath}'");
                    statusMessage = $"Could not install 3D instrument '{item.Name}'.";
                    return false;
                }
            }
            else if (!File.Exists(destPath))
            {
                YargLogger.LogWarning($"Shop instrument package missing for '{item.Name}' ({pkg}).");
                statusMessage = $"3D instrument pack '{fileName}' is not installed yet — item remains owned in your locker.";
                return false;
            }

            var customInfo = new CustomInstrumentInfo
            {
                Source = CustomInstrumentSource.LocalFile,
                Identifier = fileName,
            };

            InstrumentRegistry.AssignGlobal(role, customInfo);
            int updated = ApplyPresetToAccountProfiles(accountId, profile =>
            {
                ProfileCustomization.SetInstrument(profile, role, customInfo);
            });

            statusMessage = $"Equipped 3D {role} '{item.Name}' on stage & {updated} rig(s)";
            return true;
        }

        private static string? ResolveInstrumentSourcePath(string rawPackagePath, string fileName)
        {
            string normalized = rawPackagePath.Trim().Replace('/', Path.DirectorySeparatorChar);
            string directStreaming = Path.Combine(PathHelper.StreamingAssetsPath, normalized);
            if (File.Exists(directStreaming)) return directStreaming;

            string customStreaming = Path.Combine(PathHelper.StreamingAssetsPath, "custom", "instruments", fileName);
            if (File.Exists(customStreaming)) return customStreaming;

            string shopArtStreaming = Path.Combine(PathHelper.StreamingAssetsPath, "shop_art", "instruments", fileName);
            if (File.Exists(shopArtStreaming)) return shopArtStreaming;

            return null;
        }

        private static HighwayPreset EnsureHighwayPreset(ShopItemDefinition item)
        {
            Guid presetId = item.GetDeterministicPresetGuid();
            var pal = item.Highway ?? new ShopHighwayPalette();
            bool hasCustomBg = !string.IsNullOrWhiteSpace(pal.BackgroundTexture);
            bool hasCustomSide = !string.IsNullOrWhiteSpace(pal.SideTexture);

            int base2Alpha = pal.Base2Alpha ?? (hasCustomBg ? 255 : 140);
            int patternAlpha = pal.PatternAlpha ?? (hasCustomBg && !hasCustomSide ? 0 : 255);
            int groove2Alpha = pal.Groove2Alpha ?? (hasCustomBg ? 255 : 140);
            int groovePatternAlpha = pal.GroovePatternAlpha ?? (hasCustomBg && !hasCustomSide ? 0 : 255);

            var preset = CustomContentManager.HighwayPresets.GetPresetById(presetId);
            if (preset == null)
            {
                preset = new HighwayPreset($"[Shop] {item.Name}", defaultPreset: false)
                {
                    Id = presetId,
                };
                ApplyHighwayPaletteFields(preset, pal, base2Alpha, patternAlpha, groove2Alpha, groovePatternAlpha);
                // AddPreset writes the preset JSON and populates preset.Path so GetExtraContentFolder() resolves!
                CustomContentManager.HighwayPresets.AddPreset(preset);
            }
            else
            {
                ApplyHighwayPaletteFields(preset, pal, base2Alpha, patternAlpha, groove2Alpha, groovePatternAlpha);
            }

            if (hasCustomBg || hasCustomSide)
            {
                string? extraFolder = preset.GetExtraContentFolder();
                if (!string.IsNullOrEmpty(extraFolder))
                {
                    Directory.CreateDirectory(extraFolder);
                    if (hasCustomBg && TryCopyShopAsset(pal.BackgroundTexture!, Path.Combine(extraFolder, "background.png")))
                    {
                        preset.BackgroundImage = new FileInfo("background.png");
                    }

                    if (hasCustomSide && TryCopyShopAsset(pal.SideTexture!, Path.Combine(extraFolder, "side.png")))
                    {
                        preset.SideImage = new FileInfo("side.png");
                    }
                }
            }

            CustomContentManager.HighwayPresets.SavePresetFile(preset);
            return preset;
        }

        private static void ApplyHighwayPaletteFields(
            HighwayPreset preset,
            ShopHighwayPalette pal,
            int base2Alpha,
            int patternAlpha,
            int groove2Alpha,
            int groovePatternAlpha)
        {
            preset.StarPowerColor = ParseHex(pal.StarPower, Color.FromArgb(255, 255, 152, 0));
            preset.BackgroundBaseColor1 = ParseHex(pal.Base1, Color.FromArgb(255, 15, 15, 15));
            preset.BackgroundBaseColor2 = ParseHex(pal.Base2, Color.FromArgb(base2Alpha, 75, 75, 75), alpha: base2Alpha);
            preset.BackgroundPatternColor = ParseHex(pal.Pattern, Color.FromArgb(patternAlpha, 87, 87, 87), alpha: patternAlpha);
            preset.BackgroundGrooveBaseColor1 = ParseHex(pal.Groove1, Color.FromArgb(255, 0, 9, 51));
            preset.BackgroundGrooveBaseColor2 = ParseHex(pal.Groove2, Color.FromArgb(groove2Alpha, 35, 51, 196), alpha: groove2Alpha);
            preset.BackgroundGroovePatternColor = ParseHex(pal.GroovePattern, Color.FromArgb(groovePatternAlpha, 44, 73, 158), alpha: groovePatternAlpha);
            preset.BaseWaviness = pal.BaseWaviness;
            preset.SideWaviness = pal.SideWaviness;
        }

        private static bool TryCopyShopAsset(string relativeStreamingPath, string destinationPath)
        {
            try
            {
                string srcPath = Path.Combine(PathHelper.StreamingAssetsPath, relativeStreamingPath.Replace('/', Path.DirectorySeparatorChar));
                if (!File.Exists(srcPath))
                {
                    YargLogger.LogWarning($"Shop texture missing at '{srcPath}'.");
                    return false;
                }

                if (!File.Exists(destinationPath) || new FileInfo(destinationPath).Length != new FileInfo(srcPath).Length)
                {
                    File.Copy(srcPath, destinationPath, overwrite: true);
                }
                return true;
            }
            catch (Exception ex)
            {
                YargLogger.LogException(ex, $"Failed to copy shop texture '{relativeStreamingPath}' -> '{destinationPath}'");
                return false;
            }
        }

        private static ColorProfile EnsureColorProfile(ShopItemDefinition item)
        {
            Guid presetId = item.GetDeterministicPresetGuid();
            var existing = CustomContentManager.ColorProfiles.GetPresetById(presetId);
            if (existing != null)
            {
                return existing;
            }

            var gems = item.Gems ?? new ShopGemPalette();
            var g = ParseHex(gems.Green, Color.FromArgb(255, 34, 197, 94));
            var r = ParseHex(gems.Red, Color.FromArgb(255, 239, 68, 68));
            var y = ParseHex(gems.Yellow, Color.FromArgb(255, 250, 204, 21));
            var b = ParseHex(gems.Blue, Color.FromArgb(255, 59, 130, 246));
            var o = ParseHex(gems.Orange, Color.FromArgb(255, 249, 115, 22));
            var open = ParseHex(gems.Open, Color.FromArgb(255, 168, 85, 247));
            var sp = ParseHex(gems.StarPower, Color.FromArgb(255, 56, 189, 248));

            var cp = new ColorProfile($"[Shop] {item.Name}", defaultPreset: false)
            {
                Id = presetId,
            };

            // Five-Fret Guitar / Bass
            cp.FiveFretGuitar.GreenFret = g;
            cp.FiveFretGuitar.GreenFretInner = g;
            cp.FiveFretGuitar.GreenParticles = g;
            cp.FiveFretGuitar.GreenNote = g;
            cp.FiveFretGuitar.GreenNoteStarPower = sp;

            cp.FiveFretGuitar.RedFret = r;
            cp.FiveFretGuitar.RedFretInner = r;
            cp.FiveFretGuitar.RedParticles = r;
            cp.FiveFretGuitar.RedNote = r;
            cp.FiveFretGuitar.RedNoteStarPower = sp;

            cp.FiveFretGuitar.YellowFret = y;
            cp.FiveFretGuitar.YellowFretInner = y;
            cp.FiveFretGuitar.YellowParticles = y;
            cp.FiveFretGuitar.YellowNote = y;
            cp.FiveFretGuitar.YellowNoteStarPower = sp;

            cp.FiveFretGuitar.BlueFret = b;
            cp.FiveFretGuitar.BlueFretInner = b;
            cp.FiveFretGuitar.BlueParticles = b;
            cp.FiveFretGuitar.BlueNote = b;
            cp.FiveFretGuitar.BlueNoteStarPower = sp;

            cp.FiveFretGuitar.OrangeFret = o;
            cp.FiveFretGuitar.OrangeFretInner = o;
            cp.FiveFretGuitar.OrangeParticles = o;
            cp.FiveFretGuitar.OrangeNote = o;
            cp.FiveFretGuitar.OrangeNoteStarPower = sp;

            cp.FiveFretGuitar.OpenFret = open;
            cp.FiveFretGuitar.OpenFretInner = open;
            cp.FiveFretGuitar.OpenParticles = open;
            cp.FiveFretGuitar.OpenNote = open;
            cp.FiveFretGuitar.OpenNoteStarPower = sp;

            // Four-Lane / Pro Drums notes, cymbals & Star Power tint
            cp.FourLaneDrums.RedDrum = r;
            cp.FourLaneDrums.YellowDrum = y;
            cp.FourLaneDrums.BlueDrum = b;
            cp.FourLaneDrums.GreenDrum = g;
            cp.FourLaneDrums.KickNote = o;
            cp.FourLaneDrums.RedCymbal = r;
            cp.FourLaneDrums.YellowCymbal = y;
            cp.FourLaneDrums.BlueCymbal = b;
            cp.FourLaneDrums.GreenCymbal = g;
            cp.FourLaneDrums.RedDrumStarpower = sp;
            cp.FourLaneDrums.YellowDrumStarpower = sp;
            cp.FourLaneDrums.BlueDrumStarpower = sp;
            cp.FourLaneDrums.GreenDrumStarpower = sp;
            cp.FourLaneDrums.RedCymbalStarpower = sp;
            cp.FourLaneDrums.YellowCymbalStarpower = sp;
            cp.FourLaneDrums.BlueCymbalStarpower = sp;
            cp.FourLaneDrums.GreenCymbalStarpower = sp;
            cp.FourLaneDrums.KickStarpower = sp;

            CustomContentManager.ColorProfiles.AddPreset(cp);
            CustomContentManager.ColorProfiles.SaveAll();
            return cp;
        }

        private static int ApplyPresetToAccountProfiles(Guid accountId, Action<YargProfile> mutator)
        {
            // Persist cosmetics directly on the human PlayerAccountRecord so they follow the Player
            // across any Hardware Rig they pick up (even if 0 rigs are currently linked or seated).
            var acc = AccountContainer.GetAccount(accountId);
            if (acc != null)
            {
                var scratch = new YargProfile
                {
                    HighwayPreset = Guid.TryParse(acc.HighwayPresetId, out var hp) ? hp : HighwayPreset.Default.Id,
                    ColorProfile = Guid.TryParse(acc.ColorProfileId, out var cp) ? cp : ColorProfile.Default.Id,
                    CameraPreset = Guid.TryParse(acc.CameraPresetId, out var cam) ? cam : CameraPreset.Default.Id,
                    EnginePreset = Guid.TryParse(acc.EnginePresetId, out var eng) ? eng : Guid.Empty,
                    ThemePreset = Guid.TryParse(acc.ThemePresetId, out var th) ? th : Guid.Empty,
                    RockMeterPreset = Guid.TryParse(acc.RockMeterPresetId, out var rm) ? rm : RockMeterPreset.Normal.Id,
                    CustomCharacter = string.IsNullOrWhiteSpace(acc.CustomCharacter) ? null : acc.CustomCharacter,
                    CustomInstruments = !string.IsNullOrWhiteSpace(acc.CustomInstrumentsJson)
                        ? Newtonsoft.Json.JsonConvert.DeserializeObject<Dictionary<string, string>>(acc.CustomInstrumentsJson)
                        : null,
                };
                mutator(scratch);
                AccountContainer.UpdateAccountFeelAndPresets(accountId, a =>
                {
                    a.HighwayPresetId = scratch.HighwayPreset == Guid.Empty ? string.Empty : scratch.HighwayPreset.ToString("D");
                    a.ColorProfileId = scratch.ColorProfile == Guid.Empty ? string.Empty : scratch.ColorProfile.ToString("D");
                    a.CameraPresetId = scratch.CameraPreset == Guid.Empty ? string.Empty : scratch.CameraPreset.ToString("D");
                    a.EnginePresetId = scratch.EnginePreset == Guid.Empty ? string.Empty : scratch.EnginePreset.ToString("D");
                    a.ThemePresetId = scratch.ThemePreset == Guid.Empty ? string.Empty : scratch.ThemePreset.ToString("D");
                    a.RockMeterPresetId = scratch.RockMeterPreset == Guid.Empty ? string.Empty : scratch.RockMeterPreset.ToString("D");
                    a.CustomCharacter = scratch.CustomCharacter ?? string.Empty;
                    a.CustomInstrumentsJson = scratch.CustomInstruments != null && scratch.CustomInstruments.Count > 0
                        ? Newtonsoft.Json.JsonConvert.SerializeObject(scratch.CustomInstruments, Newtonsoft.Json.Formatting.None)
                        : string.Empty;
                });
            }

            var targets = new HashSet<YargProfile>();

            // Include every seated player currently acting as this PlayerAccount (handles couch co-op overrides!)
            foreach (var player in PlayerContainer.Players)
            {
                if (player.Profile.IsBot)
                {
                    continue;
                }

                if (AccountContainer.GetActiveAccountId(player.Profile.Id) == accountId)
                {
                    targets.Add(player.Profile);
                }
            }

            // Also include all profiles permanently linked to this PlayerAccount (when not overridden by Guest/another Player)
            foreach (var profile in PlayerContainer.Profiles)
            {
                if (profile.IsBot)
                {
                    continue;
                }

                if (AccountContainer.GetDefaultAccountId(profile.Id) == accountId &&
                    !AccountContainer.HasSessionOverride(profile.Id))
                {
                    targets.Add(profile);
                }
            }

            foreach (var profile in targets)
            {
                mutator(profile);
                var activePlayer = PlayerContainer.GetPlayerFromProfile(profile);
                activePlayer?.RefreshPresets();
            }

            if (targets.Count > 0)
            {
                PlayerContainer.SaveProfiles();
            }

            return targets.Count;
        }

        private static Color ParseHex(string? hex, Color fallback, int alpha = 255)
        {
            if (hex == null || string.IsNullOrWhiteSpace(hex))
            {
                return fallback;
            }

            string clean = hex.Trim().TrimStart('#');
            if (clean.Length == 6 &&
                int.TryParse(clean.Substring(0, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int r) &&
                int.TryParse(clean.Substring(2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int g) &&
                int.TryParse(clean.Substring(4, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int b))
            {
                return Color.FromArgb(Math.Clamp(alpha, 0, 255), r, g, b);
            }

            return fallback;
        }
    }
}
