#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using YARG.Core.Audio;
using YARG.Localization;
using YARG.Settings;
using YARG.Settings.Metadata;
using YARG.Settings.Types;

namespace YARG.UI.Material10Ft.Settings
{
    public enum SettingsPreviewMode
    {
        None,
        TrackPreview,
        PresetInfo,
        DmxChannelMap,
    }

    public enum SettingsEntryKind
    {
        Setting,
        ButtonRow,
        HeroCalibrator,
        HideYargStockSongs,
        RealGuitarStringColorsStrip,
        VocalMicQuickBind,
        VocalRangeQuickSet,
        SoftwareUpdateCheck,
    }

    public enum SettingsButtonSafety
    {
        SafeImmediate,
        MutatesSettings,
        OpensPopover,
        OpensFileBrowser,
        OpensOsFolder,
        LeavesScene,
        DestructiveConfirm,
    }

    public sealed class SettingsSubTabDef
    {
        public string Id = string.Empty;
        public string Label = string.Empty;
        public string SourceTabName = string.Empty;
        public string SourceHeaderName = string.Empty;
        public bool IsSongFoldersSection;
        public bool IsPresetsSection;
        public int PresetFamilyIndex = -1;
        public bool IsIgnoredDevicesSection;
        public bool IsToastHistorySection;
        public SettingsPreviewMode PreviewMode = SettingsPreviewMode.None;
        public readonly List<SettingsCatalogEntry> Entries = new();
    }

    public sealed class SettingsCategoryDef
    {
        public int Index;
        public string Id = string.Empty;
        public string Label = string.Empty;
        public string ScreenCode = string.Empty;
        public Color GlowAccent = MaterialTokens.Cyan;
        public readonly List<SettingsSubTabDef> SubTabs = new();
    }

    public sealed class SettingsCatalogEntry
    {
        public string Key = string.Empty;
        public SettingsEntryKind Kind;
        public int CategoryIndex;
        public int SubTabIndex;
        public string CategoryLabel = string.Empty;
        public string SubTabLabel = string.Empty;
        public string SourceTabName = string.Empty;
        public string SourceHeaderName = string.Empty;
        public string DisplayName = string.Empty;
        public string Description = string.Empty;
        public string SearchHaystack = string.Empty;
        public ISettingType? Setting;
        public object? DefaultValueSnapshot;
        public string[]? ButtonNames;
        public Func<bool>? VisibleWhen;

        public bool IsVisible => VisibleWhen == null || VisibleWhen();
    }

    /// <summary>
    /// Cached, reflection-free-at-runtime metadata catalog that maps 100% of <see cref="SettingsManager.AllSettingsTabs"/>
    /// (~170+ settings &amp; actions across all 11 native tabs) into the Stitch-approved 8-category 10-Foot Settings suite (11A-11G).
    /// Built once on first open; category &amp; sub-tab switches perform zero reflection and zero allocations.
    /// </summary>
    public static class Settings10FtCatalog
    {
        public const int CAT_GENERAL = 0;
        public const int CAT_SONGS = 1;
        public const int CAT_SOUND = 2;
        public const int CAT_GRAPHICS = 3;
        public const int CAT_PRESETS = 4;
        public const int CAT_LIGHTING = 5;
        public const int CAT_DEVICES = 6;
        public const int CAT_ADVANCED = 7;

        private static bool _built;
        private static readonly List<SettingsCategoryDef> _categories = new();
        private static readonly List<SettingsCatalogEntry> _allEntries = new();
        private static readonly Dictionary<string, SettingsCatalogEntry> _entryByKey = new(StringComparer.Ordinal);
        private static readonly Dictionary<string, (int CatIdx, int SubIdx)> _nativeTabRouting = new(StringComparer.OrdinalIgnoreCase);

        public static IReadOnlyList<SettingsCategoryDef> Categories
        {
            get
            {
                EnsureBuilt();
                return _categories;
            }
        }

        public static IReadOnlyList<SettingsCatalogEntry> AllEntries
        {
            get
            {
                EnsureBuilt();
                return _allEntries;
            }
        }

        public static void Invalidate()
        {
            _built = false;
            _categories.Clear();
            _allEntries.Clear();
            _entryByKey.Clear();
            _nativeTabRouting.Clear();
        }

