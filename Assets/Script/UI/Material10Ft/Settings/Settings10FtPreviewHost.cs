#nullable enable
using System;
using TMPro;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.UI;
using YARG.Core;
using YARG.Core.Game;
using YARG.Helpers;
using YARG.Menu.Settings;
using YARG.Settings;
using YARG.Settings.Preview;

namespace YARG.UI.Material10Ft.Settings
{
    /// <summary>
    /// Zero-destroy right-stage M3 Expressive Preview Card for Settings V3-11D (Live 3D Track Preview),
    /// V3-11E (Engine Hit Window / Preset Info), and V3-11F (Active DMX Channel Map).
    /// </summary>
    public sealed class Settings10FtPreviewHost
    {
        private readonly RectTransform _root;
        private readonly TextMeshProUGUI _headLeftTxt;
        private readonly TextMeshProUGUI _headRightTxt;

        // 1. Live 3D Track Preview panel (11D & 11E Camera/Color/Highway)
        private readonly RectTransform _trackWrap;
        private readonly RawImage _trackRawImage;
        private readonly TextMeshProUGUI _statBloom;
        private readonly TextMeshProUGUI _statWindow;
        private readonly TextMeshProUGUI _statTrackFx;
        private readonly TextMeshProUGUI _statLyrics;

        // 2. Preset / Engine Hit Window panel (11E Engine/RockMeter/Career)
        private readonly RectTransform _presetWrap;
        private readonly RectTransform _hwZoneRt;
        private readonly TextMeshProUGUI _hwEarlyTxt;
        private readonly TextMeshProUGUI _hwLateTxt;
        private readonly TextMeshProUGUI _presetFamilyVal;
        private readonly TextMeshProUGUI _presetStatusVal;
        private readonly TextMeshProUGUI _presetExtraVal;
        private readonly RectTransform _readOnlyNotice;

        // 3. DMX Active Channel Map panel (11F Lighting & DMX)
        private readonly RectTransform _dmxWrap;
        private readonly TextMeshProUGUI[] _dmxMapValues = new TextMeshProUGUI[8];
        private readonly TextMeshProUGUI _dmxNoteTxt;

        private static GameObject? _cachedTrackPreviewPrefab;
        private GameObject? _spawnedTrackObj;
        private FakeTrackPlayer? _fakeTrackPlayer;
        private SettingsPreviewMode _mode = SettingsPreviewMode.None;

        public RectTransform Root => _root;
        public SettingsPreviewMode CurrentMode => _mode;

