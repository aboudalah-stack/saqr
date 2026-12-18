using System;
using System.Threading.Tasks;
using PoolVip.Core;
using PoolVip.Core.Online;
using UnityEngine;

namespace PoolVip.Game
{
    /// <summary>
    /// Plays 8-ball on the Saqr server. The server simulates every shot, applies the rules, runs the turn
    /// clock, fills empty seats with bots and pays the winner from the Saqr coins, so nothing the phone sends
    /// can change a result. This class signs in, opens tables, polls the table state, plays the server's
    /// frames and sends the player's shots.
    /// </summary>
    public sealed class OnlineMatch : MonoBehaviour
    {
        public PoolGameController Game;
        public OnlineLobbyView Lobby;
        public MainMenuView Menu;
        public SaqrClient Client { get; private set; }

        private ServerView _view;
        private int _lastSeq = -1;
        private bool _onTable;       // the 3D table is showing this server table
        private bool _resultShown;
        private bool _polling;
        private bool _requesting;
        private float _nextPoll;
        private float _leaveArmedUntil;

        private PoolConfig Config => Game.Physics.Config;

        public void Init()
        {
            Client = new SaqrClient();
            Menu.PlayOnline += Open;

            Lobby.Guest += () => Run(async () => { await Client.SignInGuest(); await AfterSignIn(); });
            Lobby.Provider += p => { Lobby.SetStatus("Finish signing in, then come back to the game"); Client.SignInWithProvider(p); };
            Lobby.SignOut += () => { Client.SignOut(); Lobby.ShowSignIn(); Lobby.SetStatus(""); };
            Lobby.QuickMatch += stake => Run(async () => Enter(await Client.PoolAction("join", ("stake", stake), ("size", 2))));
            Lobby.CreateRoom += stake => Run(async () => Enter(await Client.PoolAction("create", ("stake", stake))));
            Lobby.JoinCode += code =>
            {
                if (code.Length != 6) { Lobby.SetStatus("Enter the 6-digit room code"); return; }
                Run(async () => Enter(await Client.PoolAction("code", ("code", code))));
            };
            Lobby.StartNow += () => { if (_view != null) Run(async () => Handle(await Client.PoolAction("start", ("id", _view.Id)))); };
            Lobby.LeaveRoom += () => Run(async () => { await LeaveTable(); ShowLobby(); });
            Lobby.Back += () => { if (_view != null && _view.Waiting) Run(async () => { await LeaveTable(); CloseToMenu(); }); else CloseToMenu(); };

            Game.LocalShotTaken += OnLocalShot;
            Game.OnlineLeave += OnLeavePressed;
            Game.OnlineAgain += () => { _view = null; _onTable = false; Game.HideTable(); ShowLobby(); };
            Menu.SetOnlineAvailable(true);
        }

        // ------------------------------------------------------------------ screens

        public void Open()
        {
            Menu.SetVisible(false);
            Game.HideTable();
            Lobby.SetVisible(true);
            Lobby.SetStatus("");
            if (!Client.SignedIn) { Lobby.ShowSignIn(); return; }
            Lobby.ShowLobby(Client.Profile);
            Run(async () =>
            {
                await Client.RefreshProfile();
                Lobby.SetAccount(Client.Profile);
                var open = await Client.PoolAction("state"); // a table left open (app closed mid-game): carry on
                if (open != null && (open.Waiting || open.Playing)) Enter(open);
            }, false);
        }

        private void ShowLobby()
        {
            _view = null;
            _polling = false;
            Lobby.SetVisible(true);
            if (Client.SignedIn) Lobby.ShowLobby(Client.Profile); else Lobby.ShowSignIn();
            if (Client.SignedIn) Run(async () => { await Client.RefreshProfile(); Lobby.SetAccount(Client.Profile); }, false);
        }

        private void CloseToMenu()
        {
            _view = null;
            _polling = false;
            _onTable = false;
            Lobby.SetVisible(false);
            Game.ShowMenu();
        }

        private async Task AfterSignIn()
        {
            await Client.InitPlayer();
            Lobby.ShowLobby(Client.Profile);
            Lobby.SetStatus("");
        }

        /// <summary>Called by GameBootstrap when the browser returns to saqrpool://login after Facebook / Google.</summary>
        public void HandleDeepLink(string url)
        {
            if (!Client.HandleDeepLink(url)) return;
            if (!Lobby.Visible) { Menu.SetVisible(false); Game.HideTable(); Lobby.SetVisible(true); }
            Run(AfterSignIn);
        }

        // ------------------------------------------------------------------ table

        private void Enter(ServerView v)
        {
            if (v == null) { Lobby.SetStatus("No table found"); return; }
            _view = v;
            _onTable = false;
            _resultShown = false;
            _lastSeq = v.Last?.Seq ?? -1; // don't replay a shot that happened before we arrived
            _polling = true;
            _nextPoll = Time.time + 0.8f;
            Lobby.SetStatus("");
            Handle(v, false);
        }

        private void Handle(ServerView v) => Handle(v, true);

