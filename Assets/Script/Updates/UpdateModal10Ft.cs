#nullable enable
using System;
using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using YARG.Core.Input;
using YARG.Helpers.Extensions;
using YARG.Menu.Navigation;
using YARG.UI.Material10Ft;

namespace YARG.Updates
{
    /// <summary>
    /// Dedicated Stage Noir V3 10-Foot Update Sheet (SortingOrder = 225).
    /// Displays target version, exact computed delta size + changed file count, SHA-256 verification badge,
    /// release summary &amp; highlights from stable.json, smooth live progress bar + MB/s readout,
    /// and 1-click Update &amp; Restart / Download in Background / Open Download Page controls.
    /// </summary>
    public sealed class UpdateModal10Ft : MonoBehaviour
    {
        private const int MODAL_SORTING_ORDER = 225;

        private sealed class ModalActionSpec
        {
            public string Label = string.Empty;
            public string? IconName;
            public bool IsPrimary;
            public bool IsDanger;
            public Action? OnClick;
        }

        private sealed class ModalButtonView
        {
            public SdfRoundedImage Bg = null!;
            public Image? Icon;
            public TextMeshProUGUI Label = null!;
            public ModalActionSpec Spec = null!;
        }

        private static UpdateModal10Ft? _instance;

        private RectTransform _root = null!;
        private CanvasGroup _rootGroup = null!;
        private CanvasGroup _scrimGroup = null!;
        private RectTransform _cardHost = null!;
        private RectTransform? _activeCard;
        private CanvasGroup? _activeCardGroup;
        private Sequence? _closeSequence;
        private NavigationScheme? _navScheme;

        // Live mutable widgets inside active card
        private TextMeshProUGUI? _eyebrowTxt;
        private TextMeshProUGUI? _deltaBadgeTxt;
        private RectTransform? _progressSectionRt;
        private ProgressBar? _progressBar;
        private RectTransform? _warningBannerRt;
        private TextMeshProUGUI? _warningBannerTxt;
        private RectTransform? _buttonsHostRt;

        private readonly List<ModalButtonView> _buttons = new List<ModalButtonView>();
        private int _focusedButtonIdx;
        private UpdateServiceState _renderedForState = (UpdateServiceState) (-1);
        private bool _renderedForAutoRestart;
        private bool _isOpen;
        private int _openedFrame = -1;

        public static bool IsOpen => _instance != null && _instance._isOpen && _instance.gameObject.activeInHierarchy;

        public static void Show()
        {
            var inst = EnsureInstance();
            inst.OpenSheet();
        }

        public static void Close()
        {
            if (_instance != null && _instance._isOpen)
            {
                _instance.CloseInternal();
            }
        }

        private static UpdateModal10Ft EnsureInstance()
        {
            if (_instance != null)
            {
                return _instance;
            }

            var go = new GameObject("UpdateModal10Ft_Root", typeof(RectTransform));
            DontDestroyOnLoad(go);
            MaterialLayout.ConfigureOverlayCanvas(go, MODAL_SORTING_ORDER, useV3Native1080p: true);

            _instance = go.AddComponent<UpdateModal10Ft>();
            _instance.BuildShell();
            return _instance;
        }

        private void BuildShell()
        {
            _root = MaterialLayout.CreateChild(transform, "UpdateModalRoot");
            MaterialLayout.Stretch(_root);
            _rootGroup = _root.gameObject.AddComponent<CanvasGroup>();

            var scrim = MaterialLayout.CreatePanel(
                _root,
                "UpdateModalScrim",
                new Color(10f / 255f, 8f / 255f, 7f / 255f, 0.80f),
                radius: 0,
                raycastTarget: true);
            MaterialLayout.Stretch(scrim);
            _scrimGroup = scrim.gameObject.AddComponent<CanvasGroup>();
            MaterialLayout.MakeInteractive(scrim, HandleDismissOrBackground, tactileFeedback: false);

            _cardHost = MaterialLayout.CreateChild(_root, "UpdateCardHost");
            MaterialLayout.Stretch(_cardHost);

            gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            UnsubscribeService();
            RemoveNavScheme();
            if (_instance == this)
            {
                _instance = null;
            }
        }

        private void Update()
        {
            if (!_isOpen || Time.frameCount == _openedFrame)
            {
                return;
            }

            var kb = Keyboard.current;
            if (kb == null)
            {
                return;
            }

            if (kb.escapeKey.wasPressedThisFrame)
            {
                HandleDismissOrBackground();
            }
            else if (kb.leftArrowKey.wasPressedThisFrame)
            {
                StepFocus(-1);
            }
            else if (kb.rightArrowKey.wasPressedThisFrame || kb.tabKey.wasPressedThisFrame)
            {
                StepFocus(1);
            }
            else if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)
            {
                ConfirmFocusedButton();
            }
        }

