#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using YARG.Accounts;
using YARG.Player;
using YARG.Tour;

namespace YARG.UI.Material10Ft
{
    public readonly struct SeatedAccountEntry
    {
        public readonly PlayerAccountRecord Account;
        public readonly string? InstrumentLabel;
        public readonly bool IsSeated;

        public SeatedAccountEntry(PlayerAccountRecord account, string? instrumentLabel, bool isSeated)
        {
            Account = account;
            InstrumentLabel = instrumentLabel;
            IsSeated = isSeated;
        }
    }

    /// <summary>
    /// Shared reactive session service (Angular <c>@Injectable()</c> store equivalent) powering all 12 screens:
    /// resolves seated couch players, tracks the [YELLOW]-cycled active player/shopper,
    /// manages the active Band, and broadcasts reactive state updates.
    /// </summary>
    public static class CouchSessionService
    {
        private static Guid _overrideActiveAccountId = Guid.Empty;
        private static bool _subscribed;

        public static event Action? SessionChanged;

        public static void EnsureInitialized()
        {
            if (_subscribed)
            {
                return;
            }

            _subscribed = true;
            AccountContainer.AccountsChanged += HandleAccountsChanged;
        }

        private static void HandleAccountsChanged()
        {
            SessionChanged?.Invoke();
        }

        /// <summary>
        /// Returns currently seated human players' linked accounts; if no players are seated yet,
        /// falls back cleanly to the active band's members or all accounts so every menu remains live.
        /// </summary>
        public static List<SeatedAccountEntry> GetSeatedOrAvailableAccounts()
        {
            EnsureInitialized();
            var result = new List<SeatedAccountEntry>();
            var seen = new HashSet<Guid>();

            foreach (var player in PlayerContainer.Players)
            {
                if (player.Profile.IsBot) continue;
                var accId = AccountContainer.GetActiveAccountId(player.Profile.Id);
                if (!accId.HasValue || !seen.Add(accId.Value)) continue;
                var acc = AccountContainer.GetAccount(accId.Value);
                if (acc == null) continue;
                result.Add(new SeatedAccountEntry(acc, player.Profile.CurrentInstrument.ToString(), isSeated: true));
            }

            if (result.Count > 0)
            {
                return result;
            }

            var activeBand = AccountContainer.GetActiveBand();
            if (activeBand != null)
            {
                foreach (var member in AccountContainer.GetBandMembers(activeBand.Id))
                {
                    if (!seen.Add(member.AccountId)) continue;
                    var acc = AccountContainer.GetAccount(member.AccountId);
                    if (acc != null)
                    {
                        result.Add(new SeatedAccountEntry(acc, member.RoleLabel, isSeated: false));
                    }
                }
            }

            foreach (var acc in AccountContainer.GetAllAccounts()
                .OrderByDescending(a => a.LifetimeCurrencyEarned)
                .ThenByDescending(a => a.CurrencyBalance))
            {
                if (!seen.Add(acc.Id)) continue;
                result.Add(new SeatedAccountEntry(acc, null, isSeated: false));
            }

            return result;
        }

        public static Guid GetActiveAccountId()
        {
            EnsureInitialized();
            if (_overrideActiveAccountId != Guid.Empty && AccountContainer.GetAccount(_overrideActiveAccountId) != null)
            {
                return _overrideActiveAccountId;
            }

            return TourSessionManager.ResolvePrimarySeatedAccountId();
        }

        public static PlayerAccountRecord? GetActiveAccount()
        {
            Guid id = GetActiveAccountId();
            return id != Guid.Empty ? AccountContainer.GetAccount(id) : null;
        }

        public static BandRecord? GetActiveBand()
        {
            EnsureInitialized();
            return AccountContainer.GetActiveBand();
        }

        public static void SetActiveAccount(Guid accountId)
        {
            if (accountId == Guid.Empty || AccountContainer.GetAccount(accountId) == null)
            {
                return;
            }

            if (_overrideActiveAccountId != accountId)
            {
                _overrideActiveAccountId = accountId;
                SessionChanged?.Invoke();
            }
        }

        public static PlayerAccountRecord? CycleActiveAccount(int delta = 1)
        {
            var list = GetSeatedOrAvailableAccounts();
            if (list.Count == 0)
            {
                return null;
            }

            Guid current = GetActiveAccountId();
            int idx = list.FindIndex(e => e.Account.Id == current);
            if (idx < 0) idx = 0;
            int next = ((idx + delta) % list.Count + list.Count) % list.Count;
            _overrideActiveAccountId = list[next].Account.Id;
            SessionChanged?.Invoke();
            return list[next].Account;
        }

        public static void SetActiveBand(Guid bandId)
        {
            if (bandId == Guid.Empty) return;
            AccountContainer.SetActiveBand(bandId);
            SessionChanged?.Invoke();
        }

        public static void NotifyExternalChange()
        {
            SessionChanged?.Invoke();
        }
    }
}
