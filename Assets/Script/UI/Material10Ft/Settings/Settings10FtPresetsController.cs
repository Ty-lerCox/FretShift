#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using YARG.Career;
using YARG.Core;
using YARG.Core.Game;
using YARG.Core.Game.Settings;
using YARG.Helpers;
using YARG.Helpers.Extensions;
using YARG.Localization;
using YARG.Menu.Persistent;
using YARG.Menu.Settings;
using YARG.Settings.Customization;
using YARG.Settings.Metadata;
using YARG.Settings.Types;
using SystemColor = System.Drawing.Color;

namespace YARG.UI.Material10Ft.Settings
{
    /// <summary>
    /// Full 10-Foot Presets &amp; Themes controller covering all 6 <see cref="PresetsTab"/> families:
    /// Camera, Color Profile, Engine, Highway, Rock Meter, and Career Lists.
    /// Zero-allocation reflection cache built once per preset type; drives the shared <see cref="SettingsRowPool"/>.
    /// </summary>
    public sealed class Settings10FtPresetsController
    {
        public sealed class PresetFamilyInfo
        {
            public readonly int Index;
            public readonly string Name;
            public readonly string TypeName;
            public readonly CustomContent Content;
            public readonly Type PresetType;
            public readonly SettingsPreviewMode PreviewMode;
            public readonly bool AllowTransparency;

            public PresetFamilyInfo(int index, string name, string typeName, CustomContent content, Type presetType, SettingsPreviewMode previewMode, bool allowTransparency)
            {
                Index = index;
                Name = name;
                TypeName = typeName;
                Content = content;
                PresetType = presetType;
                PreviewMode = previewMode;
                AllowTransparency = allowTransparency;
            }
        }

        private sealed class CachedPresetField
        {
            public FieldInfo Field = null!;
            public FieldInfo? ParentField;
            public SettingType Type;
            public float Min;
            public float Max;
            public string SubSection = string.Empty;

            public object? GetValue(object preset)
            {
                object target = ParentField != null ? ParentField.GetValue(preset) : preset;
                return Field.GetValue(target);
            }

            public void SetValue(object preset, object? value)
            {
                object target = ParentField != null ? ParentField.GetValue(preset) : preset;
                Field.SetValue(target, value);
            }
        }

        private sealed class TypeFieldCache
        {
            public readonly List<string> SubSections = new();
            public readonly List<CachedPresetField> Fields = new();
        }

        private static readonly Dictionary<Type, TypeFieldCache> _fieldCacheByType = new();
        private static readonly List<CachedPresetField> _hitWindowFields = new();

        private readonly PresetFamilyInfo[] _families;
        private readonly Dictionary<int, Guid> _selectedPresetIds = new();
        private readonly Dictionary<int, int> _selectedSubSectionIdx = new();

        // Mounted Preset Toolbar UI
        private readonly RectTransform _toolbarRoot;
        private readonly TextMeshProUGUI _presetNameTxt;
        private readonly Image _statusBadgeBg;
        private readonly TextMeshProUGUI _statusBadgeTxt;
        private readonly RectTransform _subSectionPill;
        private readonly TextMeshProUGUI _subSectionTxt;
        private readonly RectTransform _renameBtn;
        private readonly RectTransform _deleteBtn;

        private readonly SettingsDropdownPopover _popover;
        private readonly Action _onChanged;

        private int _activeFamilyIndex = 2; // Engine by default (matches Stitch 11E)

        public RectTransform ToolbarRoot => _toolbarRoot;
        public int ActiveFamilyIndex => _activeFamilyIndex;
        public PresetFamilyInfo ActiveFamily => _families[Mathf.Clamp(_activeFamilyIndex, 0, _families.Length - 1)];