        private void OpenSheet()
        {
            _closeSequence?.Kill();
            _closeSequence = null;
            _rootGroup.DOKill();
            _scrimGroup.DOKill();
            _rootGroup.alpha = 1f;
            _rootGroup.interactable = true;
            _rootGroup.blocksRaycasts = true;

            _isOpen = true;
            _openedFrame = Time.frameCount;

            _cardHost.DestroyChildren();
            _buttons.Clear();
            MaterialLayout.ResetHoverGuardForNewScreen();

            if (!gameObject.activeSelf)
            {
                gameObject.SetActive(true);
            }
            transform.SetAsLastSibling();

            BuildCardLayout();
            SubscribeService();
            PushNavScheme();
            RefreshLiveDynamicSections(rebuildButtons: true);
        }

        private void CloseInternal()
        {
            if (!_isOpen)
            {
                return;
            }

            _isOpen = false;
            UnsubscribeService();
            RemoveNavScheme();

            _rootGroup.interactable = false;
            _rootGroup.blocksRaycasts = false;

            _closeSequence?.Kill();
            _closeSequence = null;

            if (MaterialMotion.ReducedMotion || !gameObject.activeInHierarchy)
            {
                _activeCard = null;
                _activeCardGroup = null;
                _cardHost.DestroyChildren();
                gameObject.SetActive(false);
                return;
            }

            var closingCard = _activeCard;
            _activeCard = null;
            _activeCardGroup = null;

            _closeSequence = DOTween.Sequence();
            _closeSequence.Join(_rootGroup.DOFade(0f, MaterialMotion.ModalOutSeconds).SetEase(Ease.OutQuad));
            if (closingCard != null)
            {
                closingCard.DOKill();
                _closeSequence.Join(closingCard.DOScale(0.96f, MaterialMotion.ModalOutSeconds).SetEase(Ease.OutQuad));
            }
            _closeSequence
                .SetUpdate(true)
                .SetLink(gameObject)
                .OnComplete(() =>
                {
                    _closeSequence = null;
                    if (!_isOpen)
                    {
                        _cardHost.DestroyChildren();
                        _rootGroup.alpha = 1f;
                        gameObject.SetActive(false);
                    }
                });
        }

        private void HandleDismissOrBackground()
        {
            var svc = UpdateService.Instance;
            if (svc.State is UpdateServiceState.Downloading or UpdateServiceState.Verifying)
            {
                // Closing the sheet mid-download seamlessly shifts to VS Code / Antigravity background download mode!
                svc.SwitchToBackgroundDownload();
            }
            CloseInternal();
        }

        private void SubscribeService()
        {
            UnsubscribeService();
            UpdateService.StateChanged += HandleServiceStateChanged;
            UpdateService.ProgressChanged += HandleServiceProgressChanged;
        }

        private void UnsubscribeService()
        {
            UpdateService.StateChanged -= HandleServiceStateChanged;
            UpdateService.ProgressChanged -= HandleServiceProgressChanged;
        }

        private void HandleServiceStateChanged()
        {
            if (!_isOpen) return;
            var svc = UpdateService.Instance;
            bool needButtonsRebuild = svc.State != _renderedForState || svc.AutoRestartOnComplete != _renderedForAutoRestart;
            RefreshLiveDynamicSections(rebuildButtons: needButtonsRebuild);
        }

        private void HandleServiceProgressChanged(UpdateProgress progress)
        {
            if (!_isOpen) return;
            BindProgressWidget(progress);
        }

        private void PushNavScheme()
        {
            RemoveNavScheme();
            if (Navigator.Instance == null)
            {
                return;
            }

            _navScheme = new NavigationScheme(new List<NavigationScheme.Entry>
            {
                new NavigationScheme.Entry(MenuAction.Green, "Menu.Common.Confirm", ConfirmFocusedButton),
                new NavigationScheme.Entry(MenuAction.Red, "Menu.Common.Back", HandleDismissOrBackground),
                new NavigationScheme.Entry(MenuAction.Left, "Menu.Common.Left", _ => StepFocus(-1)),
                new NavigationScheme.Entry(MenuAction.Right, "Menu.Common.Right", _ => StepFocus(1)),
                new NavigationScheme.Entry(MenuAction.Up, "Menu.Common.Up", _ => StepFocus(-1)),
                new NavigationScheme.Entry(MenuAction.Down, "Menu.Common.Down", _ => StepFocus(1)),
                new NavigationScheme.Entry(MenuAction.Blue, "Release Notes", () => UpdateService.Instance.OpenFallbackDownloadPage()),
            }, allowsMusicPlayer: true, suppressHelpBar: true);

            Navigator.Instance.PushSchemeImmediate(_navScheme);
        }

