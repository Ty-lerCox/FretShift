using Cysharp.Threading.Tasks;
using UnityEngine;
using YARG.Menu.Navigation;
using YARG.Settings;

namespace YARG.Gameplay.HUD
{
    public class FailPause : GenericPause
    {
        [SerializeField]
        private GameObject _separatorObject;

        protected override void OnEnable()
        {
            if (PauseMenuManager.UsesV3Overlay(PauseMenuManager.Menu.FailPause))
            {
                return;
            }

            HandleNavigationScheme();
        }

        private async void HandleNavigationScheme()
        {
            bool canceled = await UniTask.WaitForSeconds(0.5f, true, cancellationToken: this.GetCancellationTokenOnDestroy())
                .SuppressCancellationThrow();
            if (canceled || !isActiveAndEnabled || Navigator.Instance == null)
            {
                return;
            }

            _ = Navigator.Instance.PushScheme(new NavigationScheme(new()
            {
                NavigationScheme.Entry.NavigateSelect,
                NavigationScheme.Entry.NavigateUp,
                NavigationScheme.Entry.NavigateDown,
            }, false));
            HasNavigationScheme = true;
        }
        public void EnableNoFail(bool resume)
        {
            if (YARG.Online.OnlineSessionManager.IsOnline)
            {
                if (YARG.Online.OnlineSessionManager.IsClient)
                {
                    YARG.Menu.Persistent.ToastManager.ToastInformation("Only the Online Host can retry or return to lobby.");
                    return;
                }

                if (resume)
                {
                    YARG.Menu.Persistent.ToastManager.ToastWarning("Mid-song No Fail resume is disabled in Online Co-Op — use Retry or Quit.");
                    return;
                }

                Restart();
                return;
            }

            // It feels a bit icky reaching down into the settings like this
            SettingsManager.Settings.NoFail.SetValueWithoutNotify(NoFailMode.On);
            if (resume)
            {
                // UnfailSong already resumes, don't do it twice by calling Back()
                PauseMenuManager.PopAllMenus();
                GameManager.UnfailSong();
            }
            else
            {
                if (YARG.Tour.TourSessionManager.IsActiveGigForcingFail)
                {
                    YARG.Tour.TourSessionManager.AbortActiveGig("Enabled No Fail during a No Safety Net Tour Gig.");
                }
                Restart();
            }
        }
    }
}