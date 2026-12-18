using System;
using System.Collections.Generic;
using PoolVip.Core;

// Small self-contained test runner (no NuGet packages needed): dotnet run --project Tools/CoreTests
public static class Program
{
    private static int _failed;
    private static int _passed;

    public static int Main()
    {
        Run("Full-ball stun stops the cue ball", StunShot);
        Run("Draw shot brings the cue ball back", DrawShot);
        Run("Follow shot keeps the cue ball going", FollowShot);
        Run("Straight ball into corner pocket", CornerPot);
        Run("Straight ball into side pocket", SidePot);
        Run("Break shot spreads the rack and stays on the table", BreakShot);
        Run("Simulation is deterministic", Deterministic);
        Run("Rolling distance matches rolling friction", RollingDistance);
        Run("Cushion rebound reverses the ball", CushionRebound);
        Run("Rules: scratch gives ball in hand", RuleScratch);
        Run("Rules: potting a solid on open table assigns groups", RuleAssignGroups);
        Run("Rules: early 8 ball loses", RuleEarlyEight);
        Run("Rules: legal 8 ball wins", RuleWinOnEight);
        Run("Aim prediction finds the object ball", AimPrediction);
        Run("AI plays a full frame without errors", AiFrame);

        Console.WriteLine($"\n{_passed} passed, {_failed} failed");
        return _failed == 0 ? 0 : 1;
    }

    private static void Run(string name, Action test)
    {
        try { test(); _passed++; Console.WriteLine("PASS  " + name); }
        catch (Exception e) { _failed++; Console.WriteLine("FAIL  " + name + "\n      " + e.Message); }
    }

    private static void Assert(bool cond, string msg) { if (!cond) throw new Exception(msg); }

    private static TableState Empty()
    {
        var t = new TableState();
        for (int i = 0; i < TableState.BallCount; i++) { t.Balls[i].Pocketed = true; t.Balls[i].PocketIndex = 0; }
        return t;
    }

    private static void Place(TableState t, int n, double x, double y)
    {
        t.Balls[n].Pocketed = false; t.Balls[n].PocketIndex = -1; t.Balls[n].Position = new Vec2(x, y);
    }

    private static void StunShot()
    {
        var ph = new PoolPhysics();
        var t = Empty(); Place(t, 0, -0.3, 0); Place(t, 1, 0.0, 0);
        // A touch of draw cancels natural roll at contact over this short distance.
        var r = ph.SimulateShot(t, new ShotInput(0, 0.35, 0, -0.25));
        double cueTravel = CueXAfterContact(r, 0.8) - (0.0 - 2 * ph.Config.BallRadius);
        Assert(r.FirstBallHit == 1, "cue should hit ball 1");
        Assert(Math.Abs(cueTravel) < 0.12, $"cue ball should nearly stop at contact, moved {cueTravel:F3}");
        Assert(r.Frames[(int)(1.0 / r.FrameInterval)][1].X > 0.3, "object ball should travel");
    }

    /// <summary>Cue ball X position a given time after its first contact (before balls come back off rails).</summary>
    private static double CueXAfterContact(ShotRecord r, double seconds)
    {
        double t0 = -1;
        foreach (var e in r.Events) if (e.Type == ShotEventType.BallBall) { t0 = e.Time; break; }
        Assert(t0 >= 0, "no contact");
        int idx = (int)((t0 + seconds) / r.FrameInterval);
        if (idx >= r.Frames.Count) idx = r.Frames.Count - 1;
        return r.Frames[idx][0].X;
    }

    private static void DrawShot()
    {
        var ph = new PoolPhysics();
        var t = Empty(); Place(t, 0, -0.4, 0.1); Place(t, 1, 0.0, 0.1);
        var r = ph.SimulateShot(t, new ShotInput(0, 0.5, 0, -1));
        double x = CueXAfterContact(r, 1.0);
        Assert(x < -0.25, $"cue ball should come back, was at {x:F3}");
    }

    private static void FollowShot()
    {
        var ph = new PoolPhysics();
        var t = Empty(); Place(t, 0, -0.4, 0.1); Place(t, 1, 0.0, 0.1);
        var r = ph.SimulateShot(t, new ShotInput(0, 0.45, 0, 1));
        double x = CueXAfterContact(r, 1.0);
        Assert(x > 0.25, $"cue ball should follow, was at {x:F3}");
    }

    private static void CornerPot()
    {
        var ph = new PoolPhysics();
        var pocket = ph.Geometry.Pockets[2];
        Vec2 dir = (pocket.Mouth - new Vec2(0.5, 0.0)).Normalized;
        var t = Empty();
        Vec2 obj = new Vec2(0.5, 0.0);
        Vec2 cue = obj - dir * 0.5;
        Place(t, 1, obj.X, obj.Y); Place(t, 0, cue.X, cue.Y);
        var r = ph.SimulateShot(t, new ShotInput(dir.Angle, 0.45));
        Assert(r.Final.Balls[1].Pocketed && r.Final.Balls[1].PocketIndex == 2, "ball 1 should drop in the top right corner");
    }

