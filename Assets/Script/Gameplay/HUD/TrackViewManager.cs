using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using YARG.Gameplay.Player;
using YARG.Gameplay.Visuals;
using YARG.Settings;

namespace YARG.Gameplay.HUD
{
    public class TrackViewManager : GameplayBehaviour
    {
        public const float TOP_VOCAL_IMAGE_Y = -43f;
        public const float TOP_VOCAL_IMAGE_HEIGHT = 236f;
        public const float BOTTOM_VOCAL_IMAGE_MARGIN = 18f;
        public const float BOTTOM_VOCAL_IMAGE_HEIGHT = 236f;

        [Header("Prefabs")]
        [SerializeField]
        private GameObject _trackViewPrefab;
        [SerializeField]
        private GameObject _vocalHudPrefab;
        [SerializeField]
        private HighwayCameraRendering _highwayCameraRendering;

        [Header("References")]
        [SerializeField]
        private RectTransform _vocalImage;
        [SerializeField]
        private Transform _vocalHudParent;

        private readonly List<TrackView> _trackViews = new();
        private readonly List<VocalsPlayerHUD> _vocalHuds = new();
        private int _totalActiveVocalists = 1;
        private bool _vocalTrackActive;

        public IReadOnlyList<TrackView> TrackViews => _trackViews;
        public IReadOnlyList<VocalsPlayerHUD> VocalHuds => _vocalHuds;
        public HighwayCameraRendering HighwayRendering => _highwayCameraRendering;
        public RectTransform FullScreenRoot => (RectTransform) transform;
        public RectTransform VocalImageRect => _vocalImage;

        public bool IsLeftVocalOvershellOpen
        {
            get
            {
                if (_vocalHuds.Count >= 2 && _vocalHuds[0] != null && _vocalHuds[0].IsPlayerMenuOpen)
                {
                    return true;
                }
                return false;
            }
        }

        public bool IsRightVocalOvershellOpen
        {
            get
            {
                if (_vocalHuds.Count == 1 && _vocalHuds[0] != null && _vocalHuds[0].IsPlayerMenuOpen)
                {
                    return true;
                }
                for (int i = 1; i < _vocalHuds.Count; i++)
                {
                    if (_vocalHuds[i] != null && _vocalHuds[i].IsPlayerMenuOpen)
                    {
                        return true;
                    }
                }
                return false;
            }
        }

        public static void ApplyLiveVocalTrackPositionIfPresent(VocalTrackPositionMode _ = default)
        {
            var tvm = FindAnyObjectByType<TrackViewManager>();
            if (tvm != null)
            {
                tvm.ApplyVocalTrackPositionLayout();
            }
        }

        public TrackView CreateTrackView()
        {
            var trackView = Instantiate(_trackViewPrefab, transform).GetComponent<TrackView>();
            trackView.Initialize(_highwayCameraRendering);
            _trackViews.Add(trackView);
            return trackView;
        }

        protected override void GameplayAwake()
        {
            if (_vocalHudParent != null && _vocalHudParent.TryGetComponent<HorizontalLayoutGroup>(out var hlg))
            {
                // Disabled so the Stitch Row 13 RB4 Unified Vocal HUD Cluster + Centered OD Meter
                // position deterministically across the 1920x1080 canvas without legacy side-by-side expansion.
                hlg.enabled = false;
            }
        }

        public void ConfigureVocalHudLayout(int totalActiveVocalists)
        {
            _totalActiveVocalists = Mathf.Max(1, totalActiveVocalists);
            ApplyVocalTrackPositionLayout();
        }

        public void CreateVocalTrackView(int highwayIndex)
        {
            _vocalTrackActive = true;
            _vocalImage.gameObject.SetActive(true);
            ApplyVocalTrackPositionLayout();
            GameManager.VocalTrack.InitializeCamera(_vocalImage);
            _highwayCameraRendering.AddVocalTrack(GameManager.VocalTrack, highwayIndex);
        }

        public VocalsPlayerHUD CreateVocalsPlayerHUD()
        {
            var go = Instantiate(_vocalHudPrefab, _vocalHudParent);
            var hud = go.GetComponent<VocalsPlayerHUD>();
            _vocalHuds.Add(hud);
            ApplyVocalTrackPositionLayout();
            return hud;
        }

