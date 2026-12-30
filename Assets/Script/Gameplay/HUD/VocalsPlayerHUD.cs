// pattern: Imperative Shell
using System;
using System.Collections;
using System.Collections.Generic;
using YARG.Core.Engine.Vocals;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using YARG.Core.Game;
using YARG.Helpers.Extensions;
using YARG.Helpers.UI;
using YARG.Localization;
using YARG.Playback;
using YARG.Player;
using YARG.Settings;

namespace YARG.Gameplay.HUD
{
    public class VocalsPlayerHUD : GameplayBehaviour
    {
        public const float COMBO_METER_EASE_SPEED = 20f;

        [SerializeField]
        private Image _comboMeterFill;
        [SerializeField]
        private Image _starPowerFill;
        [SerializeField]
        private Image _starPowerPulse;

        [Space]
        [SerializeField]
        private TextMeshProUGUI _multiplierText;
        [SerializeField]
        private GameObject _multiplierTextContainer; // Required as the different multipliers are not the same object.
        [SerializeField]
        private TextNotifications _textNotifications;
        [SerializeField]
        private PlayerNameDisplay _playerNameDisplay;
        [SerializeField]
        private Image _multiplierRim;
        [SerializeField]
        private VocalSunburstEffects _sunburstEffects;
        [SerializeField]
        private Image _fcRing;
        [Header("Combo Rim Images")]
        [SerializeField]
        private Image _grooveRim;
        [SerializeField]
        private Image _starPowerRim;

        [SerializeField]
        private HarmonyMeterGroup _harmonyMeters;
        [SerializeField]
        private RectTransform _harmonyNotificationContainer;
        private Vector3? _originalNotificationPosition;

        private Sequence _multiplierIncreaseSequence;
        private bool     _isSp;
        private bool     _isFc = true;
        private int      _multiplier = 1;

        private float _comboMeterFillTarget;

        private Coroutine _hudCoroutine;

        private bool                             _shouldPulse;
        private bool                             _hudShowing = true;
        private TextMeshProUGUI[] _textCache;
        private TrackPlayerMenu _playerMenu;

        public bool IsPlayerMenuOpen => _playerMenu?.IsOpen == true;
        public bool WasPlayerMenuClosedThisFrame => _playerMenu != null && _playerMenu.ClosedFrame == Time.frameCount;
        public TrackPlayerMenu PlayerMenu => _playerMenu;

        public void CreatePlayerMenu(YargPlayer player, GameManager gameManager, int vocalIndex, int totalVocalists = 1)
        {
            if (_playerMenu != null)
            {
                return;
            }

            // Parent to _vocalImage (top Vocal Track strip) rather than this rotating VocalsPlayerHUD
            // so tambourine/percussion 90-degree HUD flips never hide the overshell.
            // When 2 vocalists are active, Singer 1 docks Top-Left and Singer 2 docks Top-Right
            // so both overshells can open simultaneously with zero overlap!
            Transform hostParent = (transform.parent != null && transform.parent.parent is RectTransform vocalTrackStrip)
                ? vocalTrackStrip
                : (transform.parent ?? transform);

            var go = new GameObject($"VocalsOvershellMenu_{vocalIndex}", typeof(RectTransform));
            go.layer = 5;
            go.transform.SetParent(hostParent, false);
            _playerMenu = go.AddComponent<TrackPlayerMenu>();
            if (totalVocalists >= 2 && vocalIndex == 0)
            {
                _playerMenu.InitializeDockedTopLeft(
                    player,
                    gameManager,
                    leftOffsetPx: 20f,
                    topOffsetPx: 10f,
                    widthPx: 268f);
            }
            else
            {
                int rightSlot = totalVocalists >= 2 ? 0 : vocalIndex;
                _playerMenu.InitializeDockedTopRight(
                    player,
                    gameManager,
                    rightOffsetPx: 20f + (rightSlot * 284f),
                    topOffsetPx: 10f,
                    widthPx: 268f);
            }

            _playerMenu.Closed += immediate => gameManager?.NotifyTrackOvershellClosed(immediate);
        }

        public void ApplyDualVocalistIdentity(int vocalIndex, int totalVocalists)
        {
            if (totalVocalists < 2)
            {
                _playerNameDisplay?.SetDualVocalistAccent(null);
                return;
            }

            Color accent = YARG.UI.Material10Ft.MaterialTokens.GetVocalistAccent(vocalIndex);
            if (_multiplierRim != null)
            {
                _multiplierRim.color = accent;
            }
            if (_comboMeterFill != null)
            {
                _comboMeterFill.color = accent;
            }
            _playerNameDisplay?.SetDualVocalistAccent(accent);
        }