        public static void EnsureBuilt()
        {
            if (_built && _categories.Count > 0)
            {
                return;
            }

            _categories.Clear();
            _allEntries.Clear();
            _entryByKey.Clear();
            _nativeTabRouting.Clear();

            // Capture fresh default values from a clean SettingContainer instance so [YELLOW] Reset is exact.
            var defaults = new SettingsManager.SettingContainer();

            // 1. Define the 8 Stitch-approved Categories & their Sub-Tabs
            var cGeneral = CreateCategory(CAT_GENERAL, "General", "Calibration & General", "11A", MaterialTokens.Cyan);
            AddSubTab(cGeneral, "Calibration", "Calibration", "General", "Calibration");
            AddSubTab(cGeneral, "OffsetCalibration", "Song Offset", "General", "OffsetCalibration");
            AddSubTab(cGeneral, "Venues", "Venues", "General", "Venues");
            AddSubTab(cGeneral, "Gameplay", "Gameplay", "General", "Gameplay");
            AddSubTab(cGeneral, "StatusBar", "Status Bar", "General", "StatusBar");
            AddSubTab(cGeneral, "Other", "System", "General", "Other");

            var cSongs = CreateCategory(CAT_SONGS, "SongManager", "Song Folders & Library", "11B", MaterialTokens.Cyan);
            var stFolders = AddSubTab(cSongs, "SongFolders", "Song Folders", "SongManager", "SongFolders");
            stFolders.IsSongFoldersSection = true;
            AddSubTab(cSongs, "ScanningOptions", "Scanning", "SongManager", "ScanningOptions");
            AddSubTab(cSongs, "LibraryDisplay", "Library Display", "SongManager", "LibraryDisplay");
            AddSubTab(cSongs, "SortingAndFiltering", "Sorting & Filters", "SongManager", "SortingAndFiltering");
            AddSubTab(cSongs, "PlayAShow", "Play-a-Show", "SongManager", "PlayAShow");

            var cSound = CreateCategory(CAT_SOUND, "Sound", "Sound & Real Guitar", "11C", MaterialTokens.Emerald);
            AddSubTab(cSound, "OutputConfiguration", "Output & ASIO", "Experimental", "OutputConfiguration");
            AddSubTab(cSound, "Volume", "Mixer", "Sound", "Volume");
            AddSubTab(cSound, "Input", "Input & Mic", "Sound", "Input");
            AddSubTab(cSound, "RealGuitarHighway", "Gtr Highway", "Sound", "RealGuitarHighway");
            AddSubTab(cSound, "Gameplay", "Gameplay SFX", "Sound", "Gameplay");
            AddSubTab(cSound, "CrowdFX", "Crowd FX", "Sound", "CrowdFX");
            AddSubTab(cSound, "Other", "Other", "Sound", "Other");

            var cGraphics = CreateCategory(CAT_GRAPHICS, "Graphics", "Display & Graphics", "11D", MaterialTokens.Cyan);
            AddSubTab(cGraphics, "Display", "Display & Video", "Graphics", "Display", SettingsPreviewMode.TrackPreview);
            AddSubTab(cGraphics, "Visuals", "Visuals & Venues", "Graphics", "Visuals", SettingsPreviewMode.TrackPreview);
            AddSubTab(cGraphics, "Gameplay", "Gameplay Track", "Graphics", "Gameplay", SettingsPreviewMode.TrackPreview);
            AddSubTab(cGraphics, "HUD", "HUD Elements", "Graphics", "HUD", SettingsPreviewMode.TrackPreview);

            var cPresets = CreateCategory(CAT_PRESETS, "Presets", "Presets & Themes", "11E", MaterialTokens.Gold);
            AddPresetSubTab(cPresets, "Camera", "Camera", 0, SettingsPreviewMode.TrackPreview);
            AddPresetSubTab(cPresets, "ColorProfile", "Color Profile", 1, SettingsPreviewMode.TrackPreview);
            AddPresetSubTab(cPresets, "Engine", "Engine", 2, SettingsPreviewMode.PresetInfo);
            AddPresetSubTab(cPresets, "Highway", "Highway", 3, SettingsPreviewMode.TrackPreview);
            AddPresetSubTab(cPresets, "RockMeter", "Rock Meter", 4, SettingsPreviewMode.PresetInfo);
            AddPresetSubTab(cPresets, "Career", "Career Lists", 5, SettingsPreviewMode.PresetInfo);

            var cLighting = CreateCategory(CAT_LIGHTING, "LightingPeripherals", "Lighting & DMX", "11F", MaterialTokens.Amber);
            AddSubTab(cLighting, "LightingGeneral", "Lighting General", "LightingPeripherals", "LightingGeneral", SettingsPreviewMode.DmxChannelMap);
            AddSubTab(cLighting, "StageKitDMXChannels", "StageKit Channels", "LightingPeripherals", "StageKitDMXChannels", SettingsPreviewMode.DmxChannelMap);
            AddSubTab(cLighting, "AdvancedDMXChannels", "Advanced DMX", "LightingPeripherals", "AdvancedDMXChannels", SettingsPreviewMode.DmxChannelMap);
            AddSubTab(cLighting, "AdvancedDMXSettings", "Network & FPS", "LightingPeripherals", "AdvancedDMXSettings", SettingsPreviewMode.DmxChannelMap);
            AddSubTab(cLighting, "RB3E", "RB3E Broadcast", "LightingPeripherals", "RB3E", SettingsPreviewMode.DmxChannelMap);

            var cDevices = CreateCategory(CAT_DEVICES, "IgnoredDevices", "Devices & Input", "11H", MaterialTokens.Blue);
            var stIgnored = AddSubTab(cDevices, "IgnoredDevices", "Ignored Devices", "IgnoredDevices", "IgnoredDevices");
            stIgnored.IsIgnoredDevicesSection = true;
            AddSubTab(cDevices, "InputQuick", "Input & Polling", "Devices", "InputQuick");

            var cAdvanced = CreateCategory(CAT_ADVANCED, "FileManagement", "Files, Logs & Advanced", "11G", MaterialTokens.Blue);
            AddSubTab(cAdvanced, "FileManagement", "File Management", "FileManagement", "ExportSongs");
            AddSubTab(cAdvanced, "Experimental", "Experimental & Accessibility", "Experimental", "Other");
            var stToast = AddSubTab(cAdvanced, "ToastHistory", "Toast History", "ToastHistory", "ToastHistory");
            stToast.IsToastHistorySection = true;
            AddSubTab(cAdvanced, "Debug", "Debug & Logging", "Debug", "Debug");

            // Native tab name routing map (so SelectTabByName("Graphics"), "SongManager", "Debug", etc. always land cleanly)
            _nativeTabRouting["General"] = (CAT_GENERAL, 0);
            _nativeTabRouting["SongManager"] = (CAT_SONGS, 0);
            _nativeTabRouting["Sound"] = (CAT_SOUND, 2); // Real Guitar & Input
            _nativeTabRouting["Graphics"] = (CAT_GRAPHICS, 0);
            _nativeTabRouting["Presets"] = (CAT_PRESETS, 2); // Engine
            _nativeTabRouting["LightingPeripherals"] = (CAT_LIGHTING, 0);
            _nativeTabRouting["IgnoredDevices"] = (CAT_DEVICES, 0);
            _nativeTabRouting["FileManagement"] = (CAT_ADVANCED, 0);
            _nativeTabRouting["Experimental"] = (CAT_ADVANCED, 1);
            _nativeTabRouting["ToastHistory"] = (CAT_ADVANCED, 2);
            _nativeTabRouting["Debug"] = (CAT_ADVANCED, 3);
            // Friendly aliases
            _nativeTabRouting["Audio"] = (CAT_SOUND, 0);
            _nativeTabRouting["Video"] = (CAT_GRAPHICS, 0);
            _nativeTabRouting["Gameplay"] = (CAT_GENERAL, 3);
            _nativeTabRouting["Songs"] = (CAT_SONGS, 0);

            // 2. Auto-ingest EVERY MetadataTab / FieldMetadata / ButtonRowMetadata from SettingsManager.AllSettingsTabs
            foreach (var tab in SettingsManager.AllSettingsTabs)
            {
                if (tab is not MetadataTab metaTab)
                {
                    continue;
                }

                string currentHeader = string.Empty;
                foreach (var meta in metaTab.Settings)
                {
                    if (meta is HeaderMetadata header)
                    {
                        currentHeader = header.HeaderName;
                        continue;
                    }

                    var (targetCat, targetSub) = ResolveTargetSubTab(tab.Name, currentHeader);

                    if (meta is FieldMetadata field)
                    {
                        var setting = SettingsManager.GetSettingByName(field.FieldName);
                        if (setting == null)
                        {
                            continue;
                        }

                        var defaultVal = GetDefaultValueSnapshot(defaults, field.FieldName);
                        string title = ResolveSettingName(field.FieldName);
                        string desc = ResolveSettingDescription(field.FieldName, title);

                        var entry = new SettingsCatalogEntry
                        {
                            Key = field.FieldName,
                            Kind = SettingsEntryKind.Setting,
                            CategoryIndex = targetCat.Index,
                            SubTabIndex = targetCat.SubTabs.IndexOf(targetSub),
                            CategoryLabel = targetCat.Label,
                            SubTabLabel = targetSub.Label,
                            SourceTabName = tab.Name,
                            SourceHeaderName = currentHeader,
                            DisplayName = title,
                            Description = desc,
                            Setting = setting,
                            DefaultValueSnapshot = defaultVal,
                            VisibleWhen = () => field.IsVisible,
                            SearchHaystack = BuildHaystack(title, desc, field.FieldName, targetCat.Label, targetSub.Label, tab.Name, currentHeader),
                        };

                        AddEntry(targetSub, entry);
                    }
                    else if (meta is ButtonRowMetadata btnRow)
                    {
                        bool isCalibrator = btnRow.Buttons.Length == 1 &&
                            string.Equals(btnRow.Buttons[0], nameof(SettingsManager.Settings.OpenCalibrator), StringComparison.Ordinal);

                        string key = "Btn:" + string.Join("+", btnRow.Buttons);
                        string title = isCalibrator
                            ? "Interactive A/V Calibrator"
                            : ResolveButtonRowTitle(btnRow.Buttons, currentHeader);
                        string desc = isCalibrator
                            ? "Launch the interactive audio & video latency calibrator to dial in strikeline sync."
                            : ResolveButtonRowDescription(btnRow.Buttons, currentHeader);

                        var entry = new SettingsCatalogEntry
                        {
                            Key = key,
                            Kind = isCalibrator ? SettingsEntryKind.HeroCalibrator : SettingsEntryKind.ButtonRow,
                            CategoryIndex = targetCat.Index,
                            SubTabIndex = targetCat.SubTabs.IndexOf(targetSub),
                            CategoryLabel = targetCat.Label,
                            SubTabLabel = targetSub.Label,
                            SourceTabName = tab.Name,
                            SourceHeaderName = currentHeader,
                            DisplayName = title,
                            Description = desc,
                            ButtonNames = btnRow.Buttons,
                            VisibleWhen = () => btnRow.IsVisible,
                            SearchHaystack = BuildHaystack(title, desc, string.Join(" ", btnRow.Buttons), targetCat.Label, targetSub.Label, tab.Name, currentHeader),
                        };

                        AddEntry(targetSub, entry);
                    }
                }
            }

            // 3. Inject custom FretShift 10-Foot convenience entries where Stitch 11B / 11C / Devices spec includes them
            //    a) "Hide Upstream YARG Stock Songs" in Song Folders -> Scanning (and mirrored on Song Folders quick section)
            var scanningSub = cSongs.SubTabs[1];
            AddEntry(scanningSub, new SettingsCatalogEntry
            {
                Key = "FretShift:HideYargStockSongs",
                Kind = SettingsEntryKind.HideYargStockSongs,
                CategoryIndex = CAT_SONGS,
                SubTabIndex = 1,
                CategoryLabel = cSongs.Label,
                SubTabLabel = scanningSub.Label,
                SourceTabName = "SongManager",
                SourceHeaderName = "ScanningOptions",
                DisplayName = "Hide Upstream YARG Stock Songs",
                Description = "Keeps Quickplay and Classic Band Tours 100% classic and custom tracks.",
                DefaultValueSnapshot = true,
                SearchHaystack = BuildHaystack("Hide Upstream YARG Stock Songs", "classic custom songs filter hide stock", "HideYargStockSongs", cSongs.Label, scanningSub.Label, "SongManager", "ScanningOptions"),
            }, insertAt: 0);

            //    b) Vocal Microphone Quick-Bind & Saved Vocal Range in Sound -> Input & Mic (11C)
            var soundInputSub = cSound.SubTabs[2];
            AddEntry(soundInputSub, new SettingsCatalogEntry
            {
                Key = "FretShift:VocalMicQuickBind",
                Kind = SettingsEntryKind.VocalMicQuickBind,
                CategoryIndex = CAT_SOUND,
                SubTabIndex = 2,
                CategoryLabel = cSound.Label,
                SubTabLabel = soundInputSub.Label,
                SourceTabName = "Sound",
                SourceHeaderName = "Input",
                DisplayName = "Vocal Microphone (Quick-Bind)",
                Description = "View bound vocal microphone(s) and assign any connected USB or audio-interface mic in 1 click.",
                SearchHaystack = BuildHaystack("Vocal Microphone Quick-Bind", "vocals mic input focusrite usb bind microphone", "VocalMicQuickBind", cSound.Label, soundInputSub.Label, "Sound", "Input"),
            }, insertAt: 0);

            AddEntry(soundInputSub, new SettingsCatalogEntry
            {
                Key = "FretShift:VocalRange",
                Kind = SettingsEntryKind.VocalRangeQuickSet,
                CategoryIndex = CAT_SOUND,
                SubTabIndex = 2,
                CategoryLabel = cSound.Label,
                SubTabLabel = soundInputSub.Label,
                SourceTabName = "Sound",
                SourceHeaderName = "Input",
                DisplayName = "My Vocal Range (Auto-Fit)",
                Description = "Saved per Player Account for 1-Click Auto-Fit My Voice in Pre-Song Lobby.",
                SearchHaystack = BuildHaystack("My Vocal Range Auto-Fit", "vocals range singer bass baritone baritenor tenor alto soprano transpose autofit key", "VocalRange", cSound.Label, soundInputSub.Label, "Sound", "Input"),
            }, insertAt: 1);

            //    c) FretShift Version & 1-Click Delta Auto-Update entry in General -> System (11A)
            var systemSub = cGeneral.SubTabs[5];
            AddEntry(systemSub, new SettingsCatalogEntry
            {
                Key = "FretShift:SoftwareUpdateCheck",
                Kind = SettingsEntryKind.SoftwareUpdateCheck,
                CategoryIndex = CAT_GENERAL,
                SubTabIndex = 5,
                CategoryLabel = cGeneral.Label,
                SubTabLabel = systemSub.Label,
                SourceTabName = "General",
                SourceHeaderName = "Other",
                DisplayName = "FretShift Version & Updates",
                Description = "View installed FretShift version and check fretshift.web.app for 1-click delta updates.",
                SearchHaystack = BuildHaystack("FretShift Version & Updates", "check for updates auto updater patch release notes version about system", "SoftwareUpdateCheck", cGeneral.Label, systemSub.Label, "General", "Other"),
            }, insertAt: 0);

            //    d) Quick-access Input & Polling references in Devices & Input -> Input & Polling
            var inputQuickSub = cDevices.SubTabs[1];
            AddReferenceMirror(inputQuickSub, nameof(SettingsManager.Settings.InputPollingFrequency), defaults);
            AddReferenceMirror(inputQuickSub, nameof(SettingsManager.Settings.PauseOnDeviceDisconnect), defaults);
            AddReferenceMirror(inputQuickSub, nameof(SettingsManager.Settings.InputDeviceLogging), defaults);

            _built = true;
        }

