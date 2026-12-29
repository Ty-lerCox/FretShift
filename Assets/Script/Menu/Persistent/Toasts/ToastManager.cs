#nullable enable
using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using YARG.UI.Material10Ft;

namespace YARG.Menu.Persistent
{
    /// <summary>
    /// FretShift AAA UI v3 Floating Stage Notifications &amp; Pill Toast System (Screen V3-15):
    /// Replaces all legacy opaque blocky corner boxes globally with compact 58px GPU-SDF frosted
    /// obsidian capsules anchored top-right (34px top, 44px right at 1920x1080 / 2x integer 4K),
    /// clear of headers, score meters, and gameplay hit lines.
    /// Features all 5 semantic variants (Success, Tour/Gear Unlock, Online Peer, Warning, Error),
    /// max 3 stacked, smooth 180ms slide+fade, 4.0s (6.0s Error) countdown hairline, and automatic
    /// burst deduplication/coalescing.
    /// </summary>
    public class ToastManager : MonoSingleton<ToastManager>
    {
        private const int MAX_STACKED_TOASTS = 3;
        private const float TOP_OFFSET_1080P = 34f;
        private const float RIGHT_OFFSET_1080P = 44f;
        private const float STACK_GAP_1080P = 12f;

        [Header("Sorting")]
        [SerializeField]
        private int _sortingOrder = 1000;

        [SerializeField]
        private Toast _toastPrefab = null!;

        [Header("Colors")]
        [SerializeField]
        private Color _generalColor;
        [SerializeField]
        private Color _successColor;
        [SerializeField]
        private Color _warningColor;
        [SerializeField]
        private Color _informationColor;
        [SerializeField]
        private Color _errorColor;

        [Space]
        [Header("Icons")]
        [SerializeField]
        private Sprite _iconGeneral = null!;
        [SerializeField]
        private Sprite _iconSuccess = null!;
        [SerializeField]
        private Sprite _iconWarning = null!;
        [SerializeField]
        private Sprite _iconInformation = null!;
        [SerializeField]
        private Sprite _iconError = null!;

        private static readonly Queue<ToastInfo> _toastQueue = new();
        private static readonly QueueBuffer<ToastInfo> _toastHistory = new(50);

        private RectTransform? _v3StackRoot;
        private readonly List<Toast> _activeToasts = new();

        public static IEnumerable<ToastInfo> ToastHistory => _toastHistory;

        public enum ToastType
        {
            General,
            Information,
            Success,
            Warning,
            Error,
            Unlock,
            OnlinePeer,
        }

        public readonly struct ToastInfo
        {
            public readonly ToastType Type;
            public readonly Func<string> Text;
            public readonly Action? OnClick;

            public ToastInfo(ToastType type, string text, Action? onClick)
                : this(type, () => text, onClick)
            {
            }

            public ToastInfo(ToastType type, Func<string> text, Action? onClick)
            {
                Type = type;
                Text = text;
                OnClick = onClick;
            }
        }

        protected override void SingletonAwake()
        {
            base.SingletonAwake();
            EnsureTopmostCanvas();
            EnsureV3StackRoot();
            SuppressLegacyToastChildren();
        }

        private void Update()
        {
            if (LoadingScreen.IsActive)
            {
                return;
            }

            EnsureV3StackRoot();

            // Prune destroyed pills
            for (int i = _activeToasts.Count - 1; i >= 0; i--)
            {
                if (_activeToasts[i] == null || _activeToasts[i].IsDisposed)
                {
                    _activeToasts.RemoveAt(i);
                }
            }

            while (_toastQueue.TryDequeue(out var toast))
            {
                string resolved;
                try
                {
                    resolved = toast.Text?.Invoke() ?? string.Empty;
                }
                catch
                {
                    resolved = string.Empty;
                }

                var semantic = ClassifySemanticVariant(toast.Type, resolved);
                ShowV3PillToast(semantic, resolved, toast.OnClick);
            }
        }

        public static void ToastMessage(string text, Action? onClick = null)
            => AddToast(ToastType.General, text, onClick);

        public static void ToastInformation(string text, Action? onClick = null)
            => AddToast(ToastType.Information, text, onClick);

        public static void ToastSuccess(string text, Action? onClick = null)
            => AddToast(ToastType.Success, text, onClick);