        public void OpenPlayerMenu(IReadOnlyList<PlayerMenuItem> items)
        {
            if (_playerMenu == null)
            {
                return;
            }

            _playerMenu.SetItems(items);
            _playerMenu.Open();
        }

        public void ClosePlayerMenu(bool immediate = false)
        {
            if (immediate)
            {
                _playerMenu?.HideImmediate();
            }
            else
            {
                _playerMenu?.Close();
            }
        }

        public void RefreshPlayerMenu() => _playerMenu?.Refresh();

        public void SetPlayerMenuItems(IReadOnlyList<PlayerMenuItem> items) => _playerMenu?.SetItems(items);

        public void PushPlayerSubMenu(IReadOnlyList<PlayerMenuItem> items, Func<string> badgeTextGetter = null) =>
            _playerMenu?.PushSubMenu(items, badgeTextGetter);

        public bool PopPlayerSubMenu() => _playerMenu != null && _playerMenu.PopSubMenu();

        public void HideVocalStripContainerIfPresent()
        {
            if (transform.parent != null && transform.parent.parent != null)
            {
                transform.parent.parent.gameObject.SetActive(false);
            }
        }

        public void Initialize(EnginePreset enginePreset)
        {
            GameManager.BeatEventHandler.Visual.Subscribe(_sunburstEffects.PulseSunburst, BeatEventType.StrongBeat);

            _multiplierIncreaseSequence = DOTween.Sequence(_multiplierTextContainer)
                .Append(_multiplierTextContainer.transform.DOScale(1.75f, 0.15f))
                .Join(_multiplierTextContainer.transform.DOLocalMoveX(-30f, 0.15f))
                .Append(_multiplierTextContainer.transform.DOScale(1f, 0.15f))
                .Join(_multiplierTextContainer.transform.DOLocalMoveX(0f, 0.15f))
                .SetAutoKill(false)
                .Pause()
                .SetLink(gameObject);
            _sunburstEffects.SetSunburstEffects(false, false, 1);
            _textCache = MultiplierTextHelper.CreateMultiplierTextCache(EnginePreset.DEFAULT_MAX_MULTIPLIER, _multiplierText, GameManager.Players.Count > 1);

            if (enginePreset == EnginePreset.Default)
            {
                // Don't change combo meter fill color if it's the default
            }
            else if (enginePreset == EnginePreset.Casual)
            {
                _comboMeterFill.color = new Color(0.9f, 0.3f, 0.9f);
            }
            else if (enginePreset == EnginePreset.Precision)
            {
                _comboMeterFill.color = new Color(1.0f, 0.9f, 0.0f);
            }
            else
            {
                // Otherwise, it must be a custom preset
                _comboMeterFill.color = new Color(1.0f, 0.25f, 0.25f);
            }

            _starPowerFill.fillAmount = 0f;
        }

        private void Update()
        {
            // Update combo meter
            if (_comboMeterFillTarget == 0f)
            {
                // Go to zero instantly
                _comboMeterFill.fillAmount = 0f;
            }
            else
            {
                _comboMeterFill.fillAmount = Mathf.Lerp(_comboMeterFill.fillAmount,
                    _comboMeterFillTarget, Time.deltaTime * COMBO_METER_EASE_SPEED);
            }

            // Update pulse
            if (_shouldPulse)
            {
                float pulse = 1 - (float) GameManager.BeatEventHandler.Visual.StrongBeat.CurrentPercentage;
                _starPowerPulse.color = Color.white.WithAlpha(pulse);
            }
            else
            {
                _starPowerPulse.color = Color.white.WithAlpha(0);
            }

            if (!_isFc)
            {
                var spRimAlpha = Mathf.Clamp01(_starPowerRim.color.a + (_isSp ? 1 : -1) * 3f * Time.deltaTime);
                var grooveRimAlpha = Mathf.Clamp01(_grooveRim.color.a + (!_isSp && _multiplier == 4 ? 1 : -1) * 3f * Time.deltaTime);

                _grooveRim.color = Color.white.WithAlpha(grooveRimAlpha);
                _starPowerRim.color = Color.white.WithAlpha(spRimAlpha);
            }
        }