        private static void AddReferenceMirror(SettingsSubTabDef subTab, string fieldName, SettingsManager.SettingContainer defaults)
        {
            var setting = SettingsManager.GetSettingByName(fieldName);
            if (setting == null)
            {
                return;
            }

            string title = ResolveSettingName(fieldName);
            string desc = ResolveSettingDescription(fieldName, title);
            var cat = _categories[CAT_DEVICES];
            var entry = new SettingsCatalogEntry
            {
                Key = $"Mirror:{fieldName}",
                Kind = SettingsEntryKind.Setting,
                CategoryIndex = CAT_DEVICES,
                SubTabIndex = cat.SubTabs.IndexOf(subTab),
                CategoryLabel = cat.Label,
                SubTabLabel = subTab.Label,
                SourceTabName = "Devices",
                SourceHeaderName = "InputQuick",
                DisplayName = title,
                Description = desc,
                Setting = setting,
                DefaultValueSnapshot = GetDefaultValueSnapshot(defaults, fieldName),
                SearchHaystack = string.Empty, // Don't duplicate in Global Search
            };
            subTab.Entries.Add(entry);
        }

        public static (int CategoryIndex, int SubTabIndex) ResolveNativeTab(string? tabName)
        {
            EnsureBuilt();
            if (!string.IsNullOrWhiteSpace(tabName) && _nativeTabRouting.TryGetValue(tabName!, out var match))
            {
                return match;
            }

            return (CAT_GENERAL, 0);
        }

