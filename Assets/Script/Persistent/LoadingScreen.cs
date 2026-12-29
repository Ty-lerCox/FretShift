using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using YARG.Core.Logging;
using YARG.Helpers;
using YARG.Input;
using YARG.Integration;
using YARG.Localization;
using YARG.Menu.Navigation;
using YARG.Menu.Persistent;
using YARG.Song;
using YARG.UI.Material10Ft;

namespace YARG
{
    public class LoadingScreen : MonoSingleton<LoadingScreen>
    {
        public TextMeshProUGUI LoadingPhrase;
        public TextMeshProUGUI SubPhrase;

        public static bool IsActive => Instance.gameObject.activeSelf;

        private bool _v3Mounted;
        private RectTransform _scanBeamRt;
        private Graphic _statusDotImg;
        private float _animTime;

        protected override void SingletonAwake()
        {
            // This object owns an override-sorting canvas, so the raycaster on the
            // parent canvas cannot use its full-screen image as an input blocker.
            if (GetComponent<GraphicRaycaster>() == null)
            {
                gameObject.AddComponent<GraphicRaycaster>();
            }

            UpgradeToV3StageNoir();
        }

        private void Update()
        {
            if (!_v3Mounted || _scanBeamRt == null)
            {
                return;
            }

            _animTime += Time.unscaledDeltaTime;

            // Smooth sweeping Studio Gold indeterminate progress beam
            float cycle = Mathf.Repeat(_animTime * 0.58f, 1f);
            float eased = cycle < 0.5f
                ? 2f * cycle * cycle
                : 1f - Mathf.Pow(-2f * cycle + 2f, 2f) * 0.5f;

            const float beamWidth = 0.34f;
            float minX = Mathf.Lerp(-beamWidth, 1f, eased);
            float maxX = minX + beamWidth;
            _scanBeamRt.anchorMin = new Vector2(Mathf.Clamp01(minX), 0f);
            _scanBeamRt.anchorMax = new Vector2(Mathf.Clamp01(maxX), 1f);
            _scanBeamRt.offsetMin = Vector2.zero;
            _scanBeamRt.offsetMax = Vector2.zero;

            if (_statusDotImg != null)
            {
                float pulse = 0.68f + 0.32f * Mathf.Sin(_animTime * 4.2f);
                _statusDotImg.color = MaterialTokens.WithAlpha(MaterialTokens.Primary, pulse);
            }

            if (SubPhrase != null)
            {
                bool hasSub = !string.IsNullOrWhiteSpace(SubPhrase.text);
                if (SubPhrase.gameObject.activeSelf != hasSub)
                {
                    SubPhrase.gameObject.SetActive(hasSub);
                }
            }
        }