        public Settings10FtPreviewHost(Transform parent)
        {
            _root = MaterialLayout.CreateSdfSurface(parent, "SettingsPreviewCard", MaterialTokens.SurfaceContainer, radius: 26f).rectTransform;
            MaterialLayout.SetLayout(_root, width: 364f, flexW: 0f, flexH: 1f);
            MaterialLayout.AddVLayout(_root, spacing: 12f, padding: new RectOffset(20, 20, 18, 18), expandWidth: true, expandHeight: false);

            var headRow = MaterialLayout.CreateChild(_root, "PreviewHead");
            MaterialLayout.SetLayout(headRow, height: 22f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(headRow, spacing: 8f, align: TextAnchor.MiddleLeft);

            _headLeftTxt = MaterialLayout.CreateText(headRow, "Live Track Preview", 13.5f, MaterialTokens.Primary, FontWeight.Bold, uppercase: true, allowOverflow: true);
            _headLeftTxt.characterSpacing = 0.8f;
            MaterialLayout.SetLayout(_headLeftTxt, height: 20f, flexW: 1f, flexH: 0f);

            _headRightTxt = MaterialLayout.CreateText(headRow, "Live", 13f, MaterialTokens.StageSage, FontWeight.Bold, TextAlignmentOptions.MidlineRight, allowOverflow: true);
            MaterialLayout.SetLayout(_headRightTxt, height: 20f, flexW: 0f, flexH: 0f);

            // --- Mode 1: Track Preview ---
            _trackWrap = MaterialLayout.CreateChild(_root, "TrackPreviewMode");
            MaterialLayout.SetLayout(_trackWrap, flexW: 1f, flexH: 1f);
            MaterialLayout.AddVLayout(_trackWrap, spacing: 10f, expandWidth: true, expandHeight: false);

            var hwBox = MaterialLayout.CreateSdfSurface(_trackWrap, "HighwayBox", MaterialTokens.SurfaceContainerLowest, radius: 18f, borderColor: MaterialTokens.OutlineVariant, borderThickness: 1f).rectTransform;
            MaterialLayout.SetLayout(hwBox, flexW: 1f, flexH: 1f, minH: 230f);
            hwBox.gameObject.AddComponent<RectMask2D>();

            var rawRt = MaterialLayout.CreateChild(hwBox, "TrackRawImage");
            MaterialLayout.Stretch(rawRt);
            _trackRawImage = rawRt.gameObject.AddComponent<RawImage>();
            _trackRawImage.color = Color.white;
            _trackRawImage.raycastTarget = false;
            rawRt.gameObject.AddComponent<PreviewTextureFitter>();

            var statRow1 = MaterialLayout.CreateChild(_trackWrap, "StatRow1");
            MaterialLayout.SetLayout(statRow1, height: 38f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(statRow1, spacing: 8f, expandWidth: true, expandHeight: true);
            _statBloom = CreateStatCell(statRow1, "Bloom");
            _statWindow = CreateStatCell(statRow1, "Hit Window");

            var statRow2 = MaterialLayout.CreateChild(_trackWrap, "StatRow2");
            MaterialLayout.SetLayout(statRow2, height: 38f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(statRow2, spacing: 8f, expandWidth: true, expandHeight: true);
            _statTrackFx = CreateStatCell(statRow2, "Track FX");
            _statLyrics = CreateStatCell(statRow2, "Lyrics");

            // --- Mode 2: Preset / Hit Window Info ---
            _presetWrap = MaterialLayout.CreateChild(_root, "PresetInfoMode");
            MaterialLayout.SetLayout(_presetWrap, flexW: 1f, flexH: 1f);
            MaterialLayout.AddVLayout(_presetWrap, spacing: 12f, expandWidth: true, expandHeight: false);

            var hwCard = MaterialLayout.CreateSdfSurface(_presetWrap, "HitWindowViz", MaterialTokens.SurfaceContainerHigh, radius: 18f).rectTransform;
            MaterialLayout.SetLayout(hwCard, height: 92f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(hwCard, spacing: 8f, padding: new RectOffset(14, 14, 14, 12), expandWidth: true, expandHeight: false);

            var hwTrack = MaterialLayout.CreateSdfPill(hwCard, "HwTrack", MaterialTokens.SurfaceContainerLowest).rectTransform;
            MaterialLayout.SetLayout(hwTrack, height: 30f, flexW: 1f, flexH: 0f);

            _hwZoneRt = MaterialLayout.CreateSdfSurface(hwTrack, "HwZone", MaterialTokens.TertiaryContainer, radius: 10f, borderColor: MaterialTokens.StageSage, borderThickness: 1.5f).rectTransform;
            _hwZoneRt.anchorMin = new Vector2(0.18f, 0f);
            _hwZoneRt.anchorMax = new Vector2(0.82f, 1f);
            _hwZoneRt.offsetMin = Vector2.zero;
            _hwZoneRt.offsetMax = Vector2.zero;

            var hwCenter = MaterialLayout.CreateSdfPill(hwTrack, "HwCenter", MaterialTokens.Primary).rectTransform;
            hwCenter.anchorMin = new Vector2(0.5f, 0f);
            hwCenter.anchorMax = new Vector2(0.5f, 1f);
            hwCenter.sizeDelta = new Vector2(4f, 0f);

            var hwLblRow = MaterialLayout.CreateChild(hwCard, "HwLabels");
            MaterialLayout.SetLayout(hwLblRow, height: 18f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(hwLblRow, align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: true);
            _hwEarlyTxt = MaterialLayout.CreateText(hwLblRow, "Early -70 ms", 12.5f, MaterialTokens.OnSurfaceVariant, FontWeight.SemiBold, TextAlignmentOptions.MidlineLeft, allowOverflow: true);
            var hwZero = MaterialLayout.CreateText(hwLblRow, "0 ms", 12.5f, MaterialTokens.Primary, FontWeight.Bold, TextAlignmentOptions.Center, allowOverflow: true);
            _hwLateTxt = MaterialLayout.CreateText(hwLblRow, "Late +70 ms", 12.5f, MaterialTokens.OnSurfaceVariant, FontWeight.SemiBold, TextAlignmentOptions.MidlineRight, allowOverflow: true);
            MaterialLayout.SetLayout(_hwEarlyTxt, flexW: 1f, flexH: 1f);
            MaterialLayout.SetLayout(hwZero, width: 44f, flexW: 0f, flexH: 1f);
            MaterialLayout.SetLayout(_hwLateTxt, flexW: 1f, flexH: 1f);

            _presetFamilyVal = CreateInfoRow(_presetWrap, "Preset Family");
            _presetStatusVal = CreateInfoRow(_presetWrap, "Status");
            _presetExtraVal = CreateInfoRow(_presetWrap, "Details");

            MaterialLayout.CreateSpacer(_presetWrap, flexH: true);

            _readOnlyNotice = MaterialLayout.CreateSdfSurface(_presetWrap, "ReadOnlyNotice", MaterialTokens.PrimaryContainer, radius: 18f).rectTransform;
            MaterialLayout.SetLayout(_readOnlyNotice, height: 84f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(_readOnlyNotice, padding: new RectOffset(16, 16, 12, 12), expandWidth: true, expandHeight: true);
            var roTxt = MaterialLayout.CreateText(
                _readOnlyNotice,
                "<b>Built-in Defaults</b> are read-only for ranked Tour integrity. Click <b>+ Copy</b> above to fork an editable custom preset.",
                13.5f,
                MaterialTokens.OnPrimaryContainer,
                FontWeight.Medium,
                TextAlignmentOptions.TopLeft,
                wrap: true);
            MaterialLayout.SetLayout(roTxt, flexW: 1f, flexH: 1f);

            // --- Mode 3: DMX Channel Map (11F) ---
            _dmxWrap = MaterialLayout.CreateChild(_root, "DmxMapMode");
            MaterialLayout.SetLayout(_dmxWrap, flexW: 1f, flexH: 1f);
            MaterialLayout.AddVLayout(_dmxWrap, spacing: 8f, expandWidth: true, expandHeight: false);

            var dmxDefs = new (string Label, Color Dot)[]
            {
                ("Dimmer", MaterialTokens.OnSurface),
                ("Red", MaterialTokens.FretRedFill),
                ("Green", MaterialTokens.FretGreenFill),
                ("Blue", MaterialTokens.FretBlueFill),
                ("Yellow", MaterialTokens.FretYellowFill),
                ("Fog", MaterialTokens.OnSurfaceMuted),
                ("Strobe", MaterialTokens.Primary),
                ("Cue / Beat", MaterialTokens.FretOrangeFill),
            };

            for (int row = 0; row < 4; row++)
            {
                var pair = MaterialLayout.CreateChild(_dmxWrap, $"DmxPair_{row}");
                MaterialLayout.SetLayout(pair, height: 44f, flexW: 1f, flexH: 0f);
                MaterialLayout.AddHLayout(pair, spacing: 8f, expandWidth: true, expandHeight: true);
                for (int col = 0; col < 2; col++)
                {
                    int idx = row * 2 + col;
                    _dmxMapValues[idx] = CreateDmxCell(pair, dmxDefs[idx].Label, dmxDefs[idx].Dot);
                }
            }

            MaterialLayout.CreateSpacer(_dmxWrap, flexH: true);

            var dmxNoteCard = MaterialLayout.CreateSdfSurface(_dmxWrap, "DmxNote", MaterialTokens.SurfaceContainerHigh, radius: 18f).rectTransform;
            MaterialLayout.SetLayout(dmxNoteCard, height: 92f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(dmxNoteCard, padding: new RectOffset(14, 14, 12, 12), expandWidth: true, expandHeight: true);
            _dmxNoteTxt = MaterialLayout.CreateText(
                dmxNoteCard,
                "<b>sACN (E1.31):</b> Switch sub-tabs above to configure per-fixture 8-channel arrays (1 to 512) and instrument trigger channels.",
                13.5f,
                MaterialTokens.OnSurfaceVariant,
                FontWeight.Medium,
                TextAlignmentOptions.TopLeft,
                wrap: true);
            MaterialLayout.SetLayout(_dmxNoteTxt, flexW: 1f, flexH: 1f);

            SetMode(SettingsPreviewMode.None);
        }

        private static TextMeshProUGUI CreateStatCell(Transform parent, string label)
        {
            var box = MaterialLayout.CreateSdfSurface(parent, $"Stat_{label}", MaterialTokens.SurfaceContainerHigh, radius: 14f).rectTransform;
            MaterialLayout.AddHLayout(box, spacing: 6f, padding: new RectOffset(12, 12, 0, 0), align: TextAnchor.MiddleLeft);
            var l = MaterialLayout.CreateText(box, label, 13f, MaterialTokens.OnSurfaceVariant, FontWeight.Medium, allowOverflow: true);
            MaterialLayout.SetLayout(l, height: 20f, flexW: 1f, flexH: 0f);
            var v = MaterialLayout.CreateText(box, "On", 13f, MaterialTokens.OnSurface, FontWeight.Bold, TextAlignmentOptions.MidlineRight, allowOverflow: true);
            MaterialLayout.SetLayout(v, height: 20f, flexW: 0f, flexH: 0f);
            return v;
        }

        private static TextMeshProUGUI CreateInfoRow(Transform parent, string label)
        {
            var box = MaterialLayout.CreateSdfSurface(parent, $"Info_{label}", MaterialTokens.SurfaceContainerHigh, radius: 14f).rectTransform;
            MaterialLayout.SetLayout(box, height: 40f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(box, spacing: 8f, padding: new RectOffset(14, 14, 0, 0), align: TextAnchor.MiddleLeft);
            var l = MaterialLayout.CreateText(box, label, 13.5f, MaterialTokens.OnSurfaceVariant, FontWeight.Medium, allowOverflow: true);
            MaterialLayout.SetLayout(l, height: 20f, flexW: 1f, flexH: 0f);
            var v = MaterialLayout.CreateText(box, "-", 13.5f, MaterialTokens.OnSurface, FontWeight.Bold, TextAlignmentOptions.MidlineRight, allowOverflow: false);
            MaterialLayout.SetLayout(v, minW: 110f, height: 20f, flexW: 0f, flexH: 0f);
            return v;
        }

        private static TextMeshProUGUI CreateDmxCell(Transform parent, string label, Color dotColor)
        {
            var box = MaterialLayout.CreateSdfSurface(parent, $"Dmx_{label}", MaterialTokens.SurfaceContainerHigh, radius: 14f).rectTransform;
            MaterialLayout.AddHLayout(box, spacing: 7f, padding: new RectOffset(12, 12, 0, 0), align: TextAnchor.MiddleLeft);
            MaterialLayout.CreateStatusDot(box, dotColor, size: 9f);
            var l = MaterialLayout.CreateText(box, label, 13f, MaterialTokens.OnSurfaceVariant, FontWeight.Medium, allowOverflow: true);
            MaterialLayout.SetLayout(l, height: 20f, flexW: 1f, flexH: 0f);
            var v = MaterialLayout.CreateText(box, "Ch 1", 13.5f, MaterialTokens.OnSurface, FontWeight.Bold, TextAlignmentOptions.MidlineRight, allowOverflow: true);
            MaterialLayout.SetLayout(v, height: 20f, flexW: 0f, flexH: 0f);
            return v;
        }

        public void SetMode(SettingsPreviewMode mode, GameMode? trackGameMode = null, bool forceHitWindow = false, bool forceGroove = false, bool forceStarPower = false)
        {
            _mode = mode;
            bool visible = mode != SettingsPreviewMode.None;
            if (_root.gameObject.activeSelf != visible)
            {
                _root.gameObject.SetActive(visible);
            }

            _trackWrap.gameObject.SetActive(mode == SettingsPreviewMode.TrackPreview);
            _presetWrap.gameObject.SetActive(mode == SettingsPreviewMode.PresetInfo);
            _dmxWrap.gameObject.SetActive(mode == SettingsPreviewMode.DmxChannelMap);

            if (mode == SettingsPreviewMode.TrackPreview)
            {
                _headLeftTxt.text = "Live Track Preview";
                _headRightTxt.text = SettingsManager.Settings.VSync.Value ? "VSync On" : $"{SettingsManager.Settings.FpsCap.Value} FPS";
                ActivateTrackWorld(trackGameMode, forceHitWindow, forceGroove, forceStarPower);
                RefreshTrackStats();
            }
            else
            {
                DeactivateTrackWorld();
                if (mode == SettingsPreviewMode.PresetInfo)
                {
                    _headLeftTxt.text = "Preset Overview";
                    _headRightTxt.text = "Hot-Reload";
                }
                else if (mode == SettingsPreviewMode.DmxChannelMap)
                {
                    _headLeftTxt.text = "Active DMX Channel Map";
                    _headRightTxt.text = SettingsManager.Settings.DMXEnabled.Value ? "sACN On" : "sACN Off";
                    RefreshDmxMap();
                }
            }
        }

        public void RefreshActivePreview(BasePreset? activePreset = null, string? familyName = null, string? detailsSummary = null)
        {
            switch (_mode)
            {
                case SettingsPreviewMode.TrackPreview:
                    RefreshTrackStats();
                    break;
                case SettingsPreviewMode.DmxChannelMap:
                    RefreshDmxMap();
                    break;
                case SettingsPreviewMode.PresetInfo:
                    RefreshPresetInfo(activePreset, familyName ?? "Preset", detailsSummary ?? "-");
                    break;
            }
        }

        public void RefreshTrackStats()
        {
            var s = SettingsManager.Settings;
            if (s == null) return;

            _statBloom.text = s.DisableBloom.Value ? "Off" : "On";
            _statBloom.color = s.DisableBloom.Value ? MaterialTokens.OnSurfaceMuted : MaterialTokens.OnSurface;

            _statWindow.text = s.ShowHitWindow.Value ? "On" : "Off";
            _statWindow.color = s.ShowHitWindow.Value ? MaterialTokens.StageSage : MaterialTokens.OnSurfaceMuted;

            _statTrackFx.text = s.EnableTrackEffects.Value ? "On" : "Off";
            _statTrackFx.color = s.EnableTrackEffects.Value ? MaterialTokens.OnSurface : MaterialTokens.OnSurfaceMuted;

            _statLyrics.text = s.UseThreeLaneLyricsInHarmony.Value ? "3-Lane" : "Standard";
            _statLyrics.color = MaterialTokens.Primary;

            _headRightTxt.text = s.VSync.Value ? "VSync On" : (s.FpsCap.Value <= 0 ? "Unlimited" : $"{s.FpsCap.Value} FPS");
        }

        public void RefreshPresetInfo(BasePreset? preset, string familyName, string detailsSummary)
        {
            _presetFamilyVal.text = familyName;
            bool isDefault = preset == null || preset.DefaultPreset;
            _presetStatusVal.text = isDefault ? "Default (Locked)" : "Custom (Editable)";
            _presetStatusVal.color = isDefault ? MaterialTokens.Primary : MaterialTokens.StageSage;
            _presetExtraVal.text = detailsSummary;
            _readOnlyNotice.gameObject.SetActive(isDefault);

            if (preset is EnginePreset ep)
            {
                var hw = ep.FiveFretGuitar.HitWindow;
                double maxMs = Math.Max(15.0, hw.MaxWindow * 1000.0);
                double earlyMs = maxMs * Math.Clamp(hw.FrontToBackRatio, 0.25, 1.75) * 0.5;
                double lateMs = maxMs - earlyMs;
                float halfSpan = Mathf.Clamp((float) (maxMs / 260.0), 0.14f, 0.46f);
                _hwZoneRt.anchorMin = new Vector2(0.5f - halfSpan, 0f);
                _hwZoneRt.anchorMax = new Vector2(0.5f + halfSpan, 1f);
                _hwEarlyTxt.text = $"Early -{earlyMs:0} ms";
                _hwLateTxt.text = $"Late +{lateMs:0} ms";
                _headLeftTxt.text = "Engine Hit Window";
            }
            else
            {
                _hwZoneRt.anchorMin = new Vector2(0.22f, 0f);
                _hwZoneRt.anchorMax = new Vector2(0.78f, 1f);
                _hwEarlyTxt.text = familyName;
                _hwLateTxt.text = isDefault ? "Read-Only" : "Editable";
                _headLeftTxt.text = "Preset Overview";
            }
        }

        public void RefreshDmxMap()
        {
            var s = SettingsManager.Settings;
            if (s == null) return;

            static string FirstCh(int[]? arr) => arr != null && arr.Length > 0 ? $"Ch {arr[0]}" : "-";

            _dmxMapValues[0].text = FirstCh(s.DMXDimmerChannels.Value);
            _dmxMapValues[1].text = FirstCh(s.DMXRedChannels.Value);
            _dmxMapValues[2].text = FirstCh(s.DMXGreenChannels.Value);
            _dmxMapValues[3].text = FirstCh(s.DMXBlueChannels.Value);
            _dmxMapValues[4].text = FirstCh(s.DMXYellowChannels.Value);
            _dmxMapValues[5].text = FirstCh(s.DMXFogChannels.Value);
            _dmxMapValues[6].text = FirstCh(s.DMXStrobeChannels.Value);
            _dmxMapValues[7].text = $"{s.DMXCueChangeChannel.Value} / {s.DMXBeatlineChannel.Value}";

            _headRightTxt.text = s.DMXEnabled.Value ? $"Univ {s.DMXUniverseChannel.Value}" : "sACN Off";
            _headRightTxt.color = s.DMXEnabled.Value ? MaterialTokens.StageSage : MaterialTokens.Primary;
            _dmxNoteTxt.text = s.DMXEnabled.Value
                ? $"<b>sACN (E1.31) Active:</b> Universe {s.DMXUniverseChannel.Value} @ {s.DMXTargetFPS.Value} FPS · Pulse {s.DMXPulseDuration.Value} ms."
                : "<b>sACN (E1.31) Standby:</b> Enable DMX Stage Lighting to broadcast real-time venue lighting cues over your local network.";
        }

        private void ActivateTrackWorld(GameMode? mode, bool forceHitWindow, bool forceGroove, bool forceStarPower)
        {
            var worldContainer = SettingsMenu.Instance != null ? SettingsMenu.Instance.PreviewContainerWorld : null;
            if (worldContainer == null)
            {
                return;
            }

            if (_spawnedTrackObj == null)
            {
                try
                {
                    if (_cachedTrackPreviewPrefab == null)
                    {
                        _cachedTrackPreviewPrefab = Addressables.LoadAssetAsync<GameObject>("SettingPreviews/TrackPreview").WaitForCompletion();
                    }

                    if (_cachedTrackPreviewPrefab != null)
                    {
                        _spawnedTrackObj = UnityEngine.Object.Instantiate(_cachedTrackPreviewPrefab, worldContainer);
                        _fakeTrackPlayer = _spawnedTrackObj.GetComponentInChildren<FakeTrackPlayer>(true);
                    }
                }
                catch
                {
                    return;
                }
            }

            if (!worldContainer.gameObject.activeSelf)
            {
                worldContainer.gameObject.SetActive(true);
            }

            if (_spawnedTrackObj != null && !_spawnedTrackObj.activeSelf)
            {
                _spawnedTrackObj.SetActive(true);
            }

            if (_fakeTrackPlayer != null)
            {
                _fakeTrackPlayer.ForceShowHitWindow = forceHitWindow;
                _fakeTrackPlayer.ForceGroove = forceGroove;
                _fakeTrackPlayer.ForceStarPower = forceStarPower;
                if (mode.HasValue)
                {
                    _fakeTrackPlayer.SelectedGameMode = mode.Value;
                }
            }

            if (CameraPreviewTexture.PreviewTexture == null)
            {
                CameraPreviewTexture.SetAllPreviews();
            }

            _trackRawImage.texture = CameraPreviewTexture.PreviewTexture;
        }

        public void DeactivateTrackWorld()
        {
            var worldContainer = SettingsMenu.Instance != null ? SettingsMenu.Instance.PreviewContainerWorld : null;
            if (worldContainer != null && worldContainer.gameObject.activeSelf)
            {
                worldContainer.gameObject.SetActive(false);
            }
        }

        public void DisposeWorldPreview()
        {
            DeactivateTrackWorld();
            if (_spawnedTrackObj != null)
            {
                UnityEngine.Object.Destroy(_spawnedTrackObj);
                _spawnedTrackObj = null;
                _fakeTrackPlayer = null;
            }
        }
    }
}