        public static bool TryFindEntryByKey(string key, out SettingsCatalogEntry entry)
        {
            EnsureBuilt();
            return _entryByKey.TryGetValue(key, out entry!);
        }

        public static void Search(string query, List<SettingsCatalogEntry> results, int maxResults = 60)
        {
            EnsureBuilt();
            results.Clear();
            if (string.IsNullOrWhiteSpace(query))
            {
                return;
            }

            string[] terms = query.Trim().ToLowerInvariant().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (terms.Length == 0)
            {
                return;
            }

            for (int i = 0; i < _allEntries.Count; i++)
            {
                var entry = _allEntries[i];
                if (!entry.IsVisible || string.IsNullOrEmpty(entry.SearchHaystack))
                {
                    continue;
                }

                bool allMatch = true;
                for (int t = 0; t < terms.Length; t++)
                {
                    if (entry.SearchHaystack.IndexOf(terms[t], StringComparison.Ordinal) < 0)
                    {
                        allMatch = false;
                        break;
                    }
                }

                if (allMatch)
                {
                    results.Add(entry);
                    if (results.Count >= maxResults)
                    {
                        break;
                    }
                }
            }
        }

        /// <summary>
        /// Programmatic 100% parity verifier: enumerates EVERY Tab, FieldMetadata, and ButtonRowMetadata
        /// in <see cref="SettingsManager.AllSettingsTabs"/> and reports any orphaned items.
        /// </summary>
        public static bool VerifyParity(out int totalNativeItems, out int mappedItems, out List<string> orphaned)
        {
            EnsureBuilt();
            orphaned = new List<string>();
            totalNativeItems = 0;
            mappedItems = 0;

            var mappedFieldNames = new HashSet<string>(StringComparer.Ordinal);
            var mappedButtonNames = new HashSet<string>(StringComparer.Ordinal);

            foreach (var cat in _categories)
            {
                foreach (var sub in cat.SubTabs)
                {
                    foreach (var e in sub.Entries)
                    {
                        if (e.Kind == SettingsEntryKind.Setting && !e.Key.StartsWith("Mirror:", StringComparison.Ordinal))
                        {
                            mappedFieldNames.Add(e.Key);
                        }
                        else if (e.ButtonNames != null)
                        {
                            foreach (var b in e.ButtonNames)
                            {
                                mappedButtonNames.Add(b);
                            }
                        }
                    }
                }
            }

            // Verify every single MetadataTab field & button
            foreach (var tab in SettingsManager.AllSettingsTabs)
            {
                if (tab is MetadataTab metaTab)
                {
                    foreach (var meta in metaTab.Settings)
                    {
                        if (meta is FieldMetadata field)
                        {
                            totalNativeItems++;
                            if (mappedFieldNames.Contains(field.FieldName))
                            {
                                mappedItems++;
                            }
                            else
                            {
                                orphaned.Add($"Field:{tab.Name}.{field.FieldName}");
                            }
                        }
                        else if (meta is ButtonRowMetadata btnRow)
                        {
                            foreach (var btn in btnRow.Buttons)
                            {
                                totalNativeItems++;
                                if (mappedButtonNames.Contains(btn))
                                {
                                    mappedItems++;
                                }
                                else
                                {
                                    orphaned.Add($"Button:{tab.Name}.{btn}");
                                }
                            }
                        }
                    }
                }

                // Verify special tabs are explicitly hosted by dedicated sections
                if (tab is SongManagerTab)
                {
                    totalNativeItems++;
                    if (_categories.Any(c => c.SubTabs.Any(s => s.IsSongFoldersSection))) mappedItems++;
                    else orphaned.Add("SpecialTab:SongManagerTab");
                }
                else if (tab is PresetsTab)
                {
                    totalNativeItems++;
                    int presetFamilyCount = _categories[CAT_PRESETS].SubTabs.Count(s => s.IsPresetsSection);
                    if (presetFamilyCount == 6) mappedItems++;
                    else orphaned.Add($"SpecialTab:PresetsTab({presetFamilyCount}/6)");
                }
                else if (tab is ToastHistoryTab)
                {
                    totalNativeItems++;
                    if (_categories.Any(c => c.SubTabs.Any(s => s.IsToastHistorySection))) mappedItems++;
                    else orphaned.Add("SpecialTab:ToastHistoryTab");
                }
                else if (tab is IgnoredDevicesTab)
                {
                    totalNativeItems++;
                    if (_categories.Any(c => c.SubTabs.Any(s => s.IsIgnoredDevicesSection))) mappedItems++;
                    else orphaned.Add("SpecialTab:IgnoredDevicesTab");
                }
                else if (tab is AllSettingsTab)
                {
                    totalNativeItems++;
                    mappedItems++; // Global Search is built directly into Settings10FtScreen topbar
                }
            }

            return orphaned.Count == 0;
        }

