using System.Linq;
using UnityEngine;
using YARG.Core;
using YARG.Core.Chart;
using YARG.Settings;

namespace YARG.Gameplay.HUD
{
    public class MainHUDPaddingAdjuster : GameplayBehaviour
    {
        [SerializeField]
        private float _topPaddingForVocals = 200f;

        private bool _hasActiveVocals;
        private CanvasGroup _canvasGroup;
        private TrackViewManager _trackViewManager;

        protected override void OnChartLoaded(SongChart chart)
        {
            // At the time the chart is loaded, all of the players should be initialized/added
            bool usePadding = GameManager.YargPlayers
                .Where(player => !player.SittingOut)
                .Any(player => player.Profile.GameMode is GameMode.Vocals or GameMode.PartyVocals);

            if (!usePadding &&
                YARG.Online.OnlineSessionManager.IsOnline &&
                !GameManager.IsReplay &&
                SettingsManager.Settings.ShowRemoteHighways.Value)
            {
                usePadding = YARG.Online.OnlineSessionManager.GetRemoteSeats()
                    .Any(YARG.Core.Networking.Session.OnlineHostController.IsVocalSeat);
            }

            _hasActiveVocals = usePadding;
            _trackViewManager = FindAnyObjectByType<TrackViewManager>();
            if (!TryGetComponent(out _canvasGroup))
            {
                _canvasGroup = gameObject.AddComponent<CanvasGroup>();
            }
            ApplyCurrentVocalPadding();
        }

        private void Update()
        {
            if (_canvasGroup == null || _trackViewManager == null)
            {
                return;
            }

            // Cleanly hide top-right ScoreDisplay while a Right-Docked Vocal Overshell occupies the top-right slot
            bool hideForRightOvershell = _trackViewManager.IsRightVocalOvershellOpen;
            float targetAlpha = hideForRightOvershell ? 0f : 1f;
            if (!Mathf.Approximately(_canvasGroup.alpha, targetAlpha))
            {
                _canvasGroup.alpha = targetAlpha;
            }
        }

        public void ApplyCurrentVocalPadding()
        {
            var rt = GetComponent<RectTransform>();
            if (rt == null)
            {
                return;
            }

            bool isBottomRb2 = SettingsManager.Settings?.VocalTrackPosition?.Value == VocalTrackPositionMode.Bottom;
            float topOffset = (_hasActiveVocals && !isBottomRb2) ? -_topPaddingForVocals : 0f;
            rt.offsetMax = new Vector2(rt.offsetMax.x, topOffset);
        }
    }
}
