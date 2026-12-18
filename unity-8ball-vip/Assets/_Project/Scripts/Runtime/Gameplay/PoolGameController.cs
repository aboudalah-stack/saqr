using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using PoolVip.Core;
using PoolVip.Core.Online;
using UnityEngine;

namespace PoolVip.Game
{
    public enum PlayerKind { Human, Computer, Remote }

    /// <summary>
    /// Runs one frame of 8-ball: turns, aiming, ball in hand, the shot simulation and its playback,
    /// rule judging, the turn timer and the computer opponent. The physics and rules live in PoolVip.Core,
    /// so an online match only has to exchange ShotInput values (see LocalShotTaken / ExecuteRemoteShot).
    /// </summary>
    public sealed class PoolGameController : MonoBehaviour
    {
        public const float TurnLimit = 30f;

        private enum Phase { Menu, Aim, Computer, Remote, Striking, Playback, Judged, GameOver, Server }

        // Scene pieces (assigned by GameBootstrap)
        public PoolPhysics Physics;
        public TableView Table;
        public BallSet Balls;
        public CueView Cue;
        public AimGuideView Guide;
        public PoolCameraRig CameraRig;
        public HudView Hud;
        public MainMenuView Menu;
        public TableInput Input;

        /// <summary>Raised when the local player shoots: shot plus cue ball position (for online relay).</summary>
        public event Action<ShotInput, Vec2> LocalShotTaken;
        /// <summary>Raised after each judged shot.</summary>
        public event Action<RuleResult> ShotJudged;

        public MatchState Match => _match;

        /// <summary>True while a Saqr server table drives the match (the server simulates and judges every shot).</summary>
        public bool Online { get; private set; }
        /// <summary>Raised when the player leaves an online table from the HUD menu button.</summary>
        public event Action OnlineLeave;
        /// <summary>Raised when the result panel's button is pressed after an online game.</summary>
        public event Action OnlineAgain;
        /// <summary>Busy playing a shot: the online driver waits before applying a newer table state.</summary>
        /// <summary>Our stroke is animating and its frames have not come back from the server yet.</summary>
        public bool AwaitingShot => _phase == Phase.Striking && _awaitServer;
        public bool PlayingShot => _phase == Phase.Striking || _phase == Phase.Playback || _phase == Phase.Judged;

        private Phase _phase = Phase.Menu;
        private MatchState _match;
        private readonly PlayerKind[] _kinds = { PlayerKind.Human, PlayerKind.Computer };
        private readonly string[] _names = { "You", "Computer" };
        private PoolAI _ai;
        private PoolAI.Level _aiLevel = PoolAI.Level.Medium;

        // Aim state
        private double _aimAngle;
        private Vector2 _spin;
        private int _calledPocket = -1;
        private bool _pocketManual;
        private bool _draggingCueBall;
        private float _turnTime;
        private AimPrediction _prediction;

        // Shot state
        private ShotInput _pendingShot;
        private Task<ShotRecord> _simTask;
        private ShotRecord _record;
        private bool _strikeContact;
        private float _playTime;
        private int _nextEvent;
        private float _phaseTimer;

        // Online state
        private float _onlineTurnEnds;
        private float _onlineTurnLength = TurnLimit;
        private bool _awaitServer;
        private MatchState _onlineAfter;
        private string _onlineMessage;

        // Computer state
        private Task<(bool place, Vec2 pos, ShotInput shot)> _aiTask;
        private double _aiStartAngle;
        private float _aiPower;