        public static void ToastUnlock(string text, Action? onClick = null)
            => AddToast(ToastType.Unlock, text, onClick);

        public static void ToastOnlinePeer(string text, Action? onClick = null)
            => AddToast(ToastType.OnlinePeer, text, onClick);

        public static void ToastWarning(string text, Action? onClick = null)
            => AddToast(ToastType.Warning, text, onClick);

        public static void ToastWarning(Func<string> textProvider, Action? onClick = null)
            => AddToast(ToastType.Warning, textProvider, onClick);

        public static void ToastError(string text, Action? onClick = null)
            => AddToast(ToastType.Error, text, onClick);

        private static void AddToast(ToastType type, string text, Action? onClick)
        {
            var toastInfo = new ToastInfo(type, text, onClick);
            _toastQueue.Enqueue(toastInfo);
            _toastHistory.Add(toastInfo);
        }

        private static void AddToast(ToastType type, Func<string> text, Action? onClick)
        {
            var toastInfo = new ToastInfo(type, text, onClick);
            _toastQueue.Enqueue(toastInfo);
            _toastHistory.Add(toastInfo);
        }

        private void EnsureTopmostCanvas()
        {
            var canvas = GetComponent<Canvas>();
            if (canvas == null)
            {
                canvas = gameObject.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            }

            canvas.overrideSorting = true;
            canvas.sortingOrder = _sortingOrder;
            MaterialLayout.ConfigureOverlayCanvas(gameObject, _sortingOrder, useV3Native1080p: true);

            if (GetComponent<GraphicRaycaster>() == null)
            {
                gameObject.AddComponent<GraphicRaycaster>();
            }
        }

        private void EnsureV3StackRoot()
        {
            if (_v3StackRoot != null)
            {
                return;
            }

            var go = new GameObject("V3FloatingToastStack", typeof(RectTransform));
            go.layer = 5;
            go.transform.SetParent(transform, false);
            _v3StackRoot = (RectTransform) go.transform;
            _v3StackRoot.anchorMin = new Vector2(1f, 1f);
            _v3StackRoot.anchorMax = new Vector2(1f, 1f);
            _v3StackRoot.pivot = new Vector2(1f, 1f);
            _v3StackRoot.anchoredPosition = new Vector2(-RIGHT_OFFSET_1080P, -TOP_OFFSET_1080P);
            _v3StackRoot.sizeDelta = new Vector2(460f, 220f);

            var vlg = go.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = STACK_GAP_1080P;
            vlg.childAlignment = TextAnchor.UpperRight;
            vlg.childControlWidth = false;
            vlg.childControlHeight = false;
            vlg.childForceExpandWidth = false;
            vlg.childForceExpandHeight = false;
        }

        private void SuppressLegacyToastChildren()
        {
            for (int i = 0; i < transform.childCount; i++)
            {
                var child = transform.GetChild(i);
                if (child != null && (_v3StackRoot == null || child != _v3StackRoot))
                {
                    child.gameObject.SetActive(false);
                }
            }
        }

        public (Color Color, Sprite Icon) GetStyle(ToastType type) => type switch
        {
            ToastType.Success    => (MaterialTokens.StageSage, V3AssetCache.GetIconSprite("check_circle") ?? _iconSuccess),
            ToastType.Unlock     => (MaterialTokens.Hex("#F5B942"), V3AssetCache.GetIconSprite("workspace_premium") ?? _iconSuccess),
            ToastType.OnlinePeer => (MaterialTokens.Hex("#60A5FA"), V3AssetCache.GetIconSprite("groups") ?? _iconInformation),
            ToastType.Warning    => (MaterialTokens.Hex("#FB923C"), V3AssetCache.GetIconSprite("warning") ?? _iconWarning),
            ToastType.Error      => (MaterialTokens.ErrorWarmCrimson, V3AssetCache.GetIconSprite("error") ?? _iconError),
            ToastType.Information=> (MaterialTokens.Hex("#60A5FA"), V3AssetCache.GetIconSprite("groups") ?? _iconInformation),
            _                    => (MaterialTokens.StageSage, V3AssetCache.GetIconSprite("check_circle") ?? _iconGeneral),
        };

