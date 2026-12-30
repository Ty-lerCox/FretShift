using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using YARG.Gameplay.Player;
using YARG.Gameplay.Visuals;

namespace YARG.Gameplay.HUD
{
    public class TrackViewManager : GameplayBehaviour
    {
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
        private Vector2 _defaultVocalHudAnchoredPos;
        private Vector2 _defaultVocalHudSizeDelta;
        private TextAnchor _defaultVocalHudAlignment = TextAnchor.UpperLeft;
        private float _defaultVocalHudSpacing = 40f;
        private bool _capturedDefaultVocalHudLayout;

        public IReadOnlyList<TrackView> TrackViews => _trackViews;
        public HighwayCameraRendering HighwayRendering => _highwayCameraRendering;

        public TrackView CreateTrackView()
        {
            // Create a track view
            var trackView = Instantiate(_trackViewPrefab, transform).GetComponent<TrackView>();
            trackView.Initialize(_highwayCameraRendering);
            _trackViews.Add(trackView);
            return trackView;
        }

        protected override void GameplayAwake()
        {
            CaptureDefaultVocalHudLayoutIfNeeded();
        }

        private void CaptureDefaultVocalHudLayoutIfNeeded()
        {
            if (_capturedDefaultVocalHudLayout || _vocalHudParent is not RectTransform rt)
            {
                return;
            }

            _capturedDefaultVocalHudLayout = true;
            _defaultVocalHudAnchoredPos = rt.anchoredPosition;
            _defaultVocalHudSizeDelta = rt.sizeDelta;
            var hlg = rt.GetComponent<HorizontalLayoutGroup>();
            if (hlg != null)
            {
                _defaultVocalHudAlignment = hlg.childAlignment;
                _defaultVocalHudSpacing = hlg.spacing;
            }
        }

        public void ConfigureVocalHudLayout(int totalActiveVocalists)
        {
            CaptureDefaultVocalHudLayoutIfNeeded();
            if (_vocalHudParent is not RectTransform rt)
            {
                return;
            }

            var hlg = rt.GetComponent<HorizontalLayoutGroup>();
            if (totalActiveVocalists >= 2)
            {
                // Balanced symmetric framing for Singer 1 (Left, Gold) and Singer 2 (Right, Teal)
                // leaving clean 139 px side lanes for Top-Left and Top-Right Vocal Overshells.
                rt.anchoredPosition = new Vector2(0f, _defaultVocalHudAnchoredPos.y);
                rt.sizeDelta = new Vector2(1140f, _defaultVocalHudSizeDelta.y);
                if (hlg != null)
                {
                    hlg.childAlignment = TextAnchor.UpperCenter;
                    hlg.spacing = 96f;
                }
            }
            else
            {
                rt.anchoredPosition = _defaultVocalHudAnchoredPos;
                rt.sizeDelta = _defaultVocalHudSizeDelta;
                if (hlg != null)
                {
                    hlg.childAlignment = _defaultVocalHudAlignment;
                    hlg.spacing = _defaultVocalHudSpacing;
                }
            }
        }

        public void CreateVocalTrackView(int highwayIndex)
        {
            _vocalImage.gameObject.SetActive(true);
            GameManager.VocalTrack.InitializeCamera(_vocalImage);
            _highwayCameraRendering.AddVocalTrack(GameManager.VocalTrack, highwayIndex);
        }

        public VocalsPlayerHUD CreateVocalsPlayerHUD()
        {
            var go = Instantiate(_vocalHudPrefab, _vocalHudParent);
            return go.GetComponent<VocalsPlayerHUD>();
        }

        public void AddTrackPlayer(TrackPlayer trackPlayer)
        {
            _highwayCameraRendering.AddTrackPlayer(trackPlayer);
        }

        protected override void GameplayDestroy()
        {
        }
    }
}