        public void Init()
        {
            Menu.PlayComputer += level => { _aiLevel = level; StartMatch(PlayerKind.Human, PlayerKind.Computer, "You", "Computer"); };
            Menu.PlayLocal += () => StartMatch(PlayerKind.Human, PlayerKind.Human, "Player 1", "Player 2");

            Hud.MenuPressed += () => { if (Online) OnlineLeave?.Invoke(); else ShowMenu(); };
            Hud.RematchPressed += () => { if (Online) OnlineAgain?.Invoke(); else StartMatch(_kinds[0], _kinds[1], _names[0], _names[1]); };
            Hud.ToggleViewPressed += () => CameraRig.ToggleView();
            Hud.PocketPressed += p => { _calledPocket = p; _pocketManual = true; };
            Hud.Spin.SpinChanged += s => _spin = s;
            Hud.FineAim.Rotate += deg => { if (CanAim) { _aimAngle -= deg * Mathf.Deg2Rad; _pocketManual = false; } };
            Hud.Power.Released += OnPowerReleased;

            Input.Pressed += OnPressed;
            Input.Dragged += OnDragged;
            Input.Released += (s, w) => _draggingCueBall = false;
            Input.Zoomed += z => CameraRig.Zoom(z);
            Input.Orbited += (yaw, pitch) => CameraRig.Orbit(yaw, pitch);

            Cue.OnStrikeContact += () => { _strikeContact = true; SoundBank.Instance?.PlayStrike((float)_pendingShot.Power); };
            ShowMenu();
        }

        // ------------------------------------------------------------------ match flow

        public void ShowMenu()
        {
            _phase = Phase.Menu;
            Online = false;
            _awaitServer = false;
            Hud.SetVisible(false);
            Hud.HideResult();
            Menu.SetVisible(true);
            Cue.SetVisible(false);
            Guide.SetVisible(false);
            if (_match == null)
            {
                // Show a racked table behind the menu.
                Balls.ShowState(MatchState.NewMatch(Physics, 1).Table);
            }
            CameraRig.SetMode(PoolCameraRig.Mode.TopDown);
        }

        public void StartMatch(PlayerKind p0, PlayerKind p1, string name0, string name1, int seed = 0, int breaker = 0)
        {
            Online = false;
            _kinds[0] = p0; _kinds[1] = p1;
            _names[0] = name0; _names[1] = name1;
            if (seed == 0) seed = Environment.TickCount & 0x7fffffff;
            _match = MatchState.NewMatch(Physics, seed, breaker);
            _ai = new PoolAI(Physics, seed ^ 0x5bd1e995) { Difficulty = _aiLevel };

            Menu.SetVisible(false);
            Hud.SetVisible(true);
            Hud.HideResult();
            for (int i = 0; i < 2; i++)
            {
                string info = _kinds[i] == PlayerKind.Computer ? "VIP Bot · " + _aiLevel : "VIP 1";
                Hud.SetPlayer(i, _names[i], info, _names[i].Length > 0 ? _names[i][0] : '?');
            }
            Balls.ShowState(_match.Table);
            BeginTurn();
        }

        private void BeginTurn()
        {
            if (Online) { _phase = Phase.Server; ApplyOnlineTurn(); return; }
            if (_match.IsOver) { EndMatch(); return; }
            int cur = _match.CurrentPlayer;
            _turnTime = 0;
            _spin = Vector2.zero;
            Hud.Spin.SetSpin(Vector2.zero);
            Hud.Power.SetPower(0);
            _calledPocket = -1;
            _pocketManual = false;
            _draggingCueBall = false;
            EnsureCueBallOnTable();
            _aimAngle = DefaultAimAngle();

            Hud.SetActivePlayer(cur);
            Hud.SetGroups(_match);
            Hud.SetTimer(0, 1); Hud.SetTimer(1, 1);
            Balls.ShowState(_match.Table);

            switch (_kinds[cur])
            {
                case PlayerKind.Human:
                    _phase = Phase.Aim;
                    Hud.SetControlsVisible(true);
                    Hud.SetHint(_match.BallInHand
                        ? (_match.BallInHandBehindHeadString ? "Ball in hand: drag the white ball behind the line" : "Ball in hand: drag the white ball anywhere")
                        : "Drag on the table to aim, pull the power bar to shoot");
                    break;
                case PlayerKind.Computer:
                    _phase = Phase.Computer;
                    Hud.SetControlsVisible(false);
                    Hud.SetHint(_names[cur] + " is thinking...");
                    StartComputerTurn();
                    break;
                case PlayerKind.Remote:
                    _phase = Phase.Remote;
                    Hud.SetControlsVisible(false);
                    Hud.SetHint("Waiting for " + _names[cur] + "...");
                    break;
            }
            CameraRig.SetMode(CameraRig.Prefer3D ? PoolCameraRig.Mode.Aim : PoolCameraRig.Mode.TopDown);
        }