        private static ToastType ClassifySemanticVariant(ToastType rawType, string body)
        {
            if (rawType is ToastType.Unlock or ToastType.OnlinePeer or ToastType.Error or ToastType.Warning)
            {
                return rawType;
            }

            string lower = (body ?? string.Empty).ToLowerInvariant();
            if (lower.Contains("unlocked") ||
                lower.Contains("forged") ||
                lower.Contains("equipped") ||
                lower.Contains("purchased") ||
                lower.Contains("badge") ||
                lower.Contains("era ") ||
                lower.Contains("committed ") ||
                lower.Contains("rank up"))
            {
                return ToastType.Unlock;
            }

            if (lower.Contains("joined") ||
                lower.Contains("left the room") ||
                lower.Contains("online ") ||
                lower.Contains("bandmate") ||
                lower.Contains("host ") ||
                lower.Contains("invite link") ||
                lower.Contains("peer"))
            {
                return ToastType.OnlinePeer;
            }

            return rawType;
        }

        private static string GetIconNameForType(ToastType type) => type switch
        {
            ToastType.Unlock     => "workspace_premium",
            ToastType.OnlinePeer => "groups",
            ToastType.Information=> "groups",
            ToastType.Warning    => "warning",
            ToastType.Error      => "error",
            _                    => "check_circle",
        };

        private static (string Title, string Subtitle) SplitTitleAndSubtitle(ToastType type, string raw)
        {
            string clean = (raw ?? string.Empty).Replace("\r", " ").Replace("\n", " ").Trim();
            if (string.IsNullOrEmpty(clean))
            {
                return (type.ToString(), string.Empty);
            }

            // Split nicely on explicit separators (" · ", " - ", ": ") when both parts stay meaningful
            string[] seps = { " · ", " - ", " -> " };
            foreach (var sep in seps)
            {
                int idx = clean.IndexOf(sep, StringComparison.Ordinal);
                if (idx > 4 && idx < clean.Length - sep.Length - 2)
                {
                    return (clean.Substring(0, idx).Trim(), clean.Substring(idx + sep.Length).Trim());
                }
            }

            if (clean.Length > 40)
            {
                int split = clean.LastIndexOf(' ', 38);
                if (split > 14)
                {
                    return (clean.Substring(0, split).Trim(), clean.Substring(split + 1).Trim());
                }
            }

            string defaultSub = type switch
            {
                ToastType.Unlock     => "Available now in Gear Shop & Tour Locker",
                ToastType.OnlinePeer => "Direct UDP Band Room sync active",
                ToastType.Warning    => "Review status before launching song",
                ToastType.Error      => "Action required to resume cleanly",
                _                    => string.Empty,
            };
            return (clean, defaultSub);
        }

        private void ShowV3PillToast(ToastType type, string body, Action? onClick)
        {
            EnsureV3StackRoot();
            if (_v3StackRoot == null)
            {
                return;
            }

            var (title, subtitle) = SplitTitleAndSubtitle(type, body);
            string dedupeKey = $"{type}|{title.ToLowerInvariant()}";

            // 1. Deduplication / coalescing: refresh timer & subtitle in place
            for (int i = 0; i < _activeToasts.Count; i++)
            {
                var existing = _activeToasts[i];
                if (existing != null && !existing.IsDisposed && !existing.IsExiting &&
                    string.Equals(existing.DedupeKey, dedupeKey, StringComparison.Ordinal))
                {
                    existing.CoalesceUpdate(title, subtitle, onClick);
                    return;
                }
            }

            // 2. Enforce Max 3 stacked: gently evict oldest non-error pill (or oldest if all are errors)
            int liveCount = 0;
            for (int i = 0; i < _activeToasts.Count; i++)
            {
                if (_activeToasts[i] != null && !_activeToasts[i].IsDisposed && !_activeToasts[i].IsExiting)
                {
                    liveCount++;
                }
            }

            while (liveCount >= MAX_STACKED_TOASTS)
            {
                Toast? victim = null;
                for (int i = 0; i < _activeToasts.Count; i++)
                {
                    var cand = _activeToasts[i];
                    if (cand != null && !cand.IsDisposed && !cand.IsExiting && !cand.IsErrorVariant)
                    {
                        victim = cand;
                        break;
                    }
                }
                if (victim == null)
                {
                    for (int i = 0; i < _activeToasts.Count; i++)
                    {
                        var cand = _activeToasts[i];
                        if (cand != null && !cand.IsDisposed && !cand.IsExiting)
                        {
                            victim = cand;
                            break;
                        }
                    }
                }
                if (victim == null) break;
                victim.DismissImmediateSmooth(evictUpward: true);
                liveCount--;
            }

            var (accent, fallbackSprite) = GetStyle(type);
            float duration = type == ToastType.Error ? 6.0f : 4.0f;
            string iconName = GetIconNameForType(type);

            var go = new GameObject($"V3ToastPill_{type}", typeof(RectTransform));
            go.layer = 5;
            go.transform.SetParent(_v3StackRoot, false);
            go.transform.SetAsFirstSibling(); // newest toast sits crisply at top

            var pill = go.AddComponent<Toast>();
            pill.InitializeV3Pill(
                dedupeKey: dedupeKey,
                title: title,
                subtitle: subtitle,
                accentColor: accent,
                iconName: iconName,
                fallbackSprite: fallbackSprite,
                durationSeconds: duration,
                isErrorVariant: type == ToastType.Error,
                onClick: onClick);

            _activeToasts.Add(pill);
        }