        /// <summary>
        /// Upgrades the legacy PersistentScene loading screen in place to FretShift AAA UI v3
        /// (Warm Studio Obsidian stage backdrop, Studio Gold Highway-F lockup, GPU-SDF obsidian
        /// status pill card, Outfit / Plus Jakarta Sans typography, and sweeping Studio Gold scan bar)
        /// while keeping <see cref="LoadingPhrase"/> and <see cref="SubPhrase"/> references intact.
        /// </summary>
        private void UpgradeToV3StageNoir()
        {
            if (_v3Mounted)
            {
                return;
            }

            try
            {
                var root = (RectTransform) transform;

                // Disable legacy 16:9 AspectRatioFitter stretching so the backdrop fills any screen cleanly
                if (TryGetComponent<AspectRatioFitter>(out var fitter))
                {
                    fitter.enabled = false;
                }

                // Configure crisp 1920x1080 V3 Canvas & GPU-SDF shader channels at top sorting order
                MaterialLayout.ConfigureOverlayCanvas(gameObject, sortingOrder: 32000, useV3Native1080p: true);
                MaterialLayout.Stretch(root);

                // Replace raw background image tint with solid Warm Studio Obsidian floor
                if (TryGetComponent<Image>(out var rootImg))
                {
                    rootImg.sprite = null;
                    rootImg.color = MaterialTokens.SurfaceContainerLowest;
                    rootImg.raycastTarget = true;
                }

                // Hide the legacy raw full-screen Logo child (Splash_Logo.png already paints frame 0 before Awake)
                for (int i = 0; i < transform.childCount; i++)
                {
                    var child = transform.GetChild(i);
                    if (child.gameObject == LoadingPhrase?.gameObject ||
                        child.gameObject == SubPhrase?.gameObject)
                    {
                        continue;
                    }

                    if (string.Equals(child.name, "Logo", StringComparison.OrdinalIgnoreCase))
                    {
                        child.gameObject.SetActive(false);
                    }
                }

                // 1. Full-bleed V3 2560x1440 Stage Noir Backdrop
                var backdropRt = MaterialLayout.CreateChild(root, "V3StageBackdrop");
                MaterialLayout.Stretch(backdropRt);
                var backdropRaw = backdropRt.gameObject.AddComponent<RawImage>();
                backdropRaw.raycastTarget = false;
                var stageTex = V3AssetCache.GetMainMenuStageBackdrop();
                if (stageTex != null)
                {
                    backdropRaw.texture = stageTex;
                    backdropRaw.color = new Color(0.76f, 0.74f, 0.72f, 1f);
                }
                else
                {
                    backdropRaw.color = MaterialTokens.Surface;
                }

                // 2. Warm Studio Obsidian Atmospheric Scrims & Radial Gold Wash
                var topBottomScrim = MaterialLayout.CreateSdfSurface(
                    root,
                    "V3VerticalScrim",
                    MaterialTokens.WithAlpha(MaterialTokens.SurfaceContainerLowest, 0.72f),
                    radius: 0f,
                    gradientEndColor: MaterialTokens.WithAlpha(MaterialTokens.SurfaceContainerLowest, 0.90f),
                    horizontalGradient: false,
                    raycastTarget: false);
                MaterialLayout.Stretch(topBottomScrim.rectTransform);

                var leftRightScrim = MaterialLayout.CreateSdfSurface(
                    root,
                    "V3LeftScrim",
                    MaterialTokens.WithAlpha(MaterialTokens.SurfaceContainerLowest, 0.86f),
                    radius: 0f,
                    gradientEndColor: MaterialTokens.WithAlpha(MaterialTokens.SurfaceContainerLowest, 0.24f),
                    horizontalGradient: true,
                    raycastTarget: false);
                MaterialLayout.Stretch(leftRightScrim.rectTransform);

                var radial = MaterialTokens.GetRadialGlowSprite();
                if (radial != null)
                {
                    var goldWashRt = MaterialLayout.CreateChild(root, "V3GoldAmbientWash");
                    goldWashRt.anchorMin = new Vector2(0.18f, 0.22f);
                    goldWashRt.anchorMax = new Vector2(0.82f, 0.92f);
                    goldWashRt.offsetMin = Vector2.zero;
                    goldWashRt.offsetMax = Vector2.zero;
                    var goldImg = goldWashRt.gameObject.AddComponent<Image>();
                    goldImg.sprite = radial;
                    goldImg.color = MaterialTokens.WithAlpha(MaterialTokens.Primary, 0.10f);
                    goldImg.raycastTarget = false;
                }

                // 3. Centered V3 Studio Hero Lockup (Upper-Center Optical Focal Zone)
                var heroWrap = MaterialLayout.CreateChild(root, "V3BrandHero");
                heroWrap.anchorMin = new Vector2(0.5f, 0.56f);
                heroWrap.anchorMax = new Vector2(0.5f, 0.56f);
                heroWrap.pivot = new Vector2(0.5f, 0.5f);
                heroWrap.anchoredPosition = Vector2.zero;
                heroWrap.sizeDelta = new Vector2(920f, 180f);
                MaterialLayout.AddHLayout(heroWrap, spacing: 30f, align: TextAnchor.MiddleCenter);

                var markSprite = FretShiftBranding.GetMarkSprite();
                if (markSprite != null)
                {
                    var markRt = MaterialLayout.CreateChild(heroWrap, "V3HeroMark");
                    MaterialLayout.SetLayout(markRt, width: 112f, height: 112f, flexW: 0f, flexH: 0f);
                    var markImg = markRt.gameObject.AddComponent<Image>();
                    markImg.sprite = markSprite;
                    markImg.preserveAspect = true;
                    markImg.raycastTarget = false;
                }

                var titleCol = MaterialLayout.CreateChild(heroWrap, "V3HeroWords");
                MaterialLayout.SetLayout(titleCol, flexW: 0f, flexH: 0f);
                MaterialLayout.AddVLayout(titleCol, spacing: 8f, align: TextAnchor.MiddleLeft, expandWidth: false, expandHeight: false);

                var wordmark = MaterialLayout.CreateDisplayText(
                    titleCol,
                    "<color=#F6F3EC>FRET</color><color=#F5BC4E>SHIFT</color>",
                    88f,
                    MaterialTokens.OnSurface,
                    FontWeight.Heavy,
                    TextAlignmentOptions.MidlineLeft,
                    uppercase: false,
                    allowOverflow: true);
                wordmark.richText = true;
                wordmark.characterSpacing = 4.5f;
                MaterialLayout.SetLayout(wordmark, height: 92f, flexW: 0f, flexH: 0f);

                var lineage = MaterialLayout.CreateText(
                    titleCol,
                    "A YARG FORK  ·  REAL GUITAR 22  ·  RUNTIME TRANSPOSE",
                    15.5f,
                    MaterialTokens.OnSurfaceVariant,
                    FontWeight.SemiBold,
                    TextAlignmentOptions.MidlineLeft,
                    uppercase: true,
                    allowOverflow: true);
                lineage.characterSpacing = 4.0f;
                MaterialLayout.SetLayout(lineage, height: 24f, flexW: 0f, flexH: 0f);

                // 4. Sleek GPU-SDF Warm Obsidian Status Pill Card (Lower Center - Startup & Song Scanning)
                var cardSdf = MaterialLayout.CreateSdfSurface(
                    root,
                    "V3LoadingStatusCard",
                    MaterialTokens.GlassModalLow,
                    radius: MaterialTokens.RadiusCardLarge,
                    borderColor: MaterialTokens.PrimarySubtleRing,
                    borderThickness: 1.5f,
                    shadowSoftness: 32f,
                    shadowOffsetY: -10f,
                    shadowAlpha: 0.50f,
                    raycastTarget: false);
                var cardRt = cardSdf.rectTransform;
                cardRt.anchorMin = new Vector2(0.5f, 0f);
                cardRt.anchorMax = new Vector2(0.5f, 0f);
                cardRt.pivot = new Vector2(0.5f, 0f);
                cardRt.anchoredPosition = new Vector2(0f, 118f);
                cardRt.sizeDelta = new Vector2(820f, 154f);
                MaterialLayout.AddVLayout(
                    cardRt,
                    spacing: 12f,
                    padding: new RectOffset(34, 34, 24, 24),
                    align: TextAnchor.MiddleLeft,
                    expandWidth: true,
                    expandHeight: false);

                // Top Row: Pulsing Studio Gold Dot + LoadingPhrase
                var phraseRow = MaterialLayout.CreateChild(cardRt, "PhraseRow");
                MaterialLayout.SetLayout(phraseRow, height: 38f, flexW: 1f, flexH: 0f);
                MaterialLayout.AddHLayout(phraseRow, spacing: 14f, align: TextAnchor.MiddleLeft, expandWidth: false, expandHeight: false);

                var dotRt = MaterialLayout.CreateStatusDot(phraseRow, MaterialTokens.Primary, size: 12f);
                _statusDotImg = dotRt.GetComponent<Graphic>();

                if (LoadingPhrase != null)
                {
                    LoadingPhrase.transform.SetParent(phraseRow, false);
                    LoadingPhrase.transform.localScale = Vector3.one;
                    var displayFont = MaterialTokens.GetDisplayFont();
                    if (displayFont != null)
                    {
                        LoadingPhrase.font = displayFont;
                    }
                    LoadingPhrase.fontSize = 26f;
                    LoadingPhrase.fontWeight = FontWeight.Bold;
                    LoadingPhrase.color = MaterialTokens.OnSurface;
                    LoadingPhrase.alignment = TextAlignmentOptions.MidlineLeft;
                    LoadingPhrase.textWrappingMode = TextWrappingModes.NoWrap;
                    LoadingPhrase.overflowMode = TextOverflowModes.Ellipsis;
                    MaterialLayout.SetLayout(LoadingPhrase, height: 36f, flexW: 1f, flexH: 0f);
                }

                // Middle Row: SubPhrase (track / folder / source progress)
                if (SubPhrase != null)
                {
                    SubPhrase.transform.SetParent(cardRt, false);
                    SubPhrase.transform.localScale = Vector3.one;
                    var uiFont = MaterialTokens.GetUiFont();
                    if (uiFont != null)
                    {
                        SubPhrase.font = uiFont;
                    }
                    SubPhrase.fontSize = 16f;
                    SubPhrase.fontWeight = FontWeight.Medium;
                    SubPhrase.color = MaterialTokens.OnSurfaceVariant;
                    SubPhrase.alignment = TextAlignmentOptions.MidlineLeft;
                    SubPhrase.textWrappingMode = TextWrappingModes.NoWrap;
                    SubPhrase.overflowMode = TextOverflowModes.Ellipsis;
                    MaterialLayout.SetLayout(SubPhrase, height: 24f, flexW: 1f, flexH: 0f);
                }

                // Bottom Row: Sweeping Studio Gold Progress Pill Track
                var trackSdf = MaterialLayout.CreateSdfPill(
                    cardRt,
                    "ScanProgressTrack",
                    MaterialTokens.SurfaceContainerHigh,
                    raycastTarget: false);
                MaterialLayout.SetLayout(trackSdf, height: 7f, flexW: 1f, flexH: 0f);

                var beamSdf = MaterialLayout.CreateSdfSurface(
                    trackSdf.rectTransform,
                    "ScanProgressBeam",
                    MaterialTokens.Primary,
                    radius: MaterialTokens.RadiusFullPill,
                    gradientEndColor: MaterialTokens.OnPrimaryContainer,
                    horizontalGradient: true,
                    raycastTarget: false);
                _scanBeamRt = beamSdf.rectTransform;
                _scanBeamRt.anchorMin = new Vector2(0f, 0f);
                _scanBeamRt.anchorMax = new Vector2(0.34f, 1f);
                _scanBeamRt.offsetMin = Vector2.zero;
                _scanBeamRt.offsetMax = Vector2.zero;

                // 5. Quiet Bottom-Right V3 Attribution Watermark
                var footerWrap = MaterialLayout.CreateChild(root, "V3FooterBrand");
                footerWrap.anchorMin = new Vector2(1f, 0f);
                footerWrap.anchorMax = new Vector2(1f, 0f);
                footerWrap.pivot = new Vector2(1f, 0f);
                footerWrap.anchoredPosition = new Vector2(-52f, 28f);
                footerWrap.sizeDelta = new Vector2(360f, 28f);
                MaterialLayout.AddHLayout(footerWrap, spacing: 9f, align: TextAnchor.MiddleRight);

                if (markSprite != null)
                {
                    var miniMarkRt = MaterialLayout.CreateChild(footerWrap, "FooterMiniMark");
                    MaterialLayout.SetLayout(miniMarkRt, width: 18f, height: 18f, flexW: 0f, flexH: 0f);
                    var miniImg = miniMarkRt.gameObject.AddComponent<Image>();
                    miniImg.sprite = markSprite;
                    miniImg.preserveAspect = true;
                    miniImg.raycastTarget = false;
                }

                var footerTxt = MaterialLayout.CreateText(
                    footerWrap,
                    FretShiftBranding.FooterAttribution,
                    14.5f,
                    MaterialTokens.OnSurfaceMuted,
                    FontWeight.Medium,
                    TextAlignmentOptions.MidlineRight,
                    allowOverflow: true);
                MaterialLayout.SetLayout(footerTxt, height: 22f, flexW: 0f, flexH: 0f);

                _v3Mounted = true;
            }
            catch (Exception ex)
            {
                YargLogger.LogException(ex, "[LoadingScreen] Failed to mount V3 Stage Noir loading overlay; falling back to scene visuals.");
            }
        }