        private void RemoveNavScheme()
        {
            if (_navScheme != null && Navigator.Instance != null)
            {
                Navigator.Instance.RemoveScheme(_navScheme);
                _navScheme = null;
            }
        }

        // =========================================================================
        // STAGE NOIR V3 SHEET RENDERING
        // =========================================================================

        private void BuildCardLayout()
        {
            var svc = UpdateService.Instance;
            var pointer = svc.ChannelPointer;
            var plan = svc.DeltaPlan;
            string dot = MaterialTokens.MidDot();

            var card = MaterialLayout.CreateSdfSurface(
                _cardHost,
                "UpdateModalCard",
                MaterialTokens.SurfaceContainerLow,
                radius: 32f,
                borderColor: MaterialTokens.WithAlpha(MaterialTokens.Primary, 0.32f),
                borderThickness: 1.2f,
                shadowSoftness: 32f,
                shadowOffsetY: -12f,
                shadowAlpha: 0.58f,
                raycastTarget: true).rectTransform;

            card.anchorMin = new Vector2(0.5f, 0.5f);
            card.anchorMax = new Vector2(0.5f, 0.5f);
            card.pivot = new Vector2(0.5f, 0.5f);
            card.anchoredPosition = Vector2.zero;
            card.sizeDelta = new Vector2(780f, 340f);

            MaterialLayout.AddVLayout(
                card,
                spacing: 16f,
                padding: new RectOffset(34, 34, 28, 28),
                align: TextAnchor.UpperLeft,
                expandWidth: true,
                expandHeight: false);

            var csf = card.gameObject.AddComponent<ContentSizeFitter>();
            csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            _activeCard = card;
            _activeCardGroup = card.gameObject.AddComponent<CanvasGroup>();
            MaterialMotion.PlayModalEntrance(_scrimGroup, _activeCard, _activeCardGroup);

            // 1. Header Row (Eyebrow + Title + Subtitle + Esc Close Pill)
            var headerRow = MaterialLayout.CreateChild(card, "HeaderRow");
            MaterialLayout.SetLayout(headerRow, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(headerRow, spacing: 16f, align: TextAnchor.UpperLeft);

            var titleCol = MaterialLayout.CreateChild(headerRow, "TitleCol");
            MaterialLayout.SetLayout(titleCol, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(titleCol, spacing: 4f, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            var eyeRow = MaterialLayout.CreateChild(titleCol, "EyebrowRow");
            MaterialLayout.SetLayout(eyeRow, height: 20f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(eyeRow, spacing: 8f, align: TextAnchor.MiddleLeft);
            MaterialLayout.CreateIcon(eyeRow, "auto_awesome", 16f, MaterialTokens.Primary);
            _eyebrowTxt = MaterialLayout.CreateText(
                eyeRow,
                "FRETSHIFT DELTA UPDATE",
                12.5f,
                MaterialTokens.Primary,
                FontWeight.Bold,
                uppercase: true,
                allowOverflow: true);
            _eyebrowTxt.characterSpacing = 1.3f;
            MaterialLayout.SetLayout(_eyebrowTxt, height: 18f, flexW: 1f, flexH: 0f);

            string targetVer = svc.TargetVersionString;
            var headline = MaterialLayout.CreateDisplayText(
                titleCol,
                $"FretShift v{targetVer} Available",
                32f,
                MaterialTokens.OnSurface,
                FontWeight.Heavy);
            MaterialLayout.SetLayout(headline, height: MaterialLayout.SafeLineHeight(32f), flexW: 1f, flexH: 0f);

            string channelName = !string.IsNullOrWhiteSpace(pointer?.Channel) ? pointer!.Channel : "stable";
            string pubDate = FormatShortPublishDate(pointer?.PublishedAtUtc);
            string subMeta = !string.IsNullOrEmpty(pubDate)
                ? $"Installed: v{svc.CurrentVersionString} {dot} Channel: {channelName} {dot} Published {pubDate}"
                : $"Installed: v{svc.CurrentVersionString} {dot} Channel: {channelName}";
            var subTxt = MaterialLayout.CreateText(titleCol, subMeta, 14f, MaterialTokens.OnSurfaceVariant, FontWeight.Medium);
            MaterialLayout.SetLayout(subTxt, height: 20f, flexW: 1f, flexH: 0f);

            var closePill = MaterialLayout.CreateSdfPill(
                headerRow,
                "ClosePill",
                MaterialTokens.SurfaceContainerHigh,
                borderColor: MaterialTokens.WithAlpha(MaterialTokens.OutlineVariant, 0.55f),
                borderThickness: 1f,
                raycastTarget: true).rectTransform;
            MaterialLayout.SetLayout(closePill, height: 36f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(closePill, spacing: 6f, padding: new RectOffset(14, 14, 0, 0), align: TextAnchor.MiddleCenter);
            MaterialLayout.CreateFretPromptBadge(closePill, FretPromptKind.Red, 18f);
            MaterialLayout.SetLayout(
                MaterialLayout.CreateText(closePill, "Esc", 13f, MaterialTokens.OnSurface, FontWeight.Bold, allowOverflow: true),
                height: 18f);
            MaterialLayout.MakeInteractive(closePill, HandleDismissOrBackground);

            // 2. Delta Size & SHA-256 Badge Row
            var badgeRow = MaterialLayout.CreateChild(card, "BadgeRow");
            MaterialLayout.SetLayout(badgeRow, height: 36f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(badgeRow, spacing: 12f, align: TextAnchor.MiddleLeft, expandWidth: false, expandHeight: false);

            var deltaPill = MaterialLayout.CreateSdfPill(
                badgeRow,
                "DeltaSizePill",
                MaterialTokens.PrimaryContainer,
                borderColor: MaterialTokens.PrimarySubtleRing,
                borderThickness: 1f).rectTransform;
            MaterialLayout.SetLayout(deltaPill, height: 34f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(deltaPill, spacing: 8f, padding: new RectOffset(16, 16, 0, 0), align: TextAnchor.MiddleCenter);
            MaterialLayout.CreateIcon(deltaPill, "bolt", 16f, MaterialTokens.Primary);
            _deltaBadgeTxt = MaterialLayout.CreateText(
                deltaPill,
                BuildDeltaBadgeCopy(plan, pointer, dot),
                13.5f,
                MaterialTokens.OnPrimaryContainer,
                FontWeight.Bold,
                allowOverflow: true);
            MaterialLayout.SetLayout(_deltaBadgeTxt, height: 20f);

            var shaPill = MaterialLayout.CreateSdfPill(
                badgeRow,
                "ShaPill",
                MaterialTokens.TertiaryContainer).rectTransform;
            MaterialLayout.SetLayout(shaPill, height: 34f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddHLayout(shaPill, spacing: 8f, padding: new RectOffset(15, 15, 0, 0), align: TextAnchor.MiddleCenter);
            MaterialLayout.CreateIcon(shaPill, "verified_user", 16f, MaterialTokens.StageSage);
            MaterialLayout.SetLayout(
                MaterialLayout.CreateText(shaPill, $"Verified SHA-256 {dot} Auto-Rollback", 13f, MaterialTokens.StageSage, FontWeight.Bold, allowOverflow: true),
                height: 20f);

            // 3. Release Summary & Bullet Highlights Box
            var notesBox = MaterialLayout.CreateSdfSurface(
                card,
                "ReleaseNotesBox",
                MaterialTokens.SurfaceContainer,
                radius: 22f,
                borderColor: MaterialTokens.OutlineVariant,
                borderThickness: 1f).rectTransform;
            MaterialLayout.SetLayout(notesBox, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(
                notesBox,
                spacing: 10f,
                padding: new RectOffset(22, 22, 18, 18),
                align: TextAnchor.UpperLeft,
                expandWidth: true,
                expandHeight: false);

            string summaryText = !string.IsNullOrWhiteSpace(pointer?.Summary)
                ? pointer!.Summary
                : $"FretShift v{targetVer} update is ready to install.";
            var summaryLbl = MaterialLayout.CreateText(
                notesBox,
                summaryText,
                16f,
                MaterialTokens.OnSurface,
                FontWeight.SemiBold,
                wrap: true);
            MaterialLayout.SetLayout(summaryLbl, flexW: 1f, flexH: 0f, minH: 22f);

            if (pointer?.Highlights != null && pointer.Highlights.Count > 0)
            {
                int count = Math.Min(5, pointer.Highlights.Count);
                for (int i = 0; i < count; i++)
                {
                    string bulletText = pointer.Highlights[i];
                    if (string.IsNullOrWhiteSpace(bulletText)) continue;

                    var bRow = MaterialLayout.CreateChild(notesBox, $"Highlight_{i}");
                    MaterialLayout.SetLayout(bRow, flexW: 1f, flexH: 0f);
                    MaterialLayout.AddHLayout(bRow, spacing: 12f, align: TextAnchor.UpperLeft, expandWidth: false, expandHeight: false);

                    var dotHost = MaterialLayout.CreateChild(bRow, "BulletIconHost");
                    MaterialLayout.SetLayout(dotHost, width: 18f, height: 22f, flexW: 0f, flexH: 0f);
                    MaterialLayout.AddHLayout(dotHost, align: TextAnchor.MiddleCenter);
                    if (MaterialLayout.CreateIcon(dotHost, "check_circle", 16f, MaterialTokens.Primary) == null)
                    {
                        MaterialLayout.CreateStatusDot(dotHost, MaterialTokens.Primary, size: 7f);
                    }

                    var bTxt = MaterialLayout.CreateText(
                        bRow,
                        bulletText.Trim(),
                        14.5f,
                        MaterialTokens.OnSurfaceVariant,
                        FontWeight.Medium,
                        wrap: true);
                    MaterialLayout.SetLayout(bTxt, flexW: 1f, flexH: 0f, minH: 20f);
                }
            }

            // 4. Live Progress Section (hidden until download/verify/ready)
            _progressSectionRt = MaterialLayout.CreateSdfSurface(
                card,
                "ProgressSection",
                MaterialTokens.SurfaceContainer,
                radius: 20f).rectTransform;
            MaterialLayout.SetLayout(_progressSectionRt, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(
                _progressSectionRt,
                spacing: 8f,
                padding: new RectOffset(20, 20, 14, 16),
                align: TextAnchor.UpperLeft,
                expandWidth: true,
                expandHeight: false);
            _progressBar = new ProgressBar(barHeight: 11f, showCaptionRow: true);
            _progressBar.Mount(_progressSectionRt);
            _progressSectionRt.gameObject.SetActive(false);

            // 5. Warning / Read-Only / Schema Fallback Banner
            _warningBannerRt = MaterialLayout.CreateSdfSurface(
                card,
                "FallbackWarningBanner",
                MaterialTokens.WithAlpha(MaterialTokens.ErrorWarmCrimson, 0.14f),
                radius: 18f,
                borderColor: MaterialTokens.WithAlpha(MaterialTokens.ErrorWarmCrimson, 0.42f),
                borderThickness: 1f).rectTransform;
            MaterialLayout.SetLayout(_warningBannerRt, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(_warningBannerRt, spacing: 12f, padding: new RectOffset(18, 18, 12, 12), align: TextAnchor.MiddleLeft);
            MaterialLayout.CreateIcon(_warningBannerRt, "warning", 20f, MaterialTokens.ErrorWarmCrimson);
            _warningBannerTxt = MaterialLayout.CreateText(
                _warningBannerRt,
                string.Empty,
                14f,
                MaterialTokens.OnSurface,
                FontWeight.Medium,
                wrap: true);
            MaterialLayout.SetLayout(_warningBannerTxt, flexW: 1f, flexH: 0f, minH: 20f);
            _warningBannerRt.gameObject.SetActive(false);

            // 6. Bottom Action Buttons Strip
            _buttonsHostRt = MaterialLayout.CreateChild(card, "ButtonsRow");
            MaterialLayout.SetLayout(_buttonsHostRt, height: 54f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(_buttonsHostRt, spacing: 12f, align: TextAnchor.MiddleRight, expandWidth: false, expandHeight: false);
        }

        private void RefreshLiveDynamicSections(bool rebuildButtons)
        {
            var svc = UpdateService.Instance;
            string dot = MaterialTokens.MidDot();

            if (_eyebrowTxt != null)
            {
                _eyebrowTxt.text = svc.State switch
                {
                    UpdateServiceState.Downloading => svc.AutoRestartOnComplete
                        ? $"DOWNLOADING UPDATE {dot} AUTO-RESTART ARMED"
                        : $"DOWNLOADING IN BACKGROUND",
                    UpdateServiceState.Verifying => "VERIFYING CRYPTOGRAPHIC SHA-256",
                    UpdateServiceState.ReadyToRestart => "VERIFIED & STAGED - READY TO RESTART",
                    UpdateServiceState.LaunchingUpdater => "LAUNCHING FRETSHIFT UPDATER...",
                    UpdateServiceState.Error => "UPDATE ATTENTION REQUIRED",
                    _ => svc.RequiresManualFallback ? "MANUAL UPDATE PACKAGE" : "FRETSHIFT 1-CLICK DELTA UPDATE",
                };
            }

            if (_deltaBadgeTxt != null)
            {
                _deltaBadgeTxt.text = BuildDeltaBadgeCopy(svc.DeltaPlan, svc.ChannelPointer, dot);
            }

            bool showProgress = svc.State is UpdateServiceState.Downloading or UpdateServiceState.Verifying or UpdateServiceState.ReadyToRestart or UpdateServiceState.LaunchingUpdater;
            if (_progressSectionRt != null)
            {
                _progressSectionRt.gameObject.SetActive(showProgress);
                if (showProgress)
                {
                    if (svc.LatestProgress != null)
                    {
                        BindProgressWidget(svc.LatestProgress);
                    }
                    else if (svc.State == UpdateServiceState.ReadyToRestart)
                    {
                        _progressBar?.Bind(new ProgressBarProps(1f, "100% Verified SHA-256 - Ready to apply", "100%"));
                    }
                }
            }

            bool showWarning = svc.RequiresManualFallback || svc.State == UpdateServiceState.Error;
            if (_warningBannerRt != null && _warningBannerTxt != null)
            {
                _warningBannerRt.gameObject.SetActive(showWarning);
                if (showWarning)
                {
                    _warningBannerTxt.text = svc.State == UpdateServiceState.Error
                        ? $"Update error: {svc.LastErrorMessage ?? "Network or verification error."} You can retry or download the full portable zip from GitHub."
                        : (svc.FallbackReason ?? "Automatic in-place update is unavailable for this folder. Open the download page to update manually.");
                }
            }

            if (rebuildButtons)
            {
                RebuildActionButtons(svc);
            }

            if (_activeCard != null)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(_activeCard);
            }
        }

        private void BindProgressWidget(UpdateProgress progress)
        {
            if (_progressBar == null)
            {
                return;
            }

            string dot = MaterialTokens.MidDot();
            string leftLabel;
            if (progress.Phase == UpdateStagePhase.Downloading && progress.TotalDownloadBytes > 0)
            {
                string dlStr = $"{progress.DownloadedBytes / (1024.0 * 1024.0):0.0} / {progress.TotalDownloadBytes / (1024.0 * 1024.0):0.0} MB";
                string speedStr = progress.BytesPerSecond >= 1024 * 100
                    ? $" {dot} {progress.BytesPerSecond / (1024.0 * 1024.0):0.0} MB/s"
                    : string.Empty;
                leftLabel = $"Downloading {dlStr}{speedStr}";
            }
            else if (progress.Phase == UpdateStagePhase.Verifying)
            {
                leftLabel = $"Verifying SHA-256 ({progress.VerifiedFiles} / {progress.TotalChangedFiles} files)...";
            }
            else
            {
                leftLabel = progress.StatusText;
            }

            string rightPct = $"{Mathf.RoundToInt((float) (progress.Fraction * 100.0))}%";
            _progressBar.Bind(new ProgressBarProps((float) progress.Fraction, leftLabel, rightPct));
        }

        private void RebuildActionButtons(UpdateService svc)
        {
            if (_buttonsHostRt == null)
            {
                return;
            }

            _renderedForState = svc.State;
            _renderedForAutoRestart = svc.AutoRestartOnComplete;

            _buttonsHostRt.DestroyChildren();
            _buttons.Clear();

            var specs = new List<ModalActionSpec>();

            if (svc.RequiresManualFallback)
            {
                specs.Add(new ModalActionSpec
                {
                    Label = "Later",
                    OnClick = CloseInternal,
                });
                specs.Add(new ModalActionSpec
                {
                    Label = "Open Download Page",
                    IconName = "arrow_forward",
                    IsPrimary = true,
                    OnClick = () =>
                    {
                        svc.OpenFallbackDownloadPage();
                        CloseInternal();
                    },
                });
            }
            else if (svc.State is UpdateServiceState.Downloading or UpdateServiceState.Verifying)
            {
                specs.Add(new ModalActionSpec
                {
                    Label = "Cancel",
                    IsDanger = true,
                    OnClick = () => svc.CancelDownload(),
                });
                specs.Add(new ModalActionSpec
                {
                    Label = "Download in Background",
                    IconName = "sync",
                    IsPrimary = true,
                    OnClick = () =>
                    {
                        svc.SwitchToBackgroundDownload();
                        CloseInternal();
                    },
                });
            }
            else if (svc.State is UpdateServiceState.ReadyToRestart or UpdateServiceState.LaunchingUpdater)
            {
                specs.Add(new ModalActionSpec
                {
                    Label = "Later",
                    OnClick = CloseInternal,
                });
                specs.Add(new ModalActionSpec
                {
                    Label = "Restart Now",
                    IconName = "restart_alt",
                    IsPrimary = true,
                    OnClick = () => svc.ApplyStagedAndRestart(),
                });
            }
            else if (svc.State == UpdateServiceState.Error)
            {
                specs.Add(new ModalActionSpec
                {
                    Label = "Close",
                    OnClick = CloseInternal,
                });
                specs.Add(new ModalActionSpec
                {
                    Label = "Open Download Page",
                    OnClick = () => svc.OpenFallbackDownloadPage(),
                });
                specs.Add(new ModalActionSpec
                {
                    Label = "Retry Update",
                    IconName = "replay",
                    IsPrimary = true,
                    OnClick = () =>
                    {
                        if (svc.DeltaPlan != null)
                        {
                            svc.StartDownload(autoRestartOnComplete: true);
                        }
                        else
                        {
                            svc.CheckForUpdatesManual();
                        }
                    },
                });
            }
            else
            {
                // UpdateAvailable (default 1-click flow!)
                specs.Add(new ModalActionSpec
                {
                    Label = "Later",
                    OnClick = CloseInternal,
                });
                specs.Add(new ModalActionSpec
                {
                    Label = "Download in Background",
                    IconName = "sync",
                    OnClick = () =>
                    {
                        svc.StartDownload(autoRestartOnComplete: false);
                        CloseInternal();
                    },
                });
                specs.Add(new ModalActionSpec
                {
                    Label = "Update & Restart",
                    IconName = "bolt",
                    IsPrimary = true,
                    OnClick = () => svc.StartDownload(autoRestartOnComplete: true),
                });
            }

            int defaultFocus = specs.FindIndex(s => s.IsPrimary);
            _focusedButtonIdx = defaultFocus >= 0 ? defaultFocus : Math.Max(0, specs.Count - 1);

            for (int i = 0; i < specs.Count; i++)
            {
                ModalActionSpec spec = specs[i];
                var bg = MaterialLayout.CreateSdfPill(_buttonsHostRt, $"ModalBtn_{i}", MaterialTokens.SurfaceContainerHigh, raycastTarget: true);
                MaterialLayout.SetLayout(bg, height: 50f, flexW: 0f, flexH: 0f);
                MaterialLayout.AddHLayout(bg.rectTransform, spacing: 10f, padding: new RectOffset(24, 24, 0, 0), align: TextAnchor.MiddleCenter);

                Image? icon = null;
                if (!string.IsNullOrWhiteSpace(spec.IconName))
                {
                    icon = MaterialLayout.CreateIcon(bg.rectTransform, spec.IconName!, 19f, MaterialTokens.OnSurface);
                }

                var lbl = MaterialLayout.CreateDisplayText(
                    bg.rectTransform,
                    spec.Label,
                    16f,
                    MaterialTokens.OnSurface,
                    FontWeight.Heavy,
                    TextAlignmentOptions.Center,
                    allowOverflow: true);
                MaterialLayout.SetLayout(lbl, height: 22f);

                int captured = i;
                MaterialLayout.MakeInteractive(
                    bg.rectTransform,
                    onClick: () =>
                    {
                        _focusedButtonIdx = captured;
                        ConfirmFocusedButton();
                    },
                    onHover: () =>
                    {
                        if (_focusedButtonIdx != captured)
                        {
                            _focusedButtonIdx = captured;
                            ApplyButtonFocusVisuals();
                        }
                    });

                _buttons.Add(new ModalButtonView
                {
                    Bg = bg,
                    Icon = icon,
                    Label = lbl,
                    Spec = spec,
                });
            }

            ApplyButtonFocusVisuals();
        }

        private void StepFocus(int delta)
        {
            if (_buttons.Count <= 1 || delta == 0)
            {
                return;
            }

            _focusedButtonIdx = ((_focusedButtonIdx + delta) % _buttons.Count + _buttons.Count) % _buttons.Count;
            ApplyButtonFocusVisuals();
        }

        private void ConfirmFocusedButton()
        {
            if (!_isOpen || Time.frameCount == _openedFrame)
            {
                return;
            }

            if (_focusedButtonIdx >= 0 && _focusedButtonIdx < _buttons.Count)
            {
                _buttons[_focusedButtonIdx].Spec.OnClick?.Invoke();
            }
        }

        private void ApplyButtonFocusVisuals()
        {
            for (int i = 0; i < _buttons.Count; i++)
            {
                ModalButtonView btn = _buttons[i];
                bool focused = i == _focusedButtonIdx;

                if (focused)
                {
                    if (btn.Spec.IsPrimary)
                    {
                        btn.Bg.SetGradient(MaterialTokens.Primary, MaterialTokens.PrimaryGradientEnd, horizontal: false);
                        btn.Bg.SetBorder(2f, MaterialTokens.WithAlpha(Color.white, 0.42f));
                        btn.Bg.SetElevationShadow(16f, -5f, 0.34f, goldGlow: true);
                        btn.Label.color = MaterialTokens.OnPrimary;
                        if (btn.Icon != null) btn.Icon.color = MaterialTokens.OnPrimary;
                    }
                    else if (btn.Spec.IsDanger)
                    {
                        btn.Bg.ClearGradient();
                        btn.Bg.color = MaterialTokens.ErrorWarmCrimson;
                        btn.Bg.SetBorder(1.5f, MaterialTokens.WithAlpha(Color.white, 0.30f));
                        btn.Bg.SetElevationShadow(12f, -4f, 0.28f, goldGlow: false);
                        btn.Label.color = Color.white;
                        if (btn.Icon != null) btn.Icon.color = Color.white;
                    }
                    else
                    {
                        btn.Bg.ClearGradient();
                        btn.Bg.color = MaterialTokens.FocusSurface;
                        btn.Bg.SetBorder(0f, Color.clear);
                        btn.Bg.SetElevationShadow(12f, -4f, 0.28f, goldGlow: false);
                        btn.Label.color = MaterialTokens.OnFocusSurface;
                        if (btn.Icon != null) btn.Icon.color = MaterialTokens.OnFocusSurface;
                    }
                }
                else
                {
                    btn.Bg.ClearShadow();
                    if (btn.Spec.IsPrimary)
                    {
                        btn.Bg.ClearGradient();
                        btn.Bg.color = MaterialTokens.PrimaryContainer;
                        btn.Bg.SetBorder(1f, MaterialTokens.PrimarySubtleRing);
                        btn.Label.color = MaterialTokens.Primary;
                        if (btn.Icon != null) btn.Icon.color = MaterialTokens.Primary;
                    }
                    else if (btn.Spec.IsDanger)
                    {
                        btn.Bg.ClearGradient();
                        btn.Bg.color = MaterialTokens.WithAlpha(MaterialTokens.ErrorWarmCrimson, 0.16f);
                        btn.Bg.SetBorder(1f, MaterialTokens.WithAlpha(MaterialTokens.ErrorWarmCrimson, 0.45f));
                        btn.Label.color = MaterialTokens.ErrorWarmCrimson;
                        if (btn.Icon != null) btn.Icon.color = MaterialTokens.ErrorWarmCrimson;
                    }
                    else
                    {
                        btn.Bg.ClearGradient();
                        btn.Bg.color = MaterialTokens.SurfaceContainerHigh;
                        btn.Bg.SetBorder(0f, Color.clear);
                        btn.Label.color = MaterialTokens.OnSurface;
                        if (btn.Icon != null) btn.Icon.color = MaterialTokens.OnSurfaceVariant;
                    }
                }
            }
        }

        private static string BuildDeltaBadgeCopy(UpdateDeltaPlan? plan, UpdateChannelPointer? pointer, string dot)
        {
            if (plan != null && !plan.RequiresFallbackBrowserDownload)
            {
                int changedCount = plan.ChangedOrMissingFiles.Count;
                string sizeStr = UpdateDeltaEngine.FormatBytes(plan.DownloadBytes);
                string filesStr = $"{changedCount} changed file{(changedCount == 1 ? "" : "s")}";
                if (pointer != null && pointer.TotalGzipBytes > plan.DownloadBytes + 1024 * 1024)
                {
                    return $"{sizeStr} download ({filesStr}) {dot} Full build {UpdateDeltaEngine.FormatBytes(pointer.TotalGzipBytes)}";
                }
                return $"{sizeStr} download ({filesStr})";
            }

            if (pointer != null && pointer.TotalGzipBytes > 0)
            {
                return $"Full portable package {dot} {UpdateDeltaEngine.FormatBytes(pointer.TotalGzipBytes)}";
            }

            return "Delta update package";
        }

        private static string FormatShortPublishDate(string? isoUtc)
        {
            if (string.IsNullOrWhiteSpace(isoUtc))
            {
                return string.Empty;
            }

            string s = isoUtc!.Trim();
            return s.Length >= 10 ? s.Substring(0, 10) : s;
        }
    }
}