        public void ClearAllActiveToastsImmediate()
        {
            for (int i = _activeToasts.Count - 1; i >= 0; i--)
            {
                if (_activeToasts[i] != null)
                {
                    Destroy(_activeToasts[i].gameObject);
                }
            }
            _activeToasts.Clear();
            _toastQueue.Clear();
        }

        public int ActivePillCount
        {
            get
            {
                int c = 0;
                for (int i = 0; i < _activeToasts.Count; i++)
                {
                    if (_activeToasts[i] != null && !_activeToasts[i].IsDisposed && !_activeToasts[i].IsExiting)
                    {
                        c++;
                    }
                }
                return c;
            }
        }

#if UNITY_EDITOR || YARG_DEV_BUILD
        public void QaFlushQueueImmediate()
        {
            EnsureV3StackRoot();
            while (_toastQueue.TryDequeue(out var toast))
            {
                string resolved = toast.Text?.Invoke() ?? string.Empty;
                var semantic = ClassifySemanticVariant(toast.Type, resolved);
                ShowV3PillToast(semantic, resolved, toast.OnClick);
            }
        }

        public GameObject QaBuildAll5VariantsShowcase()
        {
            ClearAllActiveToastsImmediate();
            EnsureV3StackRoot();

            // Live top-right 3-pill stack (proving real production anchor & max-3 rule)
            ShowV3PillToast(ToastType.Success, "Focusrite USB Audio Ready · 48 kHz · 64 Samples · Zero Latency", null);
            ShowV3PillToast(ToastType.OnlinePeer, "Jordan joined the Band Room · 5-Fret Lead · 14 ms Tailscale", null);
            ShowV3PillToast(ToastType.Unlock, "Unlocked: Seattle Grunge Relic · Era 2 Gear Shop · Equipped", null);

            // Showcase overlay matching Stitch V3-15
            var root = new GameObject("V3ToastShowcaseOverlay", typeof(RectTransform));
            root.layer = 5;
            MaterialLayout.ConfigureOverlayCanvas(root, sortingOrder: 990, useV3Native1080p: true);

            var shell = new MaterialScreenShell(new MaterialScreenShellOptions
            {
                TopBarHeight = 96f,
                ShowSubBar = false,
                FooterHeight = 56f,
                HorizontalPadding = 64f,
                BackdropTexture = V3AssetCache.GetMainMenuStageBackdrop(),
                BackdropAlpha = 0.28f,
                ShowBottomFadeScrim = true,
                CyanGlowAlpha = 0.08f,
                GoldGlowAlpha = 0.05f,
            });
            shell.Mount(root.transform);

            var header = new TopHeaderBar(padX: 64);
            header.Mount(shell.TopBarSlot);
            header.Bind(new TopHeaderProps
            {
                Title = "Floating Stage Notifications",
                LeftSubtitle = "M3 Expressive Pill Toast System · Replaces Legacy Blocky Alerts",
                TitleFontSize = 36f,
            });

            var body = MaterialLayout.CreateChild(shell.BodySlot, "ShowcaseBody");
            MaterialLayout.SetLayout(body, flexW: 1f, flexH: 1f, minH: 0f);
            MaterialLayout.AddVLayout(body, spacing: 26f, padding: new RectOffset(64, 64, 8, 18), align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            // Top row: Unobtrusive safe-zone explainer card + simulated gameplay highway diagram
            var topRow = MaterialLayout.CreateChild(body, "TopSafeZoneRow");
            MaterialLayout.SetLayout(topRow, height: 340f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(topRow, spacing: 36f, align: TextAnchor.UpperLeft, expandWidth: false, expandHeight: true);

            var explainCard = MaterialLayout.CreateSdfSurface(
                topRow,
                "SafeZoneExplainCard",
                MaterialTokens.GlassFloatingCard,
                radius: 28f,
                borderColor: MaterialTokens.OutlineVariant,
                borderThickness: 1f).rectTransform;
            MaterialLayout.SetLayout(explainCard, width: 470f, height: 224f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddVLayout(explainCard, spacing: 10f, padding: new RectOffset(28, 28, 26, 26), align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);
            var kicker = MaterialLayout.CreateText(explainCard, "ZERO VISUAL INTERFERENCE", 12.5f, MaterialTokens.StageSage, FontWeight.Bold, uppercase: true);
            kicker.characterSpacing = 1.1f;
            MaterialLayout.SetLayout(kicker, height: 18f);
            var exTitle = MaterialLayout.CreateDisplayText(explainCard, "Unobtrusive Top-Right Safe Zone", 26f, MaterialTokens.OnSurface, FontWeight.Heavy);
            MaterialLayout.SetLayout(exTitle, height: 34f);
            var exBody = MaterialLayout.CreateText(
                explainCard,
                "Compact 58px obsidian capsules float cleanly above menus and gameplay at (34px, 44px), staying completely clear of navigation headers, score meters, and the note highway strikeline.",
                15.5f,
                MaterialTokens.OnSurfaceVariant,
                FontWeight.Medium,
                wrap: true);
            MaterialLayout.SetLayout(exBody, flexW: 1f, flexH: 1f);

            // Simulated live highway safe-zone indicator in center
            var highwayWrap = MaterialLayout.CreateChild(topRow, "CenterHighwaySafeZone");
            MaterialLayout.SetLayout(highwayWrap, flexW: 1f, flexH: 1f);
            MaterialLayout.AddHLayout(highwayWrap, spacing: 24f, align: TextAnchor.UpperCenter, expandWidth: false, expandHeight: true);

            var scoreBox = MaterialLayout.CreateSdfSurface(
                highwayWrap,
                "LiveScoreChip",
                MaterialTokens.GlassModalLow,
                radius: 22f,
                borderColor: MaterialTokens.OutlineVariant,
                borderThickness: 1f).rectTransform;
            MaterialLayout.SetLayout(scoreBox, width: 196f, height: 84f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddVLayout(scoreBox, spacing: 2f, padding: new RectOffset(20, 20, 14, 14), align: TextAnchor.MiddleLeft);
            var scVal = MaterialLayout.CreateDisplayText(scoreBox, "248,400", 28f, MaterialTokens.OnSurface, FontWeight.Heavy);
            MaterialLayout.SetLayout(scVal, height: 34f);
            var scSub = MaterialLayout.CreateText(scoreBox, "4X BAND STREAK · LIVE", 12f, MaterialTokens.Primary, FontWeight.Bold, uppercase: true);
            MaterialLayout.SetLayout(scSub, height: 18f);

            var hwDeck = MaterialLayout.CreateSdfSurface(
                highwayWrap,
                "HighwayDeckDiagram",
                MaterialTokens.WithAlpha(MaterialTokens.SurfaceContainerLowest, 0.85f),
                radius: 24f,
                borderColor: MaterialTokens.OutlineVariant,
                borderThickness: 1f).rectTransform;
            MaterialLayout.SetLayout(hwDeck, width: 320f, height: 310f, flexW: 0f, flexH: 0f);
            MaterialLayout.AddVLayout(hwDeck, spacing: 24f, padding: new RectOffset(32, 32, 34, 24), align: TextAnchor.MiddleCenter, expandWidth: true, expandHeight: true);

            Color[] gCols = { MaterialTokens.FretGreenFill, MaterialTokens.FretRedFill, MaterialTokens.FretYellowFill, MaterialTokens.FretBlueFill, MaterialTokens.FretOrangeFill };
            int[][] chordRows = { new[] { 0, 2 }, new[] { 1, 3 }, new[] { 0, 4 } };
            foreach (var cr in chordRows)
            {
                var row = MaterialLayout.CreateChild(hwDeck, "GemRow");
                MaterialLayout.SetLayout(row, height: 22f, flexW: 1f, flexH: 0f);
                MaterialLayout.AddHLayout(row, spacing: 18f, align: TextAnchor.MiddleCenter, expandWidth: false, expandHeight: false);
                foreach (int ci in cr)
                {
                    var g = MaterialLayout.CreateSdfPill(row, $"Gem_{ci}", gCols[ci]);
                    MaterialLayout.SetLayout(g, width: 52f, height: 18f, flexW: 0f, flexH: 0f);
                }
            }
            var strikeLine = MaterialLayout.CreateSdfSurface(hwDeck, "Strikeline", MaterialTokens.SurfaceContainer, radius: 14f, borderColor: MaterialTokens.OutlineVariant, borderThickness: 1f).rectTransform;
            MaterialLayout.SetLayout(strikeLine, height: 42f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(strikeLine, spacing: 10f, padding: new RectOffset(14, 14, 0, 0), align: TextAnchor.MiddleCenter);
            for (int si = 0; si < 5; si++)
            {
                var rec = MaterialLayout.CreateSdfPill(strikeLine, $"Rec_{si}", Color.clear, borderColor: gCols[si], borderThickness: 2f);
                MaterialLayout.SetLayout(rec, width: 38f, height: 18f, flexW: 0f, flexH: 0f);
            }

            MaterialLayout.CreateSpacer(body, flexH: true);

            // Bottom Showcase Container: All 5 Semantic Pill Variants at 1:1 Production Scale
            var deck = MaterialLayout.CreateSdfSurface(
                body,
                "All5VariantsDeck",
                MaterialTokens.GlassModalLow,
                radius: 34f,
                borderColor: MaterialTokens.OutlineVariant,
                borderThickness: 1f,
                shadowSoftness: 32f,
                shadowOffsetY: -12f,
                shadowAlpha: 0.50f).rectTransform;
            MaterialLayout.SetLayout(deck, height: 344f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddVLayout(deck, spacing: 20f, padding: new RectOffset(36, 36, 28, 28), align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

            var deckHead = MaterialLayout.CreateChild(deck, "DeckHead");
            MaterialLayout.SetLayout(deckHead, height: 36f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(deckHead, spacing: 10f, align: TextAnchor.MiddleLeft);
            var dhTitle = MaterialLayout.CreateDisplayText(deckHead, "All 5 Semantic Pill Variants · 1:1 Production Scale", 24f, MaterialTokens.OnSurface, FontWeight.Heavy);
            MaterialLayout.SetLayout(dhTitle, height: 32f, flexW: 1f, flexH: 0f);
            string[] specPills = { "Height: 58px · Pill 999px", "Max Stack: 3 Toasts", "Dismiss: 4.0s (6.0s Error)", "Motion: 180ms Slide + Fade" };
            foreach (var sp in specPills)
            {
                var p = MaterialLayout.CreateSdfPill(deckHead, "SpecPill", MaterialTokens.SurfaceContainerHigh).rectTransform;
                MaterialLayout.SetLayout(p, height: 30f, flexW: 0f, flexH: 0f);
                MaterialLayout.AddHLayout(p, padding: new RectOffset(14, 14, 0, 0), align: TextAnchor.MiddleCenter);
                var pt = MaterialLayout.CreateText(p, sp, 12.5f, MaterialTokens.OnSurface, FontWeight.Bold, allowOverflow: true);
                MaterialLayout.SetLayout(pt, height: 18f);
            }

            void AddShowcaseRow(RectTransform rowParent, string label, ToastType tType, string title, string sub, float progressFrac)
            {
                var col = MaterialLayout.CreateChild(rowParent, $"Col_{tType}");
                MaterialLayout.SetLayout(col, width: 100f, flexW: 1f, flexH: 1f);
                MaterialLayout.AddVLayout(col, spacing: 8f, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: false);

                var lbl = MaterialLayout.CreateText(col, label, 12f, MaterialTokens.OnSurfaceVariant, FontWeight.Bold, uppercase: true);
                MaterialLayout.SetLayout(lbl, height: 16f, flexW: 1f, flexH: 0f);

                var (colAccent, fb) = GetStyle(tType);
                var pillGo = new GameObject($"ShowcasePill_{tType}", typeof(RectTransform));
                pillGo.layer = 5;
                pillGo.transform.SetParent(col, false);
                var tComp = pillGo.AddComponent<Toast>();
                tComp.InitializeStaticPreview(title, sub, colAccent, GetIconNameForType(tType), fb, progressFrac);
            }

            var gridRow1 = MaterialLayout.CreateChild(deck, "GridRow1");
            MaterialLayout.SetLayout(gridRow1, height: 92f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(gridRow1, spacing: 26f, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: true);
            AddShowcaseRow(gridRow1, "1. SUCCESS · STAGE SAGE (#7FD6A0)", ToastType.Success, "Focusrite USB Audio Ready", "48 kHz · Real Guitar Input Locked", 0.72f);
            AddShowcaseRow(gridRow1, "2. TOUR / GEAR UNLOCK · STUDIO GOLD (#F5B942)", ToastType.Unlock, "Unlocked: Seattle Grunge Relic", "Available Now in Gear Shop Studio", 0.56f);
            AddShowcaseRow(gridRow1, "3. ONLINE PEER · SKY BLUE (#60A5FA)", ToastType.OnlinePeer, "Jordan joined the Band Room", "5-Fret Lead · 14 ms Direct UDP", 0.80f);

            var gridRow2 = MaterialLayout.CreateChild(deck, "GridRow2");
            MaterialLayout.SetLayout(gridRow2, height: 96f, flexW: 1f, flexH: 0f);
            MaterialLayout.AddHLayout(gridRow2, spacing: 26f, align: TextAnchor.UpperLeft, expandWidth: true, expandHeight: true);
            AddShowcaseRow(gridRow2, "4. WARNING · WARM AMBER (#FB923C)", ToastType.Warning, "Alex switched to Studio Stems", "High RTT detected · Auto-protected audio", 0.64f);
            AddShowcaseRow(gridRow2, "5. ERROR · SOFT CRIMSON (#F26D63)", ToastType.Error, "Rocksmith USB Disconnected", "Reconnect cable to resume Real Guitar 22", 0.88f);

            var rulesBox = MaterialLayout.CreateSdfSurface(gridRow2, "DedupRulesCard", MaterialTokens.SurfaceContainer, radius: 22f).rectTransform;
            MaterialLayout.SetLayout(rulesBox, width: 100f, flexW: 1f, flexH: 1f);
            MaterialLayout.AddVLayout(rulesBox, spacing: 5f, padding: new RectOffset(20, 20, 14, 14), align: TextAnchor.MiddleLeft, expandWidth: true, expandHeight: false);
            var rlTitle = MaterialLayout.CreateText(rulesBox, "Queue, Deduplication & Safe Dismiss Rules", 14.5f, MaterialTokens.Primary, FontWeight.Bold);
            MaterialLayout.SetLayout(rlTitle, height: 20f);
            var rlBody = MaterialLayout.CreateText(rulesBox, "4th incoming toast gently expires oldest non-error pill via 160ms upward fade. Identical device reconnect events coalesce in place rather than spamming the stack.", 12.5f, MaterialTokens.OnSurfaceVariant, FontWeight.Medium, wrap: true);
            MaterialLayout.SetLayout(rlBody, flexW: 1f, flexH: 1f);

            shell.Footer.Bind(new FretFooterProps
            {
                Hints = new[]
                {
                    new FretHintItem(MaterialTokens.FretGreenFill, "Trigger Sample Toast"),
                    new FretHintItem(MaterialTokens.FretRedFill, "Back"),
                    new FretHintItem(MaterialTokens.FretBlueFill, "Cycle All 5 Semantic Variants"),
                    new FretHintItem(MaterialTokens.SurfaceContainerHigh, "Inspect Rules", null, FretPromptKind.Strum),
                },
                RightCaption = "GPU-SDF Pill Surface · Zero Legacy Toast Box Fallback",
            });

            return root;
        }
#endif
    }
}