        private async void Start()
        {
            using var context = new LoadingContext();

            // Load language
            try
            {
                await LocalizationManager.LoadLanguage(context);
            }
            catch (Exception e)
            {
                YargLogger.LogException(e);
            }

            // Check for bad paths
            if (PathHelper.PathError)
            {
                // We may well not be able to localize, so don't even try
                DialogManager.Instance.ShowMessage(
                    "Error creating persistent data directory",
                    $"FretShift was unable to create persistent data directory: \n\n{CommandLineArgs.PersistentDataPath}\n\nThis is an unrecoverable error, so FretShift will exit.");
                await DialogManager.Instance.WaitUntilCurrentClosed();
                Quit();
            }

            // Load Discord right after (this requires localization)
            try
            {
                DiscordController.Instance.Initialize();
            }
            catch (Exception e)
            {
                YargLogger.LogException(e);
            }

            // Load sources and genre mappings concurrently
            await UpdateSourcesAndGenres(context);

            MicrophoneWatcher.Start();

            // Initialize phoneme dictionary (must load on main thread, parse on thread pool)
            var cmudictAsset = Resources.Load<TextAsset>("cmudict");
            if (cmudictAsset == null)
            {
                YargLogger.LogError("Failed to load cmudict.txt from Resources");
            }
            else
            {
                var dictText = cmudictAsset.text;
                await UniTask.RunOnThreadPool(() =>
                {
                    YARG.Core.Chart.LipsyncGenerator.Initialize(dictText);
                    YargLogger.LogInfo("Initialized phoneme dictionary");
                });
            }

            // Fast scan (cache read) on startup
            await SongContainer.RunRefresh(true, context);
        }