        private void EndMatch()
        {
            _phase = Phase.GameOver;
            Cue.SetVisible(false);
            Guide.SetVisible(false);
            Hud.SetControlsVisible(false);
            Hud.ShowPocketButtons(false, null, null, -1);
            int w = _match.Winner;
            if (Online) return; // the online driver shows the result with the prize
            string title = _kinds[w] == PlayerKind.Human && (_kinds[0] != _kinds[1] || true) ? _names[w] + " WINS!" : _names[w] + " wins";
            if (_kinds[0] == PlayerKind.Human && _kinds[1] != PlayerKind.Human)
                title = w == 0 ? "YOU WIN!" : "YOU LOSE";
            if (_kinds[w] == PlayerKind.Human) SoundBank.Instance?.PlayWin(); else SoundBank.Instance?.PlayLose();
            Hud.ShowResult(title, "Shots played: " + _match.ShotNumber);
        }

        // ------------------------------------------------------------------ per-frame

        private bool CanAim => _phase == Phase.Aim;

        private void Update()
        {
            switch (_phase)
            {
                case Phase.Aim: UpdateAim(); break;
                case Phase.Computer: UpdateComputer(); break;
                case Phase.Remote: UpdateTimer(false); break;
                case Phase.Server: if (_match != null && !_match.IsOver) UpdateTimer(false); break;
                case Phase.Striking: UpdateStriking(); break;
                case Phase.Playback: UpdatePlayback(); break;
                case Phase.Judged:
                    _phaseTimer -= Time.deltaTime;
                    if (_phaseTimer <= 0) BeginTurn();
                    break;
            }
        }

        private void UpdateAim()
        {
            if (UpdateTimer(true)) return;
            Vector3 cueBall = CoordMap.BallCenter(_match.Table.Balls[0].Position);
            Vector3 dir = CoordMap.Direction(_aimAngle);
            _prediction = AimPredictor.Predict(Physics, _match, _aimAngle);

            Guide.SetVisible(!_draggingCueBall);
            if (!_draggingCueBall) Guide.Show(_prediction, _prediction.HitIsLegal);
            Cue.SetVisible(!_draggingCueBall);
            Cue.Aim(cueBall, dir, Hud.Power.Dragging ? Hud.Power.Power : 0f, _spin);
            CameraRig.SetTargets(cueBall, dir);

            if (_match.RequiresCalledPocket)
            {
                if (!_pocketManual) _calledPocket = SuggestPocket(_prediction);
                Hud.ShowPocketButtons(true, CameraRig.Cam, Table.PocketWorld, _calledPocket);
            }
            else Hud.ShowPocketButtons(false, null, null, -1);
        }

        /// <summary>Counts down the turn clock. Returns true if the turn timed out.</summary>
        private bool UpdateTimer(bool local)
        {
            _turnTime += Time.deltaTime;
            if (Online)
            {
                // The server owns the clock (and plays a timed-out turn itself).
                Hud.SetTimer(_match.CurrentPlayer, Mathf.Clamp01((_onlineTurnEnds - Time.time) / _onlineTurnLength));
                return false;
            }
            Hud.SetTimer(_match.CurrentPlayer, 1f - _turnTime / TurnLimit);
            if (!local || _turnTime < TurnLimit) return false;
            var r = EightBallRules.TimeOut(_match);
            Hud.ShowMessage(r.Message);
            Cue.SetVisible(false);
            Guide.SetVisible(false);
            Hud.ShowPocketButtons(false, null, null, -1);
            ShotJudged?.Invoke(r);
            _phase = Phase.Judged;
            _phaseTimer = 1.2f;
            return true;
        }

        // ------------------------------------------------------------------ human input

        private void OnPressed(Vector2 screen, Vector3 cloth)
        {
            if (!CanAim) return;
            Vector3 cueBall = CoordMap.BallCenter(_match.Table.Balls[0].Position);
            float grab = CoordMap.BallRadius * (CameraRig.CurrentMode == PoolCameraRig.Mode.TopDown ? 3.5f : 5f);
            if (_match.BallInHand && Vector3.Distance(new Vector3(cloth.x, cueBall.y, cloth.z), cueBall) < grab)
            {
                _draggingCueBall = true;
                return;
            }
            if (CameraRig.CurrentMode == PoolCameraRig.Mode.TopDown) AimAt(cloth);
        }

        private void OnDragged(Vector2 screen, Vector2 delta, Vector3 cloth)
        {
            if (!CanAim) return;
            if (_draggingCueBall)
            {
                var p = CoordMap.ToTable(cloth);
                bool ok = Online ? SaqrMap.CanPlaceCue(Physics.Config, _match.Table, p)
                                 : Physics.IsValidCuePlacement(_match.Table, p, _match.BallInHandBehindHeadString);
                if (ok)
                {
                    _match.Table.Balls[0].Position = p;
                    Balls.Balls[0].Place(p);
                }
                return;
            }
            if (CameraRig.CurrentMode == PoolCameraRig.Mode.TopDown) AimAt(cloth);
            else
            {
                // In the 3D view a horizontal swipe turns the cue (slower near the ball for precision).
                float dpiScale = Screen.dpi > 0 ? 160f / Screen.dpi : 1f;
                _aimAngle -= delta.x * dpiScale * 0.0025f;
                _pocketManual = false;
            }
        }

        private void AimAt(Vector3 cloth)
        {
            Vec2 cue = _match.Table.Balls[0].Position;
            Vec2 target = CoordMap.ToTable(cloth);
            if ((target - cue).Length < CoordMap.BallRadius * 0.5) return;
            _aimAngle = (target - cue).Angle;
            _pocketManual = false;
        }

        private void OnPowerReleased(float power)
        {
            if (!CanAim || power < 0.03f) { Hud.Power.SetPower(0); return; }
            var shot = new ShotInput(_aimAngle, Mathf.Clamp01(power), _spin.x, _spin.y,
                _match.RequiresCalledPocket ? _calledPocket : -1);
            LocalShotTaken?.Invoke(shot, _match.Table.Balls[0].Position);
            Shoot(shot);
        }

        /// <summary>Plays a shot that arrived from the network (online stage). Places the cue ball first if needed.</summary>
        public void ExecuteRemoteShot(ShotInput shot, Vec2 cueBallPosition)
        {
            if (_phase != Phase.Remote) return;
            if (_match.BallInHand && Physics.IsValidCuePlacement(_match.Table, cueBallPosition, _match.BallInHandBehindHeadString))
                _match.Table.Balls[0].Position = cueBallPosition;
            Balls.ShowState(_match.Table);
            Shoot(shot);
        }

        // ------------------------------------------------------------------ shooting

        private void Shoot(ShotInput shot)
        {
            _pendingShot = shot;
            _aimAngle = shot.Angle;
            Hud.SetControlsVisible(false);
            Hud.ShowPocketButtons(false, null, null, -1);
            Hud.SetHint("");
            Guide.SetVisible(false);
            _match.BallInHand = false;

            if (Online)
            {
                // The server simulates the shot; its frames arrive through PlayServerShot.
                _simTask = null;
                _awaitServer = true;
            }
            else
            {
                // Simulate on a worker thread while the cue stroke animates.
                var start = _match.Table.Clone();
                var physics = Physics;
                _simTask = Task.Run(() => physics.SimulateShot(start, shot, true));
            }

            Vector3 cueBall = CoordMap.BallCenter(_match.Table.Balls[0].Position);
            Cue.SetVisible(true);
            Cue.Aim(cueBall, CoordMap.Direction(shot.Angle), (float)shot.Power, new Vector2((float)shot.SpinSide, (float)shot.SpinVertical));
            _strikeContact = false;
            Cue.PlayStrike();
            _phase = Phase.Striking;
            _phaseTimer = 0;
        }

        private void UpdateStriking()
        {
            _phaseTimer += Time.deltaTime;
            if (!_strikeContact && _phaseTimer < 0.5f) return;
            if (Online)
            {
                if (_record == null || _awaitServer) { Cue.SetVisible(false); return; }
                _playTime = 0;
                _nextEvent = 0;
                _phase = Phase.Playback;
                CameraRig.SetMode(PoolCameraRig.Mode.Follow);
                return;
            }
            if (!_simTask.IsCompleted) return;
            if (_simTask.IsFaulted)
            {
                Debug.LogException(_simTask.Exception);
                Hud.ShowMessage("Shot error");
                _phase = Phase.Judged; _phaseTimer = 0.5f;
                return;
            }
            _record = _simTask.Result;
            _simTask = null;
            _playTime = 0;
            _nextEvent = 0;
            _phase = Phase.Playback;
            CameraRig.SetMode(PoolCameraRig.Mode.Follow);
        }

        private void UpdatePlayback()
        {
            float dt = Time.deltaTime;
            _playTime += dt;
            var frames = _record.Frames;
            float fi = (float)(_playTime / _record.FrameInterval);
            int i = Mathf.Min((int)fi, frames.Count - 1);
            int j = Mathf.Min(i + 1, frames.Count - 1);
            Balls.ShowFrame(frames[i], frames[j], fi - i, dt);
            var events = _record.Events;
            while (_nextEvent < events.Count && events[_nextEvent].Time <= _playTime)
                SoundBank.Instance?.PlayEvent(events[_nextEvent++]);
            var cf = frames[j][0];
            CameraRig.SetTargets(new Vector3(cf.X, CoordMap.BallRadius, cf.Y), CoordMap.Direction(_pendingShot.Angle));

            if (i >= frames.Count - 1 && _playTime > _record.Duration + 0.35f) Judge();
        }

        private void Judge()
        {
            if (Online)
            {
                _record = null;
                if (_onlineAfter != null) _match = _onlineAfter;
                _onlineAfter = null;
                Balls.ShowState(_match.Table);
                Hud.SetGroups(_match);
                if (!string.IsNullOrEmpty(_onlineMessage)) Hud.ShowMessage(_onlineMessage);
                _phase = Phase.Judged;
                _phaseTimer = 0.5f;
                return;
            }
            var result = EightBallRules.Apply(Physics, _match, _record);
            EnsureCueBallOnTable();
            Balls.ShowState(_match.Table);
            string msg = result.Foul != FoulType.None ? EightBallRules.FoulMessage(result.Foul) : result.Message;
            if (!string.IsNullOrEmpty(msg) && result.Outcome != ShotOutcome.Win && result.Outcome != ShotOutcome.Loss)
                Hud.ShowMessage(msg);
            ShotJudged?.Invoke(result);
            Hud.SetGroups(_match);
            _phase = Phase.Judged;
            _phaseTimer = result.Outcome == ShotOutcome.Continue ? 0.35f : 0.9f;
        }

        // ------------------------------------------------------------------ computer

        private void StartComputerTurn()
        {
            var snapshot = _match.Clone();
            var ai = _ai;
            _aiStartAngle = _aimAngle;
            _phaseTimer = 0;
            _aiPower = 0;
            _aiTask = Task.Run(() =>
            {
                bool place = snapshot.BallInHand;
                Vec2 pos = snapshot.Table.Balls[0].Position;
                if (place)
                {
                    pos = ai.ChooseCuePlacement(snapshot);
                    snapshot.Table.Balls[0].Position = pos;
                }
                return (place, pos, ai.ChooseShot(snapshot));
            });
        }

        private void UpdateComputer()
        {
            UpdateTimer(false);
            _phaseTimer += Time.deltaTime;
            Vector3 cueBall = CoordMap.BallCenter(_match.Table.Balls[0].Position);

            if (_aiTask != null && (!_aiTask.IsCompleted || _phaseTimer < 0.9f))
            {
                Cue.SetVisible(false);
                Guide.SetVisible(false);
                CameraRig.SetTargets(cueBall, CoordMap.Direction(_aimAngle));
                return;
            }
            if (_aiTask != null)
            {
                if (_aiTask.IsFaulted)
                {
                    Debug.LogException(_aiTask.Exception);
                    _aiTask = null;
                    _pendingShot = new ShotInput(_aimAngle, 0.5);
                }
                else
                {
                    var r = _aiTask.Result;
                    _aiTask = null;
                    if (r.place && Physics.IsValidCuePlacement(_match.Table, r.pos, _match.BallInHandBehindHeadString))
                    {
                        _match.Table.Balls[0].Position = r.pos;
                        Balls.ShowState(_match.Table);
                    }
                    _pendingShot = r.shot;
                }
                _aiStartAngle = _aimAngle;
                _phaseTimer = 0;
            }

            // Turn the cue onto the chosen line, then draw back and shoot.
            float turn = Mathf.Clamp01(_phaseTimer / 0.8f);
            float ease = turn * turn * (3 - 2 * turn);
            double delta = Math.Atan2(Math.Sin(_pendingShot.Angle - _aiStartAngle), Math.Cos(_pendingShot.Angle - _aiStartAngle));
            _aimAngle = _aiStartAngle + delta * ease;
            float pull = Mathf.Clamp01((_phaseTimer - 0.9f) / 0.5f) * (float)_pendingShot.Power;
            cueBall = CoordMap.BallCenter(_match.Table.Balls[0].Position);
            Vector3 dir = CoordMap.Direction(_aimAngle);
            Cue.SetVisible(true);
            Cue.Aim(cueBall, dir, pull, new Vector2((float)_pendingShot.SpinSide, (float)_pendingShot.SpinVertical));
            CameraRig.SetTargets(cueBall, dir);
            if (_phaseTimer > 1.5f) Shoot(_pendingShot);
        }

        // ------------------------------------------------------------------ online (Saqr server)

        /// <summary>Opens an online table: seat <paramref name="me"/> is played here, the other seat comes from the server.</summary>
        public void StartOnline(string name0, string name1, string info0, string info1, int me)
        {
            Online = true;
            _awaitServer = false;
            _record = null;
            _onlineAfter = null;
            _kinds[0] = me == 0 ? PlayerKind.Human : PlayerKind.Remote;
            _kinds[1] = me == 1 ? PlayerKind.Human : PlayerKind.Remote;
            _names[0] = name0; _names[1] = name1;
            Menu.SetVisible(false);
            Hud.SetVisible(true);
            Hud.HideResult();
            Hud.SetPlayer(0, ArabicText.Fix(name0), info0, Letter(name0));
            Hud.SetPlayer(1, ArabicText.Fix(name1), info1, Letter(name1));
            _phase = Phase.Server;
            Cue.SetVisible(false);
            Guide.SetVisible(false);
            Hud.SetControlsVisible(false);
        }

        /// <summary>Shows the latest table from the server when no shot is playing.</summary>
        public void SyncServerState(MatchState m, bool myTurn, double leftMs, double turnMs, string hint)
        {
            if (!Online || PlayingShot || _phase == Phase.GameOver) return;
            _onlineTurnLength = Mathf.Max(1f, (float)turnMs / 1000f);
            _onlineTurnEnds = Time.time + (float)leftMs / 1000f;
            bool sameTurn = _match != null && m.CurrentPlayer == _match.CurrentPlayer;
            if (_phase == Phase.Aim && myTurn && sameTurn) return; // keep the player's aim and cue ball
            bool refresh = !sameTurn || _phase != Phase.Server || m.IsOver != (_match != null && _match.IsOver);
            _match = m;
            Hud.SetGroups(m);
            Hud.SetHint(myTurn ? "" : hint ?? "");
            if (refresh || myTurn) { _phase = Phase.Server; ApplyOnlineTurn(); }
            else Balls.ShowState(m.Table);
        }

        private void ApplyOnlineTurn()
        {
            if (_match == null) return;
            if (_match.IsOver) { Cue.SetVisible(false); Guide.SetVisible(false); Hud.SetControlsVisible(false); Balls.ShowState(_match.Table); return; }
            int cur = _match.CurrentPlayer;
            Hud.SetActivePlayer(cur);
            Balls.ShowState(_match.Table);
            if (_kinds[cur] == PlayerKind.Human)
            {
                _spin = Vector2.zero;
                Hud.Spin.SetSpin(Vector2.zero);
                Hud.Power.SetPower(0);
                _calledPocket = -1;
                _pocketManual = false;
                _draggingCueBall = false;
                _aimAngle = DefaultAimAngle();
                _phase = Phase.Aim;
                Hud.SetControlsVisible(true);
                Hud.SetHint(_match.BallInHand ? "Ball in hand: drag the white ball anywhere" : "Your turn");
                CameraRig.SetMode(CameraRig.Prefer3D ? PoolCameraRig.Mode.Aim : PoolCameraRig.Mode.TopDown);
            }
            else
            {
                _phase = Phase.Server;
                Cue.SetVisible(false);
                Guide.SetVisible(false);
                Hud.SetControlsVisible(false);
                Hud.ShowPocketButtons(false, null, null, -1);
                CameraRig.SetMode(PoolCameraRig.Mode.TopDown);
            }
        }

        /// <summary>
        /// Plays a shot the server simulated (ours or the opponent's), then shows <paramref name="after"/>.
        /// </summary>
        public void PlayServerShot(List<BallFrame[]> frames, List<ShotEvent> events, MatchState after, string message)
        {
            if (!Online) return;
            _onlineAfter = after;
            _onlineMessage = message;
            if (frames == null || frames.Count < 2) { _awaitServer = false; _record = null; Judge(); return; }
            var record = new ShotRecord { FrameInterval = SaqrMap.FrameInterval };
            record.Frames.AddRange(frames);
            if (events != null) record.Events.AddRange(events);
            record.Duration = (frames.Count - 1) * SaqrMap.FrameInterval;
            _record = record;

            if (_phase == Phase.Striking && _awaitServer)
            {
                _awaitServer = false; // our own stroke is animating: playback starts at contact
                return;
            }
            // Opponent's shot: show the cue along the line the white ball took, then play.
            double angle = _aimAngle;
            var f0 = frames[0][0];
            for (int i = 1; i < frames.Count; i++)
            {
                var f = frames[i][0];
                double dx = f.X - f0.X, dy = f.Y - f0.Y;
                if (dx * dx + dy * dy > 1e-6) { angle = Math.Atan2(dy, dx); break; }
            }
            _match.Table.Balls[0].Position = new Vec2(f0.X, f0.Y);
            _match.Table.Balls[0].Pocketed = false;
            Balls.ShowState(_match.Table);
            _pendingShot = new ShotInput(angle, 0.6);
            _aimAngle = angle;
            Hud.SetControlsVisible(false);
            Hud.ShowPocketButtons(false, null, null, -1);
            Guide.SetVisible(false);
            Cue.SetVisible(true);
            Cue.Aim(CoordMap.BallCenter(_match.Table.Balls[0].Position), CoordMap.Direction(angle), 0.6f, Vector2.zero);
            _strikeContact = false;
            Cue.PlayStrike();
            _awaitServer = false;
            _phase = Phase.Striking;
            _phaseTimer = 0;
        }