        public static SettingsButtonSafety ClassifyButtonSafety(string buttonName)
        {
            return buttonName switch
            {
                nameof(SettingsManager.Settings.OpenCalibrator) => SettingsButtonSafety.LeavesScene,
                nameof(SettingsManager.Settings.OpenVenueFolder) or
                nameof(SettingsManager.Settings.OpenPersistentDataPath) or
                nameof(SettingsManager.Settings.OpenExecutablePath) or
                nameof(SettingsManager.Settings.OpenAsioControlPanel) => SettingsButtonSafety.OpensOsFolder,
                nameof(SettingsManager.Settings.ExportSongsJson) or
                nameof(SettingsManager.Settings.ExportSongsText) or
                nameof(SettingsManager.Settings.ExportSongsCsv) or
                nameof(SettingsManager.Settings.ExportSongsWeb) => SettingsButtonSafety.OpensFileBrowser,
                nameof(SettingsManager.Settings.RemoveRemoteContent) => SettingsButtonSafety.DestructiveConfirm,
                nameof(SettingsManager.Settings.ResetRealGuitarStringColors) or
                nameof(SettingsManager.Settings.RescanRealGuitarInputs) => SettingsButtonSafety.MutatesSettings,
                nameof(SettingsManager.Settings.OpenRealGuitarCapoLab) => SettingsButtonSafety.SafeImmediate,
                _ => SettingsButtonSafety.SafeImmediate,
            };
        }