    private static void SidePot()
    {
        var ph = new PoolPhysics();
        var t = Empty(); Place(t, 3, 0.0, 0.0); Place(t, 0, 0.0, -0.4);
        var r = ph.SimulateShot(t, new ShotInput(Math.PI / 2, 0.4, 0, -0.3));
        Assert(r.Final.Balls[3].Pocketed && r.Final.Balls[3].PocketIndex == 1, "ball 3 should drop in the top side pocket");
        Assert(!r.Final.Balls[0].Pocketed, "cue ball should stay");
    }

    private static void BreakShot()
    {
        var ph = new PoolPhysics();
        int totalPotted = 0, totalMoved = 0;
        for (int seed = 1; seed <= 8; seed++)
        {
            var m = MatchState.NewMatch(ph, seed);
            var cue = m.Table.Balls[0].Position;
            double ang = (ph.Geometry.FootSpot - cue).Angle;
            var r = ph.SimulateShot(m.Table, new ShotInput(ang, 1.0));
            Assert(r.Duration < ph.Config.MaxSimulationTime - 0.1, "break should settle");
            int moved = 0;
            for (int i = 1; i < 16; i++)
            {
                var b = r.Final.Balls[i];
                if (b.Pocketed) { totalPotted++; continue; }
                Assert(Math.Abs(b.Position.X) < ph.Config.HalfLength && Math.Abs(b.Position.Y) < ph.Config.HalfWidth, $"ball {i} off the cloth {b.Position}");
                if ((b.Position - m.Table.Balls[i].Position).Length > 0.1) moved++;
            }
            Assert(moved >= 5, $"rack should spread, only {moved} moved");
            totalMoved += moved;
            for (int i = 0; i < 16; i++)
                for (int j = i + 1; j < 16; j++)
                    if (!r.Final.Balls[i].Pocketed && !r.Final.Balls[j].Pocketed)
                        Assert((r.Final.Balls[i].Position - r.Final.Balls[j].Position).Length > 2 * ph.Config.BallRadius - 1e-4, $"balls {i},{j} overlap");
        }
        Assert(totalMoved >= 8 * 8, $"breaks too weak on average ({totalMoved / 8.0:F1} balls moved)");
        Console.WriteLine($"      8 breaks: {totalPotted} balls potted, {totalMoved / 8.0:F1} balls moved on average");
    }

    private static void Deterministic()
    {
        var ph = new PoolPhysics();
        var m = MatchState.NewMatch(ph, 42);
        var shot = new ShotInput(0.003, 0.95, 0.3, 0.2);
        var a = ph.SimulateShot(m.Table, shot);
        var b = ph.SimulateShot(m.Table, shot);
        for (int i = 0; i < 16; i++)
            Assert(a.Final.Balls[i].Position.Equals(b.Final.Balls[i].Position), "final positions differ");
    }

    private static void RollingDistance()
    {
        var ph = new PoolPhysics();
        var t = Empty(); Place(t, 0, -0.9, 0);
        double p = 0.18;
        var r = ph.SimulateShot(t, new ShotInput(0, p));
        double v0 = ph.Config.PowerToSpeed(p);
        double vRoll = v0 * 5.0 / 7.0;
        double expectedRoll = vRoll * vRoll / (2 * ph.Config.RollingFriction * ph.Config.Gravity);
        double travelled = r.Final.Balls[0].Position.X + 0.9;
        Assert(travelled > expectedRoll * 0.9, $"travelled {travelled:F3}, rolling alone should give at least {expectedRoll:F3}");
        Assert(travelled < expectedRoll * 1.6, $"travelled too far {travelled:F3}");
    }

    private static void CushionRebound()
    {
        var ph = new PoolPhysics();
        var t = Empty(); Place(t, 0, 0.3, 0.0);
        var r = ph.SimulateShot(t, new ShotInput(Math.PI / 2, 0.3));
        bool hitCushion = r.Events.Exists(e => e.Type == ShotEventType.BallCushion);
        Assert(hitCushion, "should hit the top cushion");
        Assert(r.Final.Balls[0].Position.Y < ph.Config.HalfWidth - 0.05, "ball should come back off the cushion");
    }

    private static MatchState OpenTableMatch(PoolPhysics ph)
    {
        var m = new MatchState { Table = Empty(), IsBreak = false, BallInHand = false };
        return m;
    }

