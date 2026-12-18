using System;
using System.Collections.Generic;
using PoolVip.Core;
using PoolVip.Core.Online;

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
        Run("Online: JSON round trip", JsonRoundTrip);
        Run("Online: server view parses", ServerViewParse);
        Run("Online: table coordinates and shot body", SaqrMapping);
        Run("Online: Arabic shaping and order", ArabicShaping);
        Run("VIP: account card, rankings and rewards parse", AccountParse);
        Run("VIP: progress to the next level", VipProgress);
        Run("VIP: cue shop unlocks", CueUnlocks);
        Run("Sound: server shot events", ServerEvents);

        Console.WriteLine($"\n{_passed} passed, {_failed} failed");
        return _failed == 0 ? 0 : 1;
    }

    private static void AccountParse()
    {
        var c = SaqrCard.Parse(MiniJson.Parse("{\"name\":\"Ayman\",\"code\":\"123456\",\"chips\":5000000,\"level\":4,\"rounds\":20,\"wins\":11,\"best\":900000,\"vip\":3,\"likes\":7,\"rank\":12,\"friends\":2}"));
        Assert(c.Name == "Ayman" && c.Code == "123456" && c.Chips == 5000000 && c.Level == 4 && c.Rounds == 20 && c.Wins == 11 && c.Vip == 3 && c.Rank == 12 && c.Friends == 2, "card");
        var b = SaqrLeaderboard.Parse(MiniJson.Parse("{\"kind\":\"level\",\"top\":[{\"id\":\"a\",\"name\":\"X\",\"vip\":2,\"val\":9,\"rank\":1,\"me\":false},{\"id\":\"b\",\"name\":\"Y\",\"vip\":0,\"val\":5,\"rank\":2,\"me\":true}],\"me\":{\"rank\":2,\"val\":5},\"total\":80}"));
        Assert(b.Kind == "level" && b.Top.Count == 2 && b.Top[1].Me && b.Top[0].Value == 9 && b.MyRank == 2 && b.Total == 80, "leaderboard");
        var d = SaqrReward.Parse(MiniJson.Parse("{\"chips\":1200000,\"amount\":200000,\"nextDaily\":1800000000000}"));
        Assert(d.Amount == 200000 && d.Chips == 1200000 && d.NextDaily == 1800000000000, "daily");
        var w = SaqrReward.Parse(MiniJson.Parse("{\"seg\":3,\"prize\":2800000000,\"mult\":1.4,\"chips\":5,\"left\":2}"));
        Assert(w.Segment == 3 && w.Amount == 2800000000 && Math.Abs(w.Mult - 1.4) < 1e-9 && w.SpinsLeft == 2, "wheel");
    }

    private static void VipProgress()
    {
        Assert(SaqrVip.Progress(0, 0) == 0, "start");
        Assert(Math.Abs(SaqrVip.Progress(0, 500) - 0.5) < 1e-9, "half way to VIP 1");
        Assert(Math.Abs(SaqrVip.Progress(1, 3000) - 0.5) < 1e-9, "half way to VIP 2");
        Assert(SaqrVip.Progress(SaqrVip.Max, 1e12) == 1, "top level is full");
        Assert(SaqrVip.Need.Length == SaqrVip.WheelMult.Length, "tables match");
    }

    private static void CueUnlocks()
    {
        Assert(CueCatalog.All[0].Unlocked(0, 1), "first cue is free");
        var ids = new HashSet<string>();
        foreach (var c in CueCatalog.All) { Assert(ids.Add(c.Id), "unique id " + c.Id); Assert(CueCatalog.Find(c.Id) == c, "find"); }
        var royal = CueCatalog.Find("royal");
        Assert(royal != null && !royal.Unlocked(8, 9) && royal.Unlocked(8, 10) && !royal.Unlocked(7, 99), "VIP and level both needed");
        Assert(CueCatalog.Find("nope") == CueCatalog.All[0], "unknown cue falls back to the free one");
    }

    private static void ServerEvents()
    {
        var c = PoolConfig.Default;
        var raw = MiniJson.Arr(MiniJson.Parse("[[0,1,0,3,500],[30,2,3,-1,200],[60,3,3,2,100],[1,9]]"));
        var e = SaqrMap.ToEvents(c, raw);
        Assert(e.Count == 3, "bad rows dropped");
        Assert(e[0].Type == ShotEventType.BallBall && e[1].Type == ShotEventType.BallCushion && e[2].Type == ShotEventType.Pocketed, "types");
        Assert(e[1].Time > e[0].Time && e[2].Time > e[1].Time, "in time order");
        Assert(e[0].Speed > e[1].Speed && e[0].Speed > 0, "speed scaled");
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

    private static void JsonRoundTrip()
    {
        var o = MiniJson.Obj(MiniJson.Parse("{\"a\":[1,2.5,-3e2,null,true],\"s\":\"\\u0635\\u0642\\u0631 \\\"x\\\"\",\"n\":{}}"));
        Assert(MiniJson.Arr(o["a"]).Count == 5 && (double)MiniJson.Arr(o["a"])[2] == -300, "array numbers");
        Assert(MiniJson.Str(o, "s") == "صقر \"x\"", "unicode string");
        string back = MiniJson.Serialize(new Dictionary<string, object> { ["id"] = 12L, ["ang"] = 0.5, ["ok"] = false, ["t"] = "a\nb" });
        var o2 = MiniJson.Obj(MiniJson.Parse(back));
        Assert(MiniJson.Num(o2, "id") == 12 && MiniJson.Num(o2, "ang") == 0.5 && !MiniJson.Bool(o2, "ok") && MiniJson.Str(o2, "t") == "a\nb", "serialize: " + back);
    }

    private static void ServerViewParse()
    {
        string json = "{\"id\":42,\"status\":\"play\",\"me\":1,\"stake\":1000,\"prize\":2000,\"seats\":[{\"name\":\"علي\",\"bot\":false},{\"name\":\"Ayman\",\"bot\":true}]," +
                      "\"groups\":[\"stripe\",\"solid\"],\"hand\":true,\"brk\":false,\"balls\":[[250,250],null,[700,100]],\"turn\":1,\"left\":12000,\"turnMs\":30000," +
                      "\"last\":{\"seq\":3,\"by\":0,\"foul\":\"الكرة البيضا دخلت\",\"pots\":[0],\"frames\":[[1,2],[3,4]]}}";
        var v = ServerView.Parse(MiniJson.Parse(json));
        Assert(v.Id == 42 && v.Playing && v.MyTurn && v.Seats.Count == 2 && v.Seats[1].Bot, "fields");
        Assert(v.Balls[0].HasValue && !v.Balls[1].HasValue && v.Balls[2].Value.X == 700, "balls");
        Assert(v.Last.Seq == 3 && v.Last.Frames.Count == 2 && v.Last.Pots[0] == 0, "last shot");
        var m = SaqrMap.ToMatch(PoolConfig.Default, v);
        Assert(m.CurrentPlayer == 1 && m.BallInHand && m.Groups[0] == BallGroup.Stripes && m.Groups[1] == BallGroup.Solids, "match state");
        Assert(m.Table.Balls[1].Pocketed && !m.Table.Balls[0].Pocketed, "pocketed balls");
        Assert(Math.Abs(m.Table.Balls[0].Position.X + PoolConfig.Default.HalfLength / 2) < 1e-9, "cue ball x");
        Assert(m.Winner < 0, "no winner while playing");
    }

    private static void SaqrMapping()
    {
        var c = PoolConfig.Default;
        var corner = SaqrMap.ToCore(c, 0, 0);
        Assert(Math.Abs(corner.X + c.HalfLength) < 1e-9 && Math.Abs(corner.Y - c.HalfWidth) < 1e-9, "top-left corner maps to (-L/2, +W/2)");
        var back = SaqrMap.ToServer(c, new Vec2(0.31, -0.12));
        var again = SaqrMap.ToCore(c, back.X, back.Y);
        Assert(Math.Abs(again.X - 0.31) < 1e-12 && Math.Abs(again.Y + 0.12) < 1e-12, "round trip");
        // Pockets: the server's pocket 0..5 are ours too.
        var g = new TableGeometry(c);
        var p2 = SaqrMap.ToServer(c, g.Pockets[2].Center);
        Assert(p2.X > 900 && p2.Y < 50, "pocket 2 is top-right on the server");
        // A shot to the right and up in core space goes right and up on screen (negative y) on the server.
        var body = SaqrMap.ShootBody(c, 7, new ShotInput(0.3, 2.0, 0.2, 0.5, 2), new Vec2(0, 0));
        Assert((double)body["ang"] == -0.3 && (double)body["power"] == 1.0 && (int)body["call"] == 2, "angle, power clamp, call");
        var spin = (Dictionary<string, object>)body["spin"];
        Assert((double)spin["y"] == -0.5, "follow is negative y on the server");
        var place = (Dictionary<string, object>)body["place"];
        Assert((double)place["x"] == 500 && (double)place["y"] == 250, "placement at the centre");
        // Frames: pocketed balls keep their last spot, rolling spin follows the motion.
        var raw = new List<object>();
        for (int f = 0; f < 2; f++)
        {
            var row = new List<object>();
            for (int i = 0; i < 16; i++) { row.Add(i == 1 && f == 1 ? -100.0 : 100.0 + f * 10 * (i == 0 ? 1 : 0)); row.Add(i == 1 && f == 1 ? -100.0 : 200.0); }
            raw.Add(row);
        }
        var frames = SaqrMap.ToFrames(c, raw);
        Assert(frames.Count == 2 && frames[1][1].Pocketed && frames[1][1].X == frames[0][1].X, "pocketed frame");
        Assert(frames[1][0].X > frames[0][0].X && frames[1][0].WY > 0, "cue ball rolls to +x");
        var t = new TableState();
        for (int i = 1; i < 16; i++) { t.Balls[i].Pocketed = true; }
        Assert(SaqrMap.CanPlaceCue(c, t, new Vec2(0, 0)), "free placement allowed");
        Assert(!SaqrMap.CanPlaceCue(c, t, SaqrMap.ToCore(c, 5, 250)), "placement inside the rail refused");
    }

    private static void ArabicShaping()
    {
        Assert(ArabicText.Fix("Hello 123") == "Hello 123", "latin unchanged");
        string s = ArabicText.Fix("صقر");
        // ص initial FEBB, ق medial FED8, ر final FEAE, shown right to left: ر ق ص
        Assert(s == "\uFEAE\uFED8\uFEBB", "shaped: " + string.Join(" ", Array.ConvertAll(s.ToCharArray(), ch => ((int)ch).ToString("X4"))));
        string la = ArabicText.Fix("لا");
        Assert(la == "\uFEFB", "lam-alef ligature");
        string mixed = ArabicText.Fix("ربح 2000");
        Assert(mixed.Contains("2000"), "digits keep their order: " + mixed);
    }
}

