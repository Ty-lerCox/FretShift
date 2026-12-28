#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using YARG.Accounts;
using YARG.Core.Game;
using YARG.Player;
using YARG.Settings.Customization;

namespace YARG.Tour
{
    /// <summary>
    /// Applies purchased Gear Shop cosmetics directly to YARG's live <see cref="CustomContentManager"/>
    /// (<see cref="HighwayPreset"/>, <see cref="ColorProfile"/>) and linked/active <see cref="YargProfile"/> rigs.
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
                var preset = EnsureHighwayPreset(item);
                int updated = ApplyPresetToAccountProfiles(accountId, profile => profile.HighwayPreset = preset.Id);
                statusMessage = $"Equipped highway '{item.Name}' on {updated} rig(s)";
                return true;
            }

            if (string.Equals(item.Category, "ColorProfile", StringComparison.OrdinalIgnoreCase))
            {
                var profilePreset = EnsureColorProfile(item);
                int updated = ApplyPresetToAccountProfiles(accountId, profile => profile.ColorProfile = profilePreset.Id);
                statusMessage = $"Equipped gem palette '{item.Name}' on {updated} rig(s)";
                return true;
            }

            return false;
        }

        public static void ResetAccountCosmeticsToDefault(Guid accountId)
        {
            ApplyPresetToAccountProfiles(accountId, profile =>
            {
                profile.HighwayPreset = HighwayPreset.Default.Id;
                profile.ColorProfile = ColorProfile.Default.Id;
            });
        }

        private static HighwayPreset EnsureHighwayPreset(ShopItemDefinition item)
        {
            Guid presetId = item.GetDeterministicPresetGuid();
            var existing = CustomContentManager.HighwayPresets.GetPresetById(presetId);
            if (existing != null)
            {
                return existing;
            }

            var pal = item.Highway ?? new ShopHighwayPalette();
            var preset = new HighwayPreset($"[Shop] {item.Name}", defaultPreset: false)
            {
                Id = presetId,
                StarPowerColor = ParseHex(pal.StarPower, Color.FromArgb(255, 255, 152, 0)),
                BackgroundBaseColor1 = ParseHex(pal.Base1, Color.FromArgb(255, 15, 15, 15)),
                BackgroundBaseColor2 = ParseHex(pal.Base2, Color.FromArgb(140, 75, 75, 75), alpha: 140),
                BackgroundPatternColor = ParseHex(pal.Pattern, Color.FromArgb(255, 87, 87, 87)),
                BackgroundGrooveBaseColor1 = ParseHex(pal.Groove1, Color.FromArgb(255, 0, 9, 51)),
                BackgroundGrooveBaseColor2 = ParseHex(pal.Groove2, Color.FromArgb(140, 35, 51, 196), alpha: 140),
                BackgroundGroovePatternColor = ParseHex(pal.GroovePattern, Color.FromArgb(255, 44, 73, 158)),
                BaseWaviness = pal.BaseWaviness,
                SideWaviness = pal.SideWaviness,
            };

            CustomContentManager.HighwayPresets.AddPreset(preset);
            CustomContentManager.HighwayPresets.SaveAll();
            return preset;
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

            // Also include all profiles permanently linked to this PlayerAccount
            foreach (var profile in PlayerContainer.Profiles)
            {
                if (profile.IsBot)
                {
                    continue;
                }

                if (AccountContainer.GetDefaultAccountId(profile.Id) == accountId)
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