        private static async UniTask UpdateSourcesAndGenres(LoadingContext context)
        {
            var tasks = new List<string> { "Song Sources", "Genres" };
            context.SetLoadingText("Updating Song Sources and Genres...");

            RefreshText();

            try
            {
                await UniTask.WhenAll(
                    TaskWrapper(SongSources.LoadSources(), "Song Sources"),
                    TaskWrapper(Genrelizer.LoadGenreMappings(), "Genres")
                    );
            }
            catch (Exception ex)
            {
                YargLogger.LogException(ex);
            }

            return;

            async UniTask TaskWrapper(UniTask task, string name)
            {
                try
                {
                    await task;
                }
                finally
                {
                    tasks.Remove(name);
                    RefreshText();
                }
            }

            void RefreshText()
            {
                if (tasks.Count > 0)
                {
                    context.SetSubText(string.Join(", ", tasks));
                }
            }
        }

        private void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
			Application.Quit();
#endif
        }
    }

    public sealed class LoadingContext : IDisposable
    {
        private static int _activeContextCount;

        private bool _disposed;
        private readonly IDisposable _inputBlocker;

        private struct QueuedTask
        {
            public string Text;
            public string SubText;
            public UniTask Task;
        }

        private readonly Queue<QueuedTask> _queue = new();

        public LoadingContext()
        {
            _inputBlocker = Navigator.Instance.PushInputBlocker();

            _activeContextCount++;
            LoadingScreen.Instance.gameObject.SetActive(true);
        }

        public void SetLoadingText(string phrase, string sub = null)
        {
            LoadingScreen.Instance.LoadingPhrase.text = phrase;
            LoadingScreen.Instance.SubPhrase.text = sub;
        }

        public void SetSubText(string sub)
        {
            LoadingScreen.Instance.SubPhrase.text = sub;
        }

        /// <summary>
        /// Adds a parallelizable action to the loading queue
        /// </summary>
        /// <remarks>Only add tasks that don't explicitly require the main thread</remarks>
        public void Queue(UniTask task, string title = "Loading...", string sub = null)
        {
            _queue.Enqueue(new QueuedTask
            {
                Text = title,
                SubText = sub,
                Task = task,
            });
        }

        public async UniTask Wait()
        {
            while (_queue.TryDequeue(out var node))
            {
                SetLoadingText(node.Text, node.SubText);

                try
                {
                    await node.Task;
                }
                catch (Exception ex)
                {
                    YargLogger.LogException(ex);
                }
            }
            GC.Collect();
        }

        public async void Dispose()
        {
            if (_disposed) return;

            _disposed = true;

            try
            {
                await Wait();
            }
            finally
            {
                _inputBlocker.Dispose();

                _activeContextCount = Math.Max(0, _activeContextCount - 1);
                if (_activeContextCount == 0)
                {
                    LoadingScreen.Instance.gameObject.SetActive(false);
                }

                GC.SuppressFinalize(this);
            }
        }

        ~LoadingContext()
        {
            YargLogger.LogError("Loading context was not disposed!");
            // Disposing is not safe here, as GC is done on a separate thread
        }
    }
}