        public static string ResolveButtonLabel(string buttonName)
        {
            if (LocalizationManager.TryGetLocalizedKey($"Settings.Button.{buttonName}", out string localized) &&
                !string.IsNullOrWhiteSpace(localized))
            {
                return localized;
            }

            return SplitPascalCase(buttonName);
        }

        public static string ResolveSettingName(string fieldName)
        {
            if (LocalizationManager.TryGetLocalizedKey($"Settings.Setting.{fieldName}.Name", out string localized) &&
                !string.IsNullOrWhiteSpace(localized))
            {
                return localized.Replace('\n', ' ').Trim();
            }

            return fieldName switch
            {
                nameof(SettingsManager.Settings.MenuMusicEnabled) => "Main Menu Background Music",
                nameof(SettingsManager.Settings.RealGuitarSmartCapoSubtraction) => "Move Physical Capo on Key Shift",
                nameof(SettingsManager.Settings.RealGuitarCapoRelativeFrets) => "Capo-Relative Fret Numbers",
                nameof(SettingsManager.Settings.VocalTrackPosition) => "Vocal Track Position",
                _ => SplitPascalCase(fieldName),
            };
        }

        public static string ResolveSettingDescription(string fieldName, string fallbackTitle)
        {
            if (LocalizationManager.TryGetLocalizedKey($"Settings.Setting.{fieldName}.Description", out string localized) &&
                !string.IsNullOrWhiteSpace(localized))
            {
                return localized.Replace('\n', ' ').Trim();
            }

            return fieldName switch
            {
                nameof(SettingsManager.Settings.MenuMusicEnabled) =>
                    "Play random library songs in the background while browsing menus (Off by default).",
                nameof(SettingsManager.Settings.RealGuitarSmartCapoSubtraction) =>
                    "Off by default (Keep Capo on Fret N / Drop Pedal Mode - keep your capo clamped in place and shift headphones like a drop pedal). Turn on to physically slide or remove your capo first when shifting a song's key down.",
                nameof(SettingsManager.Settings.RealGuitarCapoRelativeFrets) =>
                    "Off by default (physical neck frets 5, 6, 7 primary with subtle +1, +2, +3 hints). Turn on to display capo-relative fret numbers (1, 2, 3) as primary whenever a capo is active.",
                nameof(SettingsManager.Settings.VocalTrackPosition) =>
                    "Anchor the vocal highway along the top edge (RB3/RB4 default) or along the bottom edge (RB2 layout with the vocal HUD flipped cleanly above the track).",
                _ => $"Configure {fallbackTitle}.",
            };
        }

