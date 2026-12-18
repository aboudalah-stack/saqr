using System;
using System.Threading.Tasks;
using PoolVip.Core;
using PoolVip.Core.Online;
using UnityEngine;

namespace PoolVip.Game
{
    /// <summary>
    /// Runs the VIP centre on the Saqr server: profile card, cue shop, daily gift, wheel and rankings.
    /// The chosen cue is kept on the phone (pool.cue) and only changes how the cue looks.
    /// </summary>
    public sealed class VipCenter : MonoBehaviour
    {
        public const string CueKey = "pool.cue";

        public VipCenterView View;
        public MainMenuView Menu;
        public OnlineMatch Online;
        public CueView Cue;

        private SaqrClient Client => Online.Client;
        private string _rankKind = "wealth";
        private SaqrCard _card;
        private int _version; // drops answers that arrive after the tab changed

        public static string SavedCue => PlayerPrefs.GetString(CueKey, "classic");

        public void Init()
        {
            ApplySavedCue();
            Menu.OpenVip += tab => { Menu.SetVisible(false); View.SetVisible(true); View.Open(tab); };
            Menu.ToggleSound += () => { var s = SoundBank.Instance; if (s != null) { s.SetMuted(!s.Muted); Menu.SetSoundOn(!s.Muted); } };
            Menu.SetSoundOn(SoundBank.Instance == null || !SoundBank.Instance.Muted);
            View.Closed += Close;
            View.SignIn += () => { View.SetVisible(false); Online.Open(); };
            View.TabOpened += Load;
            View.CueSelected += SelectCue;
            View.ClaimDaily += () => Run(async () =>
            {
                var r = await Client.ClaimDaily();
                SoundBank.Instance?.PlayCoins();
                View.SetStatus("+" + OnlineLobbyView.Coins(r.Amount) + " coins");
                View.ShowDaily(Client.Profile, Now());
                Menu.SetAccount(Client.Profile);
            });
            View.Spin += () => Run(async () =>
            {
                var r = await Client.SpinWheel();
                View.SetStatus("");
                View.SpinTo(r.Segment, () =>
                {
                    if (r.Amount > 0) { SoundBank.Instance?.PlayCoins(); View.SetStatus("You won " + OnlineLobbyView.Coins(r.Amount) + (r.Mult > 1 ? "  (x" + r.Mult.ToString("0.0") + " VIP)" : "") + "  ·  spins left " + r.SpinsLeft); }
                    else if (r.Segment == 1) View.SetStatus("You won 5 kicks  ·  spins left " + r.SpinsLeft);
                    else View.SetStatus("No luck this time  ·  spins left " + r.SpinsLeft);
                    Menu.SetAccount(Client.Profile);
                });
            });
            View.RankingKind += kind => { _rankKind = kind; Load(VipCenterView.Tab.Ranking); };
            Client.SessionChanged += () => Menu.SetAccount(Client.SignedIn ? Client.Profile : null);
            Menu.SetAccount(Client.SignedIn ? Client.Profile : null);
            if (Client.SignedIn) Run(async () => { await Client.RefreshProfile(); Menu.SetAccount(Client.Profile); ApplySavedCue(); }, false);
        }

        private static long Now() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        private void Close()
        {
            View.SetVisible(false);
            Menu.SetVisible(true);
            Menu.SetAccount(Client.SignedIn ? Client.Profile : null);
        }

        private void Load(VipCenterView.Tab tab)
        {
            int v = ++_version;
            if (tab == VipCenterView.Tab.Cues)
            {
                var p = Client.SignedIn ? Client.Profile : null;
                View.ShowCues(SavedCue, p?.Vip ?? 0, p?.Level ?? 1, Client.SignedIn);
                return;
            }
            if (!Client.SignedIn) { View.ShowSignInNeeded(); return; }
            View.ShowLoading();
            Run(async () =>
            {
                switch (tab)
                {
                    case VipCenterView.Tab.Profile:
                        await Client.RefreshProfile();
                        _card = await Client.Card();
                        if (v == _version) View.ShowProfile(Client.Profile, _card);
                        break;
                    case VipCenterView.Tab.Daily:
                        await Client.RefreshProfile();
                        if (v == _version) View.ShowDaily(Client.Profile, Now());
                        break;
                    case VipCenterView.Tab.Ranking:
                        var board = await Client.Leaderboard(_rankKind);
                        if (v == _version) View.ShowRanking(board, _rankKind);
                        break;
                }
                Menu.SetAccount(Client.Profile);
            });
        }

        private void SelectCue(string id)
        {
            var cue = CueCatalog.Find(id);
            var p = Client.SignedIn ? Client.Profile : null;
            if (cue == null || !cue.Unlocked(p?.Vip ?? 0, p?.Level ?? 1)) { View.SetStatus("This cue is still locked"); return; }
            PlayerPrefs.SetString(CueKey, id);
            PlayerPrefs.Save();
            Cue.SetStyle(cue);
            View.ShowCues(id, p?.Vip ?? 0, p?.Level ?? 1, Client.SignedIn);
            View.SetStatus(cue.Name + " is ready");
        }

        /// <summary>Puts the saved cue on the table, falling back to the free one if it is no longer unlocked.</summary>
        private void ApplySavedCue()
        {
            var p = Client != null && Client.SignedIn ? Client.Profile : null;
            var cue = CueCatalog.Find(SavedCue);
            if (cue == null || (p != null && !cue.Unlocked(p.Vip, p.Level)) || (p == null && !cue.Unlocked(0, 1))) cue = CueCatalog.All[0];
            Cue.SetStyle(cue);
        }

        private async void Run(Func<Task> work, bool showErrors = true)
        {
            try { await work(); }
            catch (SaqrException e) { if (showErrors) View.SetStatus(e.Message); }
            catch (Exception e) { Debug.LogException(e); if (showErrors) View.SetStatus("Something went wrong, try again"); }
        }
    }
}