    private static void RuleScratch()
    {
        var ph = new PoolPhysics();
        var m = OpenTableMatch(ph);
        var corner = ph.Geometry.Pockets[2];
        Vec2 dir = (corner.Mouth - new Vec2(0.6, 0.2)).Normalized;
        Place(m.Table, 0, 0.6, 0.2); Place(m.Table, 5, -0.8, -0.4);
        var r = ph.SimulateShot(m.Table, new ShotInput(dir.Angle, 0.4));
        var res = EightBallRules.Apply(ph, m, r);
        Assert(res.Foul == FoulType.Scratch || res.Foul == FoulType.NoBallHit, $"expected a foul, got {res.Foul}");
        Assert(m.BallInHand && m.CurrentPlayer == 1, "opponent should get ball in hand");
        Assert(!m.Table.Balls[0].Pocketed, "cue ball should be back on the table");
    }

    private static void RuleAssignGroups()
    {
        var ph = new PoolPhysics();
        var m = OpenTableMatch(ph);
        Place(m.Table, 3, 0.0, 0.0); Place(m.Table, 0, 0.0, -0.4); Place(m.Table, 12, -0.7, -0.3); Place(m.Table, 8, 0.8, -0.3);
        var r = ph.SimulateShot(m.Table, new ShotInput(Math.PI / 2, 0.4, 0, -0.3));
        var res = EightBallRules.Apply(ph, m, r);
        Assert(res.Outcome == ShotOutcome.Continue, $"shooter should continue, got {res.Outcome} {res.Message}");
        Assert(m.Groups[0] == BallGroup.Solids && m.Groups[1] == BallGroup.Stripes, "groups should be assigned");
    }

    private static void RuleEarlyEight()
    {
        var ph = new PoolPhysics();
        var m = OpenTableMatch(ph);
        m.Groups[0] = BallGroup.Solids; m.Groups[1] = BallGroup.Stripes;
        Place(m.Table, 8, 0.0, 0.0); Place(m.Table, 0, 0.0, -0.4); Place(m.Table, 2, -0.7, -0.3); Place(m.Table, 10, 0.7, -0.3);
        var r = ph.SimulateShot(m.Table, new ShotInput(Math.PI / 2, 0.4, 0, -0.3));
        var res = EightBallRules.Apply(ph, m, r);
        Assert(res.Outcome == ShotOutcome.Loss && m.Winner == 1, $"potting the 8 early should lose, got {res.Outcome}");
    }

    private static void RuleWinOnEight()
    {
        var ph = new PoolPhysics();
        var m = OpenTableMatch(ph);
        m.Groups[0] = BallGroup.Solids; m.Groups[1] = BallGroup.Stripes;
        Place(m.Table, 8, 0.0, 0.0); Place(m.Table, 0, 0.0, -0.4); Place(m.Table, 10, 0.7, -0.3);
        Assert(m.RequiresCalledPocket, "8 ball must be called");
        var r = ph.SimulateShot(m.Table, new ShotInput(Math.PI / 2, 0.4, 0, -0.3, 1));
        var res = EightBallRules.Apply(ph, m, r);
        Assert(res.Outcome == ShotOutcome.Win && m.Winner == 0, $"legal 8 should win, got {res.Outcome} {res.Message}");
    }

    private static void AimPrediction()
    {
        var ph = new PoolPhysics();
        var m = OpenTableMatch(ph);
        Place(m.Table, 0, -0.5, 0); Place(m.Table, 4, 0.2, 0.01);
        var p = AimPredictor.Predict(ph, m, 0);
        Assert(p.HitBall == 4, "should predict ball 4");
        Assert(Math.Abs(p.GhostBall.X - (0.2 - Math.Sqrt(Math.Pow(2 * ph.Config.BallRadius, 2) - 0.0001))) < 1e-6, "ghost ball position");
    }

    private static void AiFrame()
    {
        var ph = new PoolPhysics();
        var ai = new PoolAI(ph, 7) { Difficulty = PoolAI.Level.Hard };
        var m = MatchState.NewMatch(ph, 3);
        int shots = 0;
        var sw = System.Diagnostics.Stopwatch.StartNew();
        while (!m.IsOver && shots < 120)
        {
            if (m.BallInHand)
            {
                var pos = ai.ChooseCuePlacement(m);
                m.Table.Balls[0].Position = pos;
                m.BallInHand = false;
            }
            var shot = ai.ChooseShot(m);
            var r = ph.SimulateShot(m.Table, shot, false);
            EightBallRules.Apply(ph, m, r);
            shots++;
        }
        Console.WriteLine($"      AI frame: {shots} shots, winner {m.Winner}, {sw.ElapsedMilliseconds} ms");
        Assert(shots > 0, "AI should shoot");
    }
}