        public static string FormatDropdownValue(string fieldName, IDropdownSetting dropdown, int index, bool isPreset = false, string? presetTypeName = null)
        {
            if (index < 0 || index >= dropdown.Count)
            {
                return "-";
            }

            string raw = dropdown.IndexToString(index);
            if (!isPreset && string.Equals(fieldName, nameof(SettingsManager.Settings.VocalTrackPosition), StringComparison.Ordinal))
            {
                return raw switch
                {
                    nameof(VocalTrackPositionMode.Bottom) => "Bottom (RB2)",
                    _ => "Top (RB3/RB4)",
                };
            }
            if (!dropdown.Localizable)
            {
                return raw;
            }

            string key = isPreset && !string.IsNullOrEmpty(presetTypeName)
                ? $"Settings.PresetSetting.{presetTypeName}.{fieldName}.Dropdown.{raw}"
                : $"Settings.Setting.{fieldName}.Dropdown.{raw}";

            if (LocalizationManager.TryGetLocalizedKey(key, out string localized) && !string.IsNullOrWhiteSpace(localized))
            {
                return localized;
            }

            return SplitPascalCase(raw);
        }

        public static string SplitPascalCase(string input)
        {
            if (string.IsNullOrEmpty(input))
            {
                return string.Empty;
            }

            var sb = new System.Text.StringBuilder(input.Length + 8);
            for (int i = 0; i < input.Length; i++)
            {
                char c = input[i];
                if (c == '_')
                {
                    sb.Append(' ');
                    continue;
                }

                if (i > 0 && char.IsUpper(c) &&
                    (char.IsLower(input[i - 1]) || (i + 1 < input.Length && char.IsLower(input[i + 1]) && char.IsUpper(input[i - 1]))))
                {
                    sb.Append(' ');
                }
                sb.Append(c);
            }

            return sb.ToString().Trim();
        }

        private static SettingsCategoryDef CreateCategory(int index, string id, string label, string screenCode, Color glowAccent)
        {
            var cat = new SettingsCategoryDef
            {
                Index = index,
                Id = id,
                Label = label,
                ScreenCode = screenCode,
                GlowAccent = glowAccent,
            };
            _categories.Add(cat);
            return cat;
        }

        private static SettingsSubTabDef AddSubTab(
            SettingsCategoryDef cat,
            string id,
            string label,
            string sourceTabName,
            string sourceHeaderName,
            SettingsPreviewMode previewMode = SettingsPreviewMode.None)
        {
            var sub = new SettingsSubTabDef
            {
                Id = id,
                Label = label,
                SourceTabName = sourceTabName,
                SourceHeaderName = sourceHeaderName,
                PreviewMode = previewMode,
            };
            cat.SubTabs.Add(sub);
            return sub;
        }

        private static SettingsSubTabDef AddPresetSubTab(
            SettingsCategoryDef cat,
            string id,
            string label,
            int familyIndex,
            SettingsPreviewMode previewMode)
        {
            var sub = new SettingsSubTabDef
            {
                Id = id,
                Label = label,
                SourceTabName = "Presets",
                SourceHeaderName = id,
                IsPresetsSection = true,
                PresetFamilyIndex = familyIndex,
                PreviewMode = previewMode,
            };
            cat.SubTabs.Add(sub);
            return sub;
        }