        public void UpdateInfo(float phrasePercent, int multiplier,
            float starPowerPercent, bool isStarPowerActive)
        {
            _comboMeterFillTarget = phrasePercent;

            _starPowerFill.fillAmount = starPowerPercent;
            _starPowerPulse.fillAmount = starPowerPercent;

            _shouldPulse = isStarPowerActive || starPowerPercent >= 0.5;


            _sunburstEffects.SetSunburstEffects(multiplier == 4 && !isStarPowerActive, isStarPowerActive, multiplier);

            if (multiplier == _multiplier && isStarPowerActive == _isSp)
            {
                return;
            }
            _multiplierText.enabled = false;

            if (multiplier > 1)
            {
                _multiplierText = _textCache[multiplier - 2];
                _multiplierText.enabled = true;
                if (isStarPowerActive == _isSp && multiplier > _multiplier)
                {
                    _multiplierIncreaseSequence.Restart();
                }
            }
            _multiplier = multiplier;
            _isSp = isStarPowerActive;
        }

        public static string GetVocalPerformanceText(double hitPercent)
        {
            string performanceKey = hitPercent switch
            {
                >= 1f => "Awesome",
                >= 0.8f => "Strong",
                >= 0.7f => "Good",
                >= 0.6f => "Okay",
                >= 0.1f => "Messy",
                _ => "Awful"
            };

            return Localize.Key("Gameplay.Vocals.Performance", performanceKey);
        }

        public void SetHUDShowing(bool show)
        {
            if (_hudShowing == show)
            {
                return;
            }

            _hudShowing = show;

            if (_hudCoroutine != null)
            {
                StopCoroutine(_hudCoroutine);
            }

            _hudCoroutine = StartCoroutine(ShowHUD(_hudShowing));
        }

        private IEnumerator ShowHUD(bool show)
        {
            if (show)
            {
                yield return transform
                    .DORotate(new Vector3(0f, 0f, 0f), 0.25f)
                    .WaitForCompletion();
            }
            else
            {
                yield return transform
                    .DORotate(new Vector3(90f, 0f, 0f), 0.25f)
                    .WaitForCompletion();
            }

            _hudCoroutine = null;
        }

        public void ShowPlayerName(YargPlayer player, IReadOnlyList<int> needleIds, IReadOnlyList<bool> connectedSlots = null)
        {
            _playerNameDisplay.ShowPlayer(player, needleIds, connectedSlots);
        }

        public void InitializeHarmonyMeters(IReadOnlyList<bool> availableParts, IReadOnlyList<Color> colors)
        {
            _harmonyMeters.gameObject.SetActive(true);
            _harmonyMeters.Initialize(availableParts, colors);
            _originalNotificationPosition ??= _harmonyNotificationContainer.localPosition;
            _harmonyMeters.PositionFeedbackBelow(_harmonyNotificationContainer, _originalNotificationPosition.Value);
            _playerNameDisplay.AlignNameAndNeedleWith(_harmonyNotificationContainer);
        }

        public void UpdateHarmonyMeter(int partIndex, HarmonyMeterState state, Color color)
        {
            _harmonyMeters.SetPartColor(partIndex, color);
            _harmonyMeters.RenderPart(partIndex, state, Time.deltaTime);
        }

        public void ResetHarmonyMeters()
        {
            _harmonyMeters.ResetVisuals();
        }

        public void ShowPartyVocalsGrade(PhraseGrade grade, int combo)
        {
            string key = grade switch
            {
                PhraseGrade.Awesome => "Awesome",
                PhraseGrade.DoubleAwesome => "DoubleAwesome",
                PhraseGrade.TripleAwesome => "TripleAwesome",
                _ => null
            };
            if (key != null)
                _textNotifications.ShowVocalPhraseResult(Localize.Key("Gameplay.Vocals.Performance", key), combo);
        }

        public void ShowPhraseHit(double hitPercent, int combo, bool showResult = true)
        {
            if (!SettingsManager.Settings.DisableTextNotifications.Value)
            {
                _textNotifications.UpdateNoteStreak(combo);
            }
            if (!showResult) return;

            var resultText = GetVocalPerformanceText(hitPercent);
            _textNotifications.ShowVocalPhraseResult(resultText, combo);
        }

        public void ShowNotification(TextNotificationType notificationType)
        {
            _textNotifications.ShowNotification(notificationType);
        }

        public void SetFullCombo(bool isFullCombo)
        {
            _isFc = isFullCombo;
            if (isFullCombo)
            {
                _fcRing.gameObject.SetActive(true);
            }
            else
            {
                // Instantly show the SP rim if in star power
                if (_isSp)
                {
                    _starPowerRim.color = Color.white.WithAlpha(1f);
                }
                _fcRing.gameObject.SetActive(false);
            }
        }

        protected override void GameplayDestroy()
        {
            _multiplierIncreaseSequence?.Kill();
            if (_playerMenu != null)
            {
                Destroy(_playerMenu.gameObject);
                _playerMenu = null;
            }
        }
    }
}