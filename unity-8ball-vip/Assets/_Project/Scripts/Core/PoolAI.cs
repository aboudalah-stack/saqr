using System;
using System.Collections.Generic;

namespace PoolVip.Core
{
    /// <summary>
    /// Computer opponent for practice games. It looks for straight-in pots (target ball to pocket with a clear
    /// path), checks candidates with the real simulation, and scores the outcome (balls kept, fouls avoided,
    /// cue ball position for the next shot). Difficulty adds aim error and limits the number of candidates.
    /// </summary>
    public sealed class PoolAI
    {
        public enum Level { Easy, Medium, Hard, Pro }

        private readonly PoolPhysics _physics;
        private readonly Random _rng;
        public Level Difficulty = Level.Medium;

        public PoolAI(PoolPhysics physics, int seed)
        {
            _physics = physics;
            _rng = new Random(seed);
        }

        private double AimErrorRadians
        {
            get
            {
                switch (Difficulty)
                {
                    case Level.Easy: return 0.035;
                    case Level.Medium: return 0.014;
                    case Level.Hard: return 0.005;
                    default: return 0.0015;
                }
            }
        }

        private int Evaluations
        {
            get
            {
                switch (Difficulty)
                {
                    case Level.Easy: return 4;
                    case Level.Medium: return 10;
                    case Level.Hard: return 24;
                    default: return 48;
                }
            }
        }

        private struct Candidate
        {
            public ShotInput Shot;
            public double Heuristic;
        }

        /// <summary>Chooses a cue ball spot when the AI has ball in hand.</summary>
        public Vec2 ChooseCuePlacement(MatchState match)
        {
            var geo = _physics.Geometry;
            double R = _physics.Config.BallRadius;
            Vec2 best = match.Table.Balls[0].Position;
            double bestScore = double.MinValue;
            for (int attempt = 0; attempt < 60; attempt++)
            {
                double x = (_rng.NextDouble() * 2 - 1) * (_physics.Config.HalfLength - 3 * R);
                double y = (_rng.NextDouble() * 2 - 1) * (_physics.Config.HalfWidth - 3 * R);
                if (match.BallInHandBehindHeadString)
                    x = -_physics.Config.HalfLength + 3 * R + _rng.NextDouble() * (geo.HeadStringX + _physics.Config.HalfLength - 4 * R);
                var p = new Vec2(x, y);
                if (!_physics.IsValidCuePlacement(match.Table, p, match.BallInHandBehindHeadString)) continue;
                var copy = match.Clone();
                copy.Table.Balls[0].Position = p;
                double score = 0;
                foreach (var c in FindPotCandidates(copy)) score = Math.Max(score, c.Heuristic);
                if (score > bestScore) { bestScore = score; best = p; }
            }
            return best;
        }

        /// <summary>Picks the shot to play.</summary>
        public ShotInput ChooseShot(MatchState match)
        {
            if (match.IsBreak)
            {
                double ang = (new Vec2(_physics.Geometry.FootSpot.X, 0) - match.Table.Balls[0].Position).Angle;
                return new ShotInput(ang + (_rng.NextDouble() - 0.5) * 0.01, 1.0, 0, 0.1);
            }

            var candidates = FindPotCandidates(match);
            candidates.Sort((a, b) => b.Heuristic.CompareTo(a.Heuristic));

            ShotInput best = SafetyShot(match);
            double bestScore = double.MinValue;
            int evals = 0;
            foreach (var c in candidates)
            {
                if (evals >= Evaluations) break;
                foreach (double spin in new[] { 0.0, 0.5, -0.5 })
                {
                    var shot = c.Shot;
                    shot.SpinVertical = spin;
                    double score = Evaluate(match, shot);
                    evals++;
                    if (score > bestScore) { bestScore = score; best = shot; }
                }
            }

            // Human-like error on the final stroke.
            best.Angle += Gaussian() * AimErrorRadians;
            return best;
        }

        private double Evaluate(MatchState match, ShotInput shot)
        {
            var record = _physics.SimulateShot(match.Table, shot, false);
            var copy = match.Clone();
            var result = EightBallRules.Apply(_physics, copy, record);
            int me = match.CurrentPlayer;
            switch (result.Outcome)
            {
                case ShotOutcome.Win: return 1000;
                case ShotOutcome.Loss: return -1000;
                case ShotOutcome.Foul: return -200;
                case ShotOutcome.TurnOver: return -50 + LeaveQuality(copy, 1 - me) * -0.5;
                default: return 100 + LeaveQuality(copy, me);
            }
        }

        /// <summary>How good the next shot is for player (0..100).</summary>
        private double LeaveQuality(MatchState state, int player)
        {
            var temp = state.Clone();
            temp.CurrentPlayer = player;
            double best = 0;
            foreach (var c in FindPotCandidates(temp)) best = Math.Max(best, c.Heuristic);
            return best;
        }

        private List<Candidate> FindPotCandidates(MatchState match)
        {
            var list = new List<Candidate>();
            var table = match.Table;
            var geo = _physics.Geometry;
            double R = _physics.Config.BallRadius;
            Vec2 cue = table.Balls[0].Position;
            int player = match.CurrentPlayer;

            for (int b = 1; b < TableState.BallCount; b++)
            {
                if (table.Balls[b].Pocketed || !match.IsLegalFirstContact(player, b)) continue;
                Vec2 obj = table.Balls[b].Position;
                for (int p = 0; p < geo.Pockets.Length; p++)
                {
                    Vec2 target = geo.Pockets[p].Mouth;
                    Vec2 toPocket = target - obj;
                    double distPocket = toPocket.Length;
                    Vec2 potDir = toPocket / distPocket;
                    Vec2 ghost = obj - potDir * (2 * R);
                    Vec2 toGhost = ghost - cue;
                    double distGhost = toGhost.Length;
                    if (distGhost < 1e-6) continue;
                    Vec2 aimDir = toGhost / distGhost;
                    double cut = Math.Acos(Math.Max(-1, Math.Min(1, Vec2.Dot(aimDir, potDir))));
                    if (cut > 1.30) continue; // thinner than ~75 degrees is not realistic

                    // Corner pockets accept balls from a wide angle, side pockets only from the front.
                    if (!geo.Pockets[p].IsCorner && Math.Abs(potDir.Y) < 0.45) continue;

                    if (!PathClear(table, cue, ghost, 0, b)) continue;
                    if (!PathClear(table, obj, target, b, -1)) continue;

                    double difficulty = distGhost * 0.6 + distPocket * 0.9 + cut * cut * 1.8;
                    double heuristic = Math.Max(1, 100 - difficulty * 35);
                    double speedNeeded = Math.Min(1.0, 0.18 + (distGhost + distPocket / Math.Max(0.25, Math.Cos(cut))) * 0.17);
                    var shot = new ShotInput(aimDir.Angle, speedNeeded, 0, 0,
                        match.RequiresCalledPocket ? p : -1);
                    list.Add(new Candidate { Shot = shot, Heuristic = heuristic });
                }
            }
            return list;
        }

        private bool PathClear(TableState table, Vec2 from, Vec2 to, int ignoreA, int ignoreB)
        {
            double R = _physics.Config.BallRadius;
            Vec2 d = to - from;
            double len = d.Length;
            if (len < 1e-9) return true;
            Vec2 dir = d / len;
            for (int i = 0; i < TableState.BallCount; i++)
            {
                if (i == ignoreA || i == ignoreB || table.Balls[i].Pocketed) continue;
                Vec2 rel = table.Balls[i].Position - from;
                double along = Vec2.Dot(rel, dir);
                if (along < 0 || along > len) continue;
                double perp = Math.Abs(Vec2.Cross(dir, rel));
                if (perp < 2 * R * 0.98) return false;
            }
            return true;
        }

        /// <summary>No pot available: roll gently into the first legal ball.</summary>
        private ShotInput SafetyShot(MatchState match)
        {
            var table = match.Table;
            Vec2 cue = table.Balls[0].Position;
            double best = double.MaxValue;
            double angle = _rng.NextDouble() * Math.PI * 2;
            for (int b = 1; b < TableState.BallCount; b++)
            {
                if (table.Balls[b].Pocketed || !match.IsLegalFirstContact(match.CurrentPlayer, b)) continue;
                double d = (table.Balls[b].Position - cue).Length;
                if (d < best && PathClear(table, cue, table.Balls[b].Position, 0, b))
                {
                    best = d;
                    angle = (table.Balls[b].Position - cue).Angle;
                }
            }
            int pocket = match.RequiresCalledPocket ? _physics.NearestPocket(table.Balls[8].Position) : -1;
            return new ShotInput(angle, 0.35, 0, 0, pocket);
        }

        private double Gaussian()
        {
            double u1 = 1.0 - _rng.NextDouble();
            double u2 = _rng.NextDouble();
            return Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Cos(2.0 * Math.PI * u2);
        }
    }
}