        public VocalsPlayerHUD GetPrimaryClusterHud()
        {
            for (int i = 0; i < _vocalHuds.Count; i++)
            {
                if (_vocalHuds[i] != null && _vocalHuds[i].gameObject.activeInHierarchy)
                {
                    return _vocalHuds[i];
                }
            }

            return _vocalHuds.Count > 0 ? _vocalHuds[0] : null;
        }

        public void ApplyVocalTrackPositionLayout()
        {
            bool isBottomRb2 = SettingsManager.Settings?.VocalTrackPosition?.Value == VocalTrackPositionMode.Bottom;

            if (_vocalImage != null)
            {
                if (isBottomRb2)
                {
                    _vocalImage.anchorMin = new Vector2(0f, 0f);
                    _vocalImage.anchorMax = new Vector2(1f, 0f);
                    _vocalImage.pivot = new Vector2(0.5f, 0f);
                    _vocalImage.anchoredPosition = new Vector2(0f, BOTTOM_VOCAL_IMAGE_MARGIN);
                    _vocalImage.sizeDelta = new Vector2(0f, BOTTOM_VOCAL_IMAGE_HEIGHT);
                }
                else
                {
                    _vocalImage.anchorMin = new Vector2(0f, 1f);
                    _vocalImage.anchorMax = new Vector2(1f, 1f);
                    _vocalImage.pivot = new Vector2(0.5f, 1f);
                    _vocalImage.anchoredPosition = new Vector2(0f, TOP_VOCAL_IMAGE_Y);
                    _vocalImage.sizeDelta = new Vector2(0f, TOP_VOCAL_IMAGE_HEIGHT);
                }
            }

            if (_vocalHudParent is RectTransform hudParentRt)
            {
                if (hudParentRt.TryGetComponent<HorizontalLayoutGroup>(out var hlg))
                {
                    hlg.enabled = false;
                }

                if (isBottomRb2)
                {
                    // Anchor full-width 96px band directly ABOVE the bottom vocal ribbon
                    hudParentRt.anchorMin = new Vector2(0f, 1f);
                    hudParentRt.anchorMax = new Vector2(1f, 1f);
                    hudParentRt.pivot = new Vector2(0.5f, 0f);
                    hudParentRt.anchoredPosition = new Vector2(0f, 10f);
                    hudParentRt.sizeDelta = new Vector2(0f, 96f);
                }
                else
                {
                    // Anchor full-width 96px band directly BELOW the top vocal ribbon
                    hudParentRt.anchorMin = new Vector2(0f, 0f);
                    hudParentRt.anchorMax = new Vector2(1f, 0f);
                    hudParentRt.pivot = new Vector2(0.5f, 1f);
                    hudParentRt.anchoredPosition = new Vector2(0f, -6f);
                    hudParentRt.sizeDelta = new Vector2(0f, 96f);
                }
            }

            Canvas.ForceUpdateCanvases();

            if (_vocalTrackActive && _highwayCameraRendering != null)
            {
                _highwayCameraRendering.UpdateCameraProjectionMatrices();
            }

            var padAdjuster = FindAnyObjectByType<MainHUDPaddingAdjuster>();
            if (padAdjuster != null)
            {
                padAdjuster.ApplyCurrentVocalPadding();
            }

            var primaryHud = GetPrimaryClusterHud();
            for (int i = 0; i < _vocalHuds.Count; i++)
            {
                var hud = _vocalHuds[i];
                if (hud == null) continue;
                hud.ConfigureClusterRole(
                    isPrimaryOwner: hud == primaryHud,
                    isBottomRb2: isBottomRb2,
                    totalActiveVocalists: _totalActiveVocalists);
            }

            var practiceHud = FindAnyObjectByType<PracticeHud>();
            if (practiceHud != null)
            {
                practiceHud.ApplyVocalTrackPositionLayout(isBottomRb2);
            }
        }

        public void AddTrackPlayer(TrackPlayer trackPlayer)
        {
            _highwayCameraRendering.AddTrackPlayer(trackPlayer);
        }

        protected override void GameplayDestroy()
        {
            _vocalHuds.Clear();
        }
    }
}