        public Settings10FtPresetsController(Transform parent, SettingsDropdownPopover popover, Action onChanged)
        {
            _popover = popover;
            _onChanged = onChanged;

            _families = new[]
            {
                new PresetFamilyInfo(0, "Camera", "CameraPreset", CustomContentManager.CameraSettings, typeof(CameraPreset), SettingsPreviewMode.TrackPreview, false),
                new PresetFamilyInfo(1, "Color Profile", "ColorProfile", CustomContentManager.ColorProfiles, typeof(ColorProfile), SettingsPreviewMode.TrackPreview, false),
                new PresetFamilyInfo(2, "Engine", "EnginePreset", CustomContentManager.EnginePresets, typeof(EnginePreset), SettingsPreviewMode.PresetInfo, false),
                new PresetFamilyInfo(3, "Highway", "HighwayPreset", CustomContentManager.HighwayPresets, typeof(HighwayPreset), SettingsPreviewMode.TrackPreview, true),
                new PresetFamilyInfo(4, "Rock Meter", "RockMeterPreset", CustomContentManager.RockMeterPresets, typeof(RockMeterPreset), SettingsPreviewMode.PresetInfo, false),
                new PresetFamilyInfo(5, "Career Lists", "Career", CustomContentManager.Careers, typeof(CareerPreset), SettingsPreviewMode.PresetInfo, false),
            };

            EnsureHitWindowFieldsCached();

            // Build reusable Preset Toolbar (Stitch V3-11E)
            _toolbarRoot = MaterialLayout.CreateSdfSurface(parent, "PresetCrudToolbar", MaterialTokens.SurfaceContainer, radius: 22f).rectTransform;
            MaterialLayout.SetLayout(_toolbarRoot, height: 58f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(_toolbarRoot, spacing: 10f, padding: new RectOffset(16, 16, 8, 8), align: TextAnchor.MiddleLeft);

            var presetPick = MaterialLayout.CreatePanel(_toolbarRoot, "PresetPickerBtn", MaterialTokens.BgElevated, radius: 10, raycastTarget: true);
            MaterialLayout.SetLayout(presetPick, minW: 210f, height: 36f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(presetPick, spacing: 8f, padding: new RectOffset(14, 12, 0, 0), align: TextAnchor.MiddleLeft);
            _presetNameTxt = MaterialLayout.CreateText(presetPick, "Default", 14.5f, MaterialTokens.TextBright, FontWeight.Heavy, allowOverflow: false);
            MaterialLayout.SetLayout(_presetNameTxt, minW: 155f, height: 22f, flexW: 1f, flexH: 0f);
            var chev = MaterialLayout.CreateText(presetPick, "v", 12.5f, MaterialTokens.Cyan, FontWeight.Heavy, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.SetLayout(chev, width: 14f, height: 20f, flexW: 0f, flexH: 0f);
            MaterialLayout.MakeInteractive(presetPick, OpenPresetPicker);

            var statusPill = MaterialLayout.CreatePanel(_toolbarRoot, "PresetStatusBadge", MaterialTokens.WithAlpha(MaterialTokens.Gold, 0.16f), radius: 7);
            MaterialLayout.SetLayout(statusPill, height: 28f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(statusPill, padding: new RectOffset(9, 9, 0, 0), align: TextAnchor.MiddleCenter);
            _statusBadgeBg = statusPill.GetComponent<Image>();
            _statusBadgeTxt = MaterialLayout.CreateText(statusPill, "DEFAULT", 12f, MaterialTokens.Gold, FontWeight.Heavy, TextAlignmentOptions.Center, uppercase: true, allowOverflow: true);
            MaterialLayout.SetLayout(_statusBadgeTxt, height: 18f, flexW: 0f, flexH: 0f);

            // Optional instrument sub-section picker (ColorProfile & EnginePreset)
            _subSectionPill = MaterialLayout.CreatePanel(_toolbarRoot, "InstrumentSubSectionBtn", MaterialTokens.WithAlpha(MaterialTokens.Cyan, 0.14f), radius: 9, raycastTarget: true);
            MaterialLayout.SetLayout(_subSectionPill, height: 34f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(_subSectionPill, spacing: 6f, padding: new RectOffset(12, 10, 0, 0), align: TextAnchor.MiddleCenter);
            _subSectionTxt = MaterialLayout.CreateText(_subSectionPill, "5-Fret Guitar  v", 13f, MaterialTokens.Cyan, FontWeight.Heavy, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.SetLayout(_subSectionTxt, height: 20f, flexW: 0f, flexH: 0f);
            MaterialLayout.MakeInteractive(_subSectionPill, CycleOrPickSubSection);
            _subSectionPill.gameObject.SetActive(false);

            MaterialLayout.CreateSpacer(_toolbarRoot, flexW: true);

            CreateActionBtn(_toolbarRoot, "+ Copy", MaterialTokens.Cyan, MaterialTokens.CyanDarkText, () => CopyActivePreset());
            _renameBtn = CreateActionBtn(_toolbarRoot, "Rename", MaterialTokens.BgElevated, MaterialTokens.TextLight, PromptRenameActivePreset);
            CreateActionBtn(_toolbarRoot, "Import", MaterialTokens.BgElevated, MaterialTokens.TextLight, PromptImportPreset);
            CreateActionBtn(_toolbarRoot, "Export", MaterialTokens.BgElevated, MaterialTokens.TextLight, PromptExportPreset);
            _deleteBtn = CreateActionBtn(_toolbarRoot, "Delete", MaterialTokens.WithAlpha(MaterialTokens.Crimson, 0.20f), MaterialTokens.CrimsonSoft, PromptDeleteActivePreset);

            _toolbarRoot.gameObject.SetActive(false);
        }

        private static RectTransform CreateActionBtn(Transform parent, string label, Color bg, Color fg, Action onClick)
        {
            var btn = MaterialLayout.CreatePanel(parent, $"PresetAct_{label}", bg, radius: 9, raycastTarget: true);
            MaterialLayout.SetLayout(btn, height: 34f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(btn, padding: new RectOffset(12, 12, 0, 0), align: TextAnchor.MiddleCenter);
            var txt = MaterialLayout.CreateText(btn, label, 13.5f, fg, FontWeight.Heavy, TextAlignmentOptions.Center, allowOverflow: true);
            MaterialLayout.SetLayout(txt, height: 20f, flexW: 0f, flexH: 0f);
            MaterialLayout.MakeInteractive(btn, onClick);
            return btn;
        }

        public void SetFamily(int familyIndex)
        {
            _activeFamilyIndex = Mathf.Clamp(familyIndex, 0, _families.Length - 1);
            var preset = GetSelectedPreset();
            if (preset != null)
            {
                PresetsTab.SetSelectedPresetForPreview(preset);
            }
        }

        public BasePreset? GetSelectedPreset()
        {
            var fam = ActiveFamily;
            if (_selectedPresetIds.TryGetValue(fam.Index, out var id) && fam.Content.HasPresetId(id))
            {
                return fam.Content.GetBasePresetById(id);
            }

            // Prefer custom preset if user created one, else built-in default
            var fallback = fam.Content.DefaultBasePresets.Count > 0
                ? fam.Content.DefaultBasePresets[0]
                : (fam.Content.CustomBasePresets.Count > 0 ? fam.Content.CustomBasePresets[0] : null);
            if (fallback != null)
            {
                _selectedPresetIds[fam.Index] = fallback.Id;
            }
            return fallback;
        }

        public void SelectPreset(BasePreset preset)
        {
            var fam = ActiveFamily;
            _selectedPresetIds[fam.Index] = preset.Id;
            PresetsTab.SetSelectedPresetForPreview(preset);
            SettingsMenu.Instance?.OnSettingChanged();
            _onChanged();
        }

        public BasePreset? CopyActivePreset(string? customName = null)
        {
            var fam = ActiveFamily;
            var cur = GetSelectedPreset();
            if (cur == null) return null;

            string newName = string.IsNullOrWhiteSpace(customName) ? $"Copy of {cur.Name}" : customName!;
            var copy = cur.CopyWithNewName(newName);
            fam.Content.CopyPreset(cur, copy);
            SelectPreset(copy);
            return copy;
        }

        public bool RenameActivePreset(string newName)
        {
            var fam = ActiveFamily;
            var cur = GetSelectedPreset();
            if (cur == null || cur.DefaultPreset || string.IsNullOrWhiteSpace(newName))
            {
                return false;
            }

            fam.Content.RenamePreset(cur, newName.Trim());
            PresetsTab.SetSelectedPresetForPreview(cur);
            SettingsMenu.Instance?.OnSettingChanged();
            _onChanged();
            return true;
        }

        public bool DeleteActivePreset()
        {
            var fam = ActiveFamily;
            var cur = GetSelectedPreset();
            if (cur == null || cur.DefaultPreset)
            {
                return false;
            }

            fam.Content.DeletePreset(cur);
            _selectedPresetIds.Remove(fam.Index);
            var fallback = GetSelectedPreset();
            if (fallback != null)
            {
                PresetsTab.SetSelectedPresetForPreview(fallback);
            }
            SettingsMenu.Instance?.OnSettingChanged();
            _onChanged();
            return true;
        }

        public GameMode? GetPreviewGameMode()
        {
            var fam = ActiveFamily;
            var cache = GetOrBuildCache(fam.PresetType);
            if (cache.SubSections.Count == 0) return GameMode.FiveFretGuitar;

            int idx = Mathf.Clamp(_selectedSubSectionIdx.GetValueOrDefault(fam.Index, 0), 0, cache.SubSections.Count - 1);
            return cache.SubSections[idx] switch
            {
                "FiveFretGuitar" => GameMode.FiveFretGuitar,
                "SixFretGuitar" => GameMode.SixFretGuitar,
                "FourLaneDrums" => GameMode.FourLaneDrums,
                "FiveLaneDrums" => GameMode.FiveLaneDrums,
                "Drums" => GameMode.FourLaneDrums,
                "ProKeys" => GameMode.ProKeys,
                _ => GameMode.FiveFretGuitar,
            };
        }

        public string GetPreviewDetailsSummary()
        {
            var fam = ActiveFamily;
            var preset = GetSelectedPreset();
            if (preset is CareerPreset cp)
            {
                int songs = cp.Tiers.Sum(t => t.Songs.Count());
                return $"{cp.Tiers.Count} Tiers · {songs} Songs";
            }

            int total = fam.Content.DefaultBasePresets.Count + fam.Content.CustomBasePresets.Count;
            return $"{fam.Content.CustomBasePresets.Count} Custom / {total} Total";
        }

        public void PopulateRows(
            SettingsRowPool pool,
            List<ISettingsRowWidget> activeRows,
            Action<ISettingsRowWidget> onFocus,
            Action<ISettingsRowWidget> onMutated)
        {
            var fam = ActiveFamily;
            var preset = GetSelectedPreset();
            if (preset == null)
            {
                _toolbarRoot.gameObject.SetActive(false);
                return;
            }

            PresetsTab.SetSelectedPresetForPreview(preset);
            _toolbarRoot.gameObject.SetActive(true);

            // Update Toolbar state
            bool isDefault = preset.DefaultPreset;
            _presetNameTxt.text = preset.Name;
            _statusBadgeTxt.text = isDefault ? "DEFAULT" : "EDITABLE";
            _statusBadgeTxt.color = isDefault ? MaterialTokens.Gold : MaterialTokens.EmeraldBright;
            _statusBadgeBg.color = MaterialTokens.WithAlpha(isDefault ? MaterialTokens.Gold : MaterialTokens.Emerald, 0.16f);
            _renameBtn.gameObject.SetActive(!isDefault);
            _deleteBtn.gameObject.SetActive(!isDefault);

            bool editable = !isDefault;

            // Special Career Lists editor (11E Career Lists)
            if (preset is CareerPreset career)
            {
                _subSectionPill.gameObject.SetActive(false);
                PopulateCareerRows(career, editable, pool, activeRows, onFocus, onMutated);
                return;
            }

            var cache = GetOrBuildCache(fam.PresetType);
            string activeSubSection = string.Empty;
            if (cache.SubSections.Count > 0)
            {
                int subIdx = Mathf.Clamp(_selectedSubSectionIdx.GetValueOrDefault(fam.Index, 0), 0, cache.SubSections.Count - 1);
                activeSubSection = cache.SubSections[subIdx];
                _subSectionPill.gameObject.SetActive(true);
                _subSectionTxt.text = FormatSubSectionLabel(activeSubSection) + "  v";
            }
            else
            {
                _subSectionPill.gameObject.SetActive(false);
            }

            // Populate every field in the selected sub-section (or flat preset)
            for (int i = 0; i < cache.Fields.Count; i++)
            {
                var f = cache.Fields[i];
                if (!string.IsNullOrEmpty(activeSubSection) && !string.Equals(f.SubSection, activeSubSection, StringComparison.Ordinal))
                {
                    continue;
                }

                // Skip upstream hidden fields (SixFretGuitar hides SoloTaps; ProKeys skips legacy non-overlay colors)
                if (fam.PresetType == typeof(EnginePreset) && activeSubSection == "SixFretGuitar" && f.Field.Name == "SoloTaps")
                {
                    continue;
                }

                if (fam.PresetType == typeof(ColorProfile) && activeSubSection == "ProKeys" &&
                    f.Field.Name is "WhiteKey" or "RedKey" or "YellowKey" or "BlueKey" or "GreenKey" or "OrangeKey")
                {
                    continue;
                }

                AddPresetFieldWidget(fam, preset, f, editable, pool, activeRows, onFocus, onMutated);
            }
        }

        private void AddPresetFieldWidget(
            PresetFamilyInfo fam,
            BasePreset preset,
            CachedPresetField f,
            bool editable,
            SettingsRowPool pool,
            List<ISettingsRowWidget> activeRows,
            Action<ISettingsRowWidget> onFocus,
            Action<ISettingsRowWidget> onMutated)
        {
            string key = $"Preset:{fam.TypeName}.{f.SubSection}.{f.Field.Name}";
            string title = ResolvePresetFieldName(fam.TypeName, f.Field.Name);
            string desc = ResolvePresetFieldDescription(fam.TypeName, f.Field.Name, title);
            string sub = editable ? desc : $"{desc} (Copy preset to edit)";

            if (f.Type == SettingType.Toggle && f.Field.FieldType == typeof(bool))
            {
                var row = pool.RentToggle();
                row.Bind(
                    key, title, sub, desc,
                    () => (bool) (f.GetValue(preset) ?? false),
                    v => { f.SetValue(preset, v); OnPresetMutated(fam, preset); },
                    defaultValue: false,
                    setting: null,
                    onFocus, onMutated,
                    editableCheck: () => editable);
                activeRows.Add(row);
            }
            else if (f.Type is SettingType.Slider or SettingType.Input or SettingType.MillisecondInput)
            {
                bool isMs = f.Type == SettingType.MillisecondInput;
                bool isDouble = f.Field.FieldType == typeof(double);
                double min = float.IsNegativeInfinity(f.Min) ? (isMs ? 0.0 : -100.0) : f.Min;
                double max = float.IsPositiveInfinity(f.Max) ? (isMs ? 0.5 : 100.0) : f.Max;
                double step = isMs ? 0.005 : Math.Max(0.01, (max - min) / 40.0);
                double fast = step * 5.0;

                var row = pool.RentSlider();
                row.Bind(
                    key, title, sub, desc,
                    () => Convert.ToDouble(f.GetValue(preset) ?? 0.0),
                    v =>
                    {
                        if (isDouble) f.SetValue(preset, v);
                        else f.SetValue(preset, (float) v);
                        OnPresetMutated(fam, preset);
                    },
                    min, max, step, fast,
                    defaultVal: Convert.ToDouble(f.GetValue(preset) ?? 0.0),
                    v => isMs ? $"{v * 1000.0:0} ms" : (max <= 1.01 && min >= 0.0 ? $"{v * 100.0:0}%" : $"{v:0.##}"),
                    setting: null,
                    onFocus, onMutated,
                    editableCheck: () => editable);
                activeRows.Add(row);
            }
            else if (f.Type == SettingType.String && f.Field.FieldType == typeof(string))
            {
                var row = pool.RentChip();
                row.BindStringOrIp(
                    key, title, sub, desc,
                    () => (string) (f.GetValue(preset) ?? string.Empty),
                    v => { f.SetValue(preset, v); OnPresetMutated(fam, preset); },
                    defaultVal: string.Empty,
                    isIpv4: false,
                    setting: null,
                    onFocus, onMutated,
                    editableCheck: () => editable);
                activeRows.Add(row);
            }
            else if (f.Type == SettingType.FileInfo && f.Field.FieldType == typeof(FileInfo))
            {
                var current = f.GetValue(preset) as FileInfo;
                var fileSetting = new FileInfoSetting(current, preset, f.Field.Name, v =>
                {
                    f.SetValue(preset, v);
                    OnPresetMutated(fam, preset);
                });
                var row = pool.RentChip();
                row.BindFileInfo(key, title, sub, desc, fileSetting, onFocus, onMutated, editableCheck: () => editable);
                activeRows.Add(row);
            }
            else if (f.Type == SettingType.Special && f.Field.FieldType == typeof(SystemColor))
            {
                Color unityCol = ((SystemColor) (f.GetValue(preset) ?? SystemColor.White)).ToUnityColor();
                var colorSetting = new ColorSetting(unityCol, fam.AllowTransparency, v =>
                {
                    f.SetValue(preset, v.ToSystemColor());
                    OnPresetMutated(fam, preset);
                });
                var row = pool.RentColor();
                row.Bind(key, title, sub, desc, colorSetting, unityCol, onFocus, onMutated, editableCheck: () => editable);
                activeRows.Add(row);
            }
            else if (f.Type == SettingType.Special && f.Field.FieldType == typeof(EnginePreset.HitWindowPreset))
            {
                var hw = f.GetValue(preset) as EnginePreset.HitWindowPreset;
                if (hw == null) return;

                // 1. Dynamic Hit Window toggle
                var dynRow = pool.RentToggle();
                dynRow.Bind(
                    $"{key}.IsDynamic",
                    "Dynamic Hit Window",
                    editable ? "Scales timing window smoothly with note density" : "Read-only default preset (Copy to edit)",
                    "Switches between Dynamic (density-scaled) and Constant timing windows.",
                    () => hw.IsDynamic,
                    v =>
                    {
                        hw.IsDynamic = v;
                        OnPresetMutated(fam, preset);
                        _onChanged();
                    },
                    defaultValue: hw.IsDynamic,
                    setting: null,
                    onFocus, onMutated,
                    editableCheck: () => editable);
                activeRows.Add(dynRow);

                // 2. HitWindow Min / Max ms row
                var hwSetting = new HitWindowSetting(hw, _ => OnPresetMutated(fam, preset));
                var hwRow = pool.RentChip();
                hwRow.BindHitWindow(
                    $"{key}.Window",
                    "Hit Window Size (ms)",
                    hw.IsDynamic ? $"Dynamic range: {hw.MinWindow * 1000:0} ms – {hw.MaxWindow * 1000:0} ms" : $"Fixed window: ±{hw.MaxWindow * 1000:0} ms",
                    "Adjusts early/late timing strictness around the highway strikeline.",
                    hwSetting,
                    onFocus, onMutated,
                    editableCheck: () => editable);
                activeRows.Add(hwRow);

                // 3. Remaining HitWindow sub-fields (FrontToBackRatio, LaneAutohitWindow, LaneProximityProtectionWindow, + DynamicScale/Slope/Gamma)
                for (int j = 0; j < _hitWindowFields.Count; j++)
                {
                    var wf = _hitWindowFields[j];
                    bool isDynamicOnly = wf.Field.Name is not (
                        nameof(EnginePreset.HitWindowPreset.FrontToBackRatio) or
                        nameof(EnginePreset.HitWindowPreset.LaneAutohitWindow) or
                        nameof(EnginePreset.HitWindowPreset.LaneProximityProtectionWindow));

                    if (isDynamicOnly && !hw.IsDynamic)
                    {
                        continue;
                    }

                    bool isMs = wf.Type == SettingType.MillisecondInput;
                    bool isDouble = wf.Field.FieldType == typeof(double);
                    double min = float.IsNegativeInfinity(wf.Min) ? 0.0 : wf.Min;
                    double max = float.IsPositiveInfinity(wf.Max) ? (isMs ? 0.5 : 3.0) : wf.Max;
                    double step = isMs ? 0.005 : Math.Max(0.05, (max - min) / 30.0);

                    string wTitle = ResolvePresetFieldName(fam.TypeName, wf.Field.Name);
                    string wDesc = ResolvePresetFieldDescription(fam.TypeName, wf.Field.Name, wTitle);
                    var wRow = pool.RentSlider();
                    wRow.Bind(
                        $"{key}.{wf.Field.Name}",
                        wTitle,
                        editable ? wDesc : $"{wDesc} (Copy preset to edit)",
                        wDesc,
                        () => Convert.ToDouble(wf.Field.GetValue(hw) ?? 0.0),
                        v =>
                        {
                            if (isDouble) wf.Field.SetValue(hw, v);
                            else wf.Field.SetValue(hw, (float) v);
                            OnPresetMutated(fam, preset);
                        },
                        min, max, step, step * 4.0,
                        defaultVal: Convert.ToDouble(wf.Field.GetValue(hw) ?? 0.0),
                        v => isMs ? $"{v * 1000.0:0} ms" : $"{v:0.##}",
                        setting: null,
                        onFocus, onMutated,
                        editableCheck: () => editable);
                    activeRows.Add(wRow);
                }
            }
        }

        private void PopulateCareerRows(
            CareerPreset career,
            bool editable,
            SettingsRowPool pool,
            List<ISettingsRowWidget> activeRows,
            Action<ISettingsRowWidget> onFocus,
            Action<ISettingsRowWidget> onMutated)
        {
            var fam = ActiveFamily;

            // Description
            var descRow = pool.RentChip();
            descRow.BindStringOrIp(
                "Preset:Career.Description",
                "Career Description",
                editable ? "Subtitle displayed on the Career Lists overview" : "Read-only built-in career (Copy to edit)",
                "Description shown to players when browsing this career list.",
                () => career.Description ?? string.Empty,
                v => { career.Description = v; OnPresetMutated(fam, career); },
                string.Empty,
                isIpv4: false,
                null, onFocus, onMutated,
                editableCheck: () => editable);
            activeRows.Add(descRow);

            // Source
            var srcRow = pool.RentChip();
            srcRow.BindStringOrIp(
                "Preset:Career.Source",
                "Career Source Tag",
                editable ? "Short source identifier for this career pack" : "Read-only built-in career",
                "Optional source badge shown alongside this career.",
                () => career.Source ?? string.Empty,
                v => { career.Source = v; OnPresetMutated(fam, career); },
                string.Empty,
                isIpv4: false,
                null, onFocus, onMutated,
                editableCheck: () => editable);
            activeRows.Add(srcRow);

            // Background Image
            var bgSetting = new FileInfoSetting(career.BackgroundImageName, career, nameof(career.BackgroundImageName), v =>
            {
                career.BackgroundImageName = v;
                OnPresetMutated(fam, career);
            });
            var bgRow = pool.RentChip();
            bgRow.BindFileInfo(
                "Preset:Career.BackgroundImageName",
                "Background Image",
                "Custom artwork shown behind this career list",
                "Optional custom image copied into this career preset's media folder.",
                bgSetting, onFocus, onMutated,
                editableCheck: () => editable);
            activeRows.Add(bgRow);

            // Add Tier action row
            if (editable)
            {
                var addTierRow = pool.RentAction();
                addTierRow.Bind(
                    "Preset:Career.AddTier",
                    $"Career Tiers ({career.Tiers.Count})",
                    "Add or organize setlist tiers inside this custom career",
                    "Create a new tier at the end of this career preset.",
                    "CLICK + ADD TIER",
                    new[]
                    {
                        new SettingsActionChipSpec("AddTier", "+ Add Tier", MaterialTokens.Cyan, MaterialTokens.CyanDarkText, () =>
                        {
                            var tier = new CareerTier { Name = $"Tier {career.Tiers.Count + 1}" };
                            career.AddTier(tier);
                            OnPresetMutated(fam, career);
                            _onChanged();
                        }),
                    },
                    onFocus, onMutated);
                activeRows.Add(addTierRow);
            }

            // Tier summary rows
            for (int t = 0; t < career.Tiers.Count; t++)
            {
                int tierIdx = t;
                var tier = career.Tiers[t];
                string tierName = string.IsNullOrWhiteSpace(tier.Name) ? $"Tier {t + 1}" : tier.Name;
                int songCount = tier.Songs.Count();
                string sub = $"{songCount} songs · Unlock: {tier.UnlockType} ({tier.UnlockCriteria}) · Mode: {tier.CompletionMode}";

                if (editable)
                {
                    var actions = new List<SettingsActionChipSpec>();
                    if (t > 0)
                    {
                        actions.Add(new SettingsActionChipSpec("Up", "↑", MaterialTokens.BgElevated, MaterialTokens.TextLight, () =>
                        {
                            career.MoveTier(tierIdx, tierIdx - 1);
                            OnPresetMutated(fam, career);
                            _onChanged();
                        }));
                    }
                    if (t + 1 < career.Tiers.Count)
                    {
                        actions.Add(new SettingsActionChipSpec("Down", "↓", MaterialTokens.BgElevated, MaterialTokens.TextLight, () =>
                        {
                            career.MoveTier(tierIdx, tierIdx + 1);
                            OnPresetMutated(fam, career);
                            _onChanged();
                        }));
                    }
                    actions.Add(new SettingsActionChipSpec("Delete", "Remove", MaterialTokens.WithAlpha(MaterialTokens.Crimson, 0.18f), MaterialTokens.CrimsonSoft, () =>
                    {
                        career.RemoveTierAt(tierIdx);
                        OnPresetMutated(fam, career);
                        _onChanged();
                    }));

                    var tierRow = pool.RentAction();
                    tierRow.Bind($"Preset:Career.Tier.{t}", $"{t + 1}. {tierName}", sub, tier.Description ?? sub, "REORDER OR REMOVE TIER", actions, onFocus, onMutated);
                    activeRows.Add(tierRow);
                }
                else
                {
                    var tierRow = pool.RentChip();
                    tierRow.BindInfoBadge($"Preset:Career.Tier.{t}", $"{t + 1}. {tierName}", sub, tier.Description ?? sub, $"{songCount} SONGS", MaterialTokens.Cyan, onFocus);
                    activeRows.Add(tierRow);
                }
            }
        }

        private void OnPresetMutated(PresetFamilyInfo fam, BasePreset preset)
        {
            if (!preset.DefaultPreset)
            {
                try
                {
                    fam.Content.SaveAll();
                }
                catch
                {
                    // Ignore isolated IO issues
                }
            }

            PresetsTab.SetSelectedPresetForPreview(preset);
            SettingsMenu.Instance?.OnSettingChanged();
        }

        private void OpenPresetPicker()
        {
            var fam = ActiveFamily;
            var all = new List<BasePreset>();
            var labels = new List<string>();
            foreach (var p in fam.Content.DefaultBasePresets)
            {
                all.Add(p);
                labels.Add($"[Default] {p.Name}");
            }
            foreach (var p in fam.Content.CustomBasePresets)
            {
                all.Add(p);
                labels.Add(p.Name);
            }

            var cur = GetSelectedPreset();
            int curIdx = cur != null ? all.FindIndex(p => p.Id == cur.Id) : 0;
            _popover.Open($"SELECT {fam.Name.ToUpperInvariant()} PRESET", labels, Math.Max(0, curIdx), idx =>
            {
                if (idx >= 0 && idx < all.Count)
                {
                    SelectPreset(all[idx]);
                }
            });
        }

        private void CycleOrPickSubSection()
        {
            var fam = ActiveFamily;
            var cache = GetOrBuildCache(fam.PresetType);
            if (cache.SubSections.Count <= 1) return;

            var labels = cache.SubSections.Select(FormatSubSectionLabel).ToList();
            int cur = Mathf.Clamp(_selectedSubSectionIdx.GetValueOrDefault(fam.Index, 0), 0, labels.Count - 1);
            _popover.Open($"SELECT {fam.Name.ToUpperInvariant()} INSTRUMENT", labels, cur, idx =>
            {
                _selectedSubSectionIdx[fam.Index] = idx;
                _onChanged();
            });
        }

        private void PromptRenameActivePreset()
        {
            var cur = GetSelectedPreset();
            if (cur == null || cur.DefaultPreset || DialogManager.Instance == null) return;

            DialogManager.Instance.ShowRenameDialog($"Rename {ActiveFamily.Name} Preset", name =>
            {
                if (!string.IsNullOrWhiteSpace(name))
                {
                    RenameActivePreset(name);
                }
            });
        }

        private void PromptImportPreset()
        {
            var fam = ActiveFamily;
            FileExplorerHelper.OpenChooseFile(string.Empty, "preset", path =>
            {
                if (string.IsNullOrWhiteSpace(path)) return;
                var imported = fam.Content.ImportPreset(path);
                if (imported != null)
                {
                    SelectPreset(imported);
                    ToastManager.ToastSuccess($"Imported preset '{imported.Name}'");
                }
            });
        }

        private void PromptExportPreset()
        {
            var fam = ActiveFamily;
            var cur = GetSelectedPreset();
            if (cur == null) return;

            FileExplorerHelper.OpenSaveFile(string.Empty, cur.Name, "preset", path =>
            {
                if (string.IsNullOrWhiteSpace(path)) return;
                fam.Content.ExportPreset(cur, path);
                ToastManager.ToastSuccess($"Exported preset '{cur.Name}'");
            });
        }

        private void PromptDeleteActivePreset()
        {
            var cur = GetSelectedPreset();
            if (cur == null || cur.DefaultPreset || DialogManager.Instance == null) return;

            DialogManager.Instance.ShowConfirmDeleteDialog(
                $"Delete custom preset '{cur.Name}'?",
                () => DeleteActivePreset(),
                cur.Name);
        }

        private static void EnsureHitWindowFieldsCached()
        {
            if (_hitWindowFields.Count > 0) return;
            foreach (var f in typeof(EnginePreset.HitWindowPreset).GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                ScanField(f, null, string.Empty, _hitWindowFields);
            }
        }

        private static TypeFieldCache GetOrBuildCache(Type type)
        {
            if (_fieldCacheByType.TryGetValue(type, out var cached))
            {
                return cached;
            }

            var cache = new TypeFieldCache();
            foreach (var field in type.GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                if (field.GetCustomAttribute<SettingSubSectionAttribute>() != null)
                {
                    cache.SubSections.Add(field.Name);
                    foreach (var subField in field.FieldType.GetFields(BindingFlags.Public | BindingFlags.Instance))
                    {
                        ScanField(subField, field, field.Name, cache.Fields);
                    }
                }
                else
                {
                    ScanField(field, null, string.Empty, cache.Fields);
                }
            }

            _fieldCacheByType[type] = cache;
            return cache;
        }

        private static void ScanField(FieldInfo field, FieldInfo? parentField, string subSection, List<CachedPresetField> dest)
        {
            var attr = field.GetCustomAttribute<SettingTypeAttribute>();
            if (attr == null || attr.Type == SettingType.Ignore)
            {
                return;
            }

            var range = field.GetCustomAttribute<SettingRangeAttribute>();
            dest.Add(new CachedPresetField
            {
                Field = field,
                ParentField = parentField,
                Type = attr.Type,
                Min = range?.Min ?? float.NegativeInfinity,
                Max = range?.Max ?? float.PositiveInfinity,
                SubSection = subSection,
            });
        }

        private static string ResolvePresetFieldName(string presetTypeName, string fieldName)
        {
            if (LocalizationManager.TryGetLocalizedKey($"Settings.PresetSetting.{presetTypeName}.{fieldName}.Name", out string loc) &&
                !string.IsNullOrWhiteSpace(loc))
            {
                return loc.Replace('\n', ' ').Trim();
            }

            return Settings10FtCatalog.SplitPascalCase(fieldName);
        }

        private static string ResolvePresetFieldDescription(string presetTypeName, string fieldName, string fallback)
        {
            if (LocalizationManager.TryGetLocalizedKey($"Settings.PresetSetting.{presetTypeName}.{fieldName}.Description", out string loc) &&
                !string.IsNullOrWhiteSpace(loc))
            {
                return loc.Replace('\n', ' ').Trim();
            }

            return $"Adjust {fallback}.";
        }

        private static string FormatSubSectionLabel(string subSection)
        {
            if (LocalizationManager.TryGetLocalizedKey($"Enum.GameMode.{subSection}", out string loc) && !string.IsNullOrWhiteSpace(loc))
            {
                return loc;
            }

            return Settings10FtCatalog.SplitPascalCase(subSection);
        }
    }
}