        private static (SettingsCategoryDef Cat, SettingsSubTabDef Sub) ResolveTargetSubTab(string tabName, string headerName)
        {
            // Special promotions per Stitch 11C & 11G specs:
            if (string.Equals(tabName, "Experimental", StringComparison.Ordinal))
            {
                if (string.Equals(headerName, "OutputConfiguration", StringComparison.Ordinal))
                {
                    return (_categories[CAT_SOUND], _categories[CAT_SOUND].SubTabs[0]); // Sound -> Output & ASIO
                }

                return (_categories[CAT_ADVANCED], _categories[CAT_ADVANCED].SubTabs[1]); // Advanced -> Experimental & Accessibility
            }

            if (string.Equals(tabName, "Sound", StringComparison.Ordinal))
            {
                if (string.Equals(headerName, "Customization", StringComparison.Ordinal))
                {
                    return (_categories[CAT_SOUND], _categories[CAT_SOUND].SubTabs[0]); // PlaybackBufferLength lives cleanly in Output & ASIO
                }

                if (string.Equals(headerName, "RealGuitarStringColors", StringComparison.Ordinal))
                {
                    return (_categories[CAT_SOUND], _categories[CAT_SOUND].SubTabs[2]); // Real Guitar & Input (matches Stitch 11C!)
                }
            }

            if (string.Equals(tabName, "FileManagement", StringComparison.Ordinal))
            {
                return (_categories[CAT_ADVANCED], _categories[CAT_ADVANCED].SubTabs[0]);
            }

            if (string.Equals(tabName, "Debug", StringComparison.Ordinal))
            {
                return (_categories[CAT_ADVANCED], _categories[CAT_ADVANCED].SubTabs[3]);
            }

            // Standard matching by category ID + header name
            var cat = _categories.FirstOrDefault(c => string.Equals(c.Id, tabName, StringComparison.OrdinalIgnoreCase))
                ?? _categories[CAT_ADVANCED];

            var sub = cat.SubTabs.FirstOrDefault(s =>
                string.Equals(s.SourceHeaderName, headerName, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(s.Id, headerName, StringComparison.OrdinalIgnoreCase));

            if (sub != null)
            {
                return (cat, sub);
            }

            // Fallback: never drop an unknown header from future upstream syncs!
            if (!string.IsNullOrWhiteSpace(headerName))
            {
                string lbl = LocalizationManager.TryGetLocalizedKey($"Settings.Header.{headerName}", out string loc) && !string.IsNullOrWhiteSpace(loc)
                    ? loc
                    : SplitPascalCase(headerName);
                sub = AddSubTab(cat, headerName, lbl, tabName, headerName);
                return (cat, sub);
            }

            return (cat, cat.SubTabs[0]);
        }

        private static void AddEntry(SettingsSubTabDef subTab, SettingsCatalogEntry entry, int insertAt = -1)
        {
            if (insertAt >= 0 && insertAt <= subTab.Entries.Count)
            {
                subTab.Entries.Insert(insertAt, entry);
            }
            else
            {
                subTab.Entries.Add(entry);
            }

            _allEntries.Add(entry);
            if (!_entryByKey.ContainsKey(entry.Key))
            {
                _entryByKey[entry.Key] = entry;
            }
        }

        private static object? GetDefaultValueSnapshot(SettingsManager.SettingContainer defaults, string fieldName)
        {
            var prop = typeof(SettingsManager.SettingContainer).GetProperty(fieldName);
            if (prop?.GetValue(defaults) is not ISettingType defSetting)
            {
                return null;
            }

            var val = defSetting.ValueAsObject;
            if (val is int[] arr)
            {
                return (int[]) arr.Clone();
            }

            return val;
        }

        private static string ResolveButtonRowTitle(string[] buttons, string headerName)
        {
            if (buttons.Length == 1)
            {
                return ResolveButtonLabel(buttons[0]);
            }

            if (LocalizationManager.TryGetLocalizedKey($"Settings.Header.{headerName}", out string loc) && !string.IsNullOrWhiteSpace(loc))
            {
                return loc;
            }

            return SplitPascalCase(headerName);
        }

        private static string ResolveButtonRowDescription(string[] buttons, string headerName)
        {
            if (buttons.Length == 1)
            {
                string key = $"Settings.Button.{buttons[0]}.Description";
                if (LocalizationManager.TryGetLocalizedKey(key, out string loc) && !string.IsNullOrWhiteSpace(loc))
                {
                    return loc;
                }
            }

            return string.Join(" · ", buttons.Select(ResolveButtonLabel));
        }

        private static string BuildHaystack(params string[] parts)
        {
            return string.Join(" ", parts.Where(p => !string.IsNullOrWhiteSpace(p))).ToLowerInvariant();
        }
    }
}