        private void Handle(ServerView v, bool playShots)
        {
            if (_view == null) return;
            if (v == null || v.Id == 0)
            {
                _polling = false;
                if (_onTable && !_resultShown) Game.ShowOnlineResult("TABLE CLOSED", "");
                else ShowLobby();
                return;
            }
            _view = v;

            if (v.Waiting)
            {
                Game.HideTable();
                Lobby.SetVisible(true);
                Lobby.ShowWaiting(v);
                return;
            }

            if (!_onTable)
            {
                _onTable = true;
                Lobby.SetVisible(false);
                Game.StartOnline(SeatName(v, 0), SeatName(v, 1), SeatInfo(v, 0), SeatInfo(v, 1), Math.Max(0, v.Me));
            }

            // A shot we have not seen yet: play the server's frames, then show where the balls ended.
            if (v.Last != null && v.Last.Seq != _lastSeq)
            {
                if (Game.PlayingShot && !Game.AwaitingShot) return; // still showing the previous shot; the next poll brings this one again
                _lastSeq = v.Last.Seq;
                if (playShots && v.Last.Frames != null && v.Last.Frames.Count > 1)
                {
                    Game.PlayServerShot(SaqrMap.ToFrames(Config, v.Last.Frames), SaqrMap.ToEvents(Config, v.Last.Events),
                        SaqrMap.ToMatch(Config, v), ShotMessage(v));
                    return;
                }
            }

            if (Game.PlayingShot) return;
            if (v.Done)
            {
                if (_resultShown) return;
                _resultShown = true;
                _polling = false;
                bool won = v.Winner.HasValue && v.Winner.Value == v.Me;
                string sub = won ? "+" + OnlineLobbyView.Coins(v.Prize) + " coins" : ArabicText.Fix(v.Why ?? "");
                Game.SyncServerState(SaqrMap.ToMatch(Config, v), false, 0, v.TurnMs, "");
                Game.ShowOnlineResult(won ? "YOU WIN!" : "YOU LOSE", sub);
                if (won) SoundBank.Instance?.PlayWin(); else SoundBank.Instance?.PlayLose();
                Run(async () => { await Client.RefreshProfile(); }, false);
                return;
            }
            Game.SyncServerState(SaqrMap.ToMatch(Config, v), v.MyTurn, v.LeftMs ?? v.TurnMs, v.TurnMs,
                v.MyTurn ? "" : "Opponent's turn");
        }

        private static string SeatName(ServerView v, int i) => i < v.Seats.Count && v.Seats[i].Name.Length > 0 ? v.Seats[i].Name : "Player " + (i + 1);
        private static string SeatInfo(ServerView v, int i) => i < v.Seats.Count && v.Seats[i].Bot ? "Bot" : i == v.Me ? "You" : "Saqr";

        private static string ShotMessage(ServerView v)
        {
            if (v.Last == null || string.IsNullOrEmpty(v.Last.Foul)) return null;
            return ArabicText.Fix(v.Last.Foul);
        }

        private void Update()
        {
            if (!_polling || _view == null || _requesting || Time.time < _nextPoll) return;
            Poll();
        }

        private async void Poll()
        {
            _requesting = true;
            long id = _view.Id;
            try
            {
                var v = await Client.PoolAction("state", ("id", id), ("seq", _lastSeq));
                if (_view != null && _view.Id == id) Handle(v);
            }
            catch (SaqrException e)
            {
                if (e.Status == 0) Game.Hud.ShowMessage(ArabicText.Fix(e.Message)); // offline: keep trying
                else if (_view != null) { Game.Hud.ShowMessage(ArabicText.Fix(e.Message)); }
            }
            catch (Exception e) { Debug.LogException(e); }
            finally
            {
                _requesting = false;
                _nextPoll = Time.time + (_view != null && _view.Waiting ? 1.5f : 0.8f);
            }
        }

        private async void OnLocalShot(ShotInput shot, Vec2 cueBall)
        {
            if (!Game.Online || _view == null) return;
            Vec2? place = Game.Match.BallInHand ? cueBall : (Vec2?)null;
            var body = SaqrMap.ShootBody(Config, _view.Id, shot, place);
            try
            {
                var v = await Client.Pool(body);
                Handle(v);
            }
            catch (SaqrException e) { Game.CancelServerShot(ArabicText.Fix(e.Message)); }
            catch (Exception e) { Debug.LogException(e); Game.CancelServerShot("Shot not sent"); }
        }

        private void OnLeavePressed()
        {
            if (_view != null && _view.Playing && Time.time > _leaveArmedUntil)
            {
                _leaveArmedUntil = Time.time + 3f;
                Game.Hud.ShowMessage("Tap again to leave: you lose the stake", 3f);
                return;
            }
            Run(async () =>
            {
                await LeaveTable();
                _onTable = false;
                Game.HideTable();
                ShowLobby();
            });
        }

        private async Task LeaveTable()
        {
            if (_view == null) return;
            long id = _view.Id;
            _polling = false;
            _view = null;
            try { await Client.PoolAction("leave", ("id", id)); }
            catch (SaqrException) { }
        }

        /// <summary>Runs a server call with the lobby buttons locked and the error shown.</summary>
        private async void Run(Func<Task> work, bool lockUi = true)
        {
            if (lockUi) { Lobby.SetBusy(true); Lobby.SetStatus("..."); }
            try
            {
                await work();
                if (lockUi) Lobby.SetStatus("");
            }
            catch (SaqrException e) { Lobby.SetStatus(e.Message); }
            catch (Exception e) { Debug.LogException(e); Lobby.SetStatus("Something went wrong, try again"); }
            finally { if (lockUi) Lobby.SetBusy(false); }
        }
    }
}