        /// <summary>The server refused our shot: let the player aim again.</summary>
        public void CancelServerShot(string message)
        {
            if (!Online) return;
            _awaitServer = false;
            _record = null;
            if (!string.IsNullOrEmpty(message)) Hud.ShowMessage(message);
            _phase = Phase.Server;
            ApplyOnlineTurn();
        }

        /// <summary>Shows the end of an online game.</summary>
        public void ShowOnlineResult(string title, string sub)
        {
            _phase = Phase.GameOver;
            Cue.SetVisible(false);
            Guide.SetVisible(false);
            Hud.SetControlsVisible(false);
            Hud.ShowPocketButtons(false, null, null, -1);
            Hud.ShowResult(title, sub);
        }

        /// <summary>Leaves online mode and hides the table HUD (used while the lobby is open).</summary>
        public void HideTable()
        {
            Online = false;
            _awaitServer = false;
            _phase = Phase.Menu;
            Hud.SetVisible(false);
            Hud.HideResult();
            Cue.SetVisible(false);
            Guide.SetVisible(false);
            CameraRig.SetMode(PoolCameraRig.Mode.TopDown);
        }

        private static char Letter(string name)
        {
            if (string.IsNullOrEmpty(name)) return '?';
            string shaped = ArabicText.Fix(name.Substring(0, 1));
            return shaped.Length > 0 ? shaped[0] : name[0];
        }

        // ------------------------------------------------------------------ helpers

        private void EnsureCueBallOnTable()
        {
            ref var cue = ref _match.Table.Balls[0];
            if (!cue.Pocketed && Physics.IsValidCuePlacement(_match.Table, cue.Position, false)) return;
            cue.Pocketed = false;
            cue.PocketIndex = -1;
            cue.Velocity = default;
            cue.AngularVelocity = default;
            Vec2 spot = Physics.Geometry.HeadSpot;
            double R = Physics.Config.BallRadius;
            for (int ring = 0; ring < 40; ring++)
                for (int k = 0; k < 12; k++)
                {
                    double a = k * Math.PI / 6;
                    var p = spot + new Vec2(Math.Cos(a), Math.Sin(a)) * (ring * R * 0.8);
                    cue.Position = p;
                    if (Physics.IsValidCuePlacement(_match.Table, p, false)) return;
                }
        }

        private double DefaultAimAngle()
        {
            var t = _match.Table;
            Vec2 cue = t.Balls[0].Position;
            if (_match.IsBreak) return (Physics.Geometry.FootSpot - cue).Angle;
            double best = double.MaxValue;
            double angle = 0;
            for (int i = 1; i < TableState.BallCount; i++)
            {
                if (t.Balls[i].Pocketed || !_match.IsLegalFirstContact(_match.CurrentPlayer, i)) continue;
                double d = (t.Balls[i].Position - cue).Length;
                if (d < best) { best = d; angle = (t.Balls[i].Position - cue).Angle; }
            }
            return angle;
        }

        /// <summary>Pocket the object ball is heading for, used as the default called pocket.</summary>
        private int SuggestPocket(AimPrediction p)
        {
            if (p.HitBall < 0) return Math.Max(_calledPocket, 0);
            Vec2 from = _match.Table.Balls[p.HitBall].Position;
            int best = 0;
            double bestDot = double.MinValue;
            var pockets = Physics.Geometry.Pockets;
            for (int i = 0; i < pockets.Length; i++)
            {
                Vec2 to = pockets[i].Center - from;
                double len = to.Length;
                if (len < 1e-9) return i;
                double dot = (to.X * p.ObjectDirection.X + to.Y * p.ObjectDirection.Y) / len;
                if (dot > bestDot) { bestDot = dot; best = i; }
            }
            return best;
        }
    }
}
