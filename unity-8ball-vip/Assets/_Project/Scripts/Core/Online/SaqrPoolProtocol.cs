using System;
using System.Collections.Generic;
using static PoolVip.Core.Online.MiniJson;

namespace PoolVip.Core.Online
{
    /// <summary>A seat at a Saqr pool table.</summary>
    public sealed class ServerSeat
    {
        public string Name = "";
        public bool Bot;
        public bool Left;
    }

    /// <summary>The last shot the server simulated (frames only when the client has not seen it yet).</summary>
    public sealed class ServerShot
    {
        public int Seq;
        public int By;
        public string Foul;
        public List<int> Pots = new List<int>();
        public List<object> Frames;   // raw: [[x0,y0,...,x15,y15], ...] in server units, -100 = pocketed
        public List<object> Events;   // raw: [frame, kind, a, b, strength]
    }

    /// <summary>
    /// What the Saqr "pool" edge function returns for a table (see supabase/functions/pool/index.ts, view()).
    /// The server simulates every shot and owns the rules, the coins and the timer.
    /// </summary>
    public sealed class ServerView
    {
        public long Id;
        public string Status = "";      // wait | play | done
        public int Me = -1;
        public long Stake;
        public long Prize;
        public string Code;             // private room code while waiting
        public bool Local;
        public bool Practice;
        public List<ServerSeat> Seats = new List<ServerSeat>();
        public string[] Groups = new string[2];
        public bool Hand;
        public bool Brk;
        public Vec2?[] Balls = new Vec2?[16]; // server units, null = pocketed (empty while waiting)
        public int? Turn;
        public ServerShot Last;
        public string Why;
        public double? LeftMs;
        public double TurnMs = 30000;
        public double? WaitLeftMs;
        public int? Winner;
        public long Version;

        public bool Waiting => Status == "wait";
        public bool Playing => Status == "play";
        public bool Done => Status == "done";
        public bool MyTurn => Playing && Turn.HasValue && Turn.Value == Me;
        public bool HasBalls => Balls[0].HasValue || Array.Exists(Balls, b => b.HasValue);

        public static ServerView Parse(object json)
        {
            var d = Obj(json);
            if (d == null) return null;
            var v = new ServerView
            {
                Id = (long)Num(d, "id"),
                Status = Str(d, "status") ?? "",
                Me = IntOrNull(d, "me") ?? -1,
                Stake = (long)Num(d, "stake"),
                Prize = (long)Num(d, "prize"),
                Code = Str(d, "code"),
                Local = Bool(d, "local"),
                Practice = Bool(d, "practice"),
                Hand = Bool(d, "hand"),
                Brk = Bool(d, "brk"),
                Turn = IntOrNull(d, "turn"),
                Why = Str(d, "why"),
                LeftMs = Get(d, "left") is double l ? (double?)l : null,
                TurnMs = Num(d, "turnMs", 30000),
                WaitLeftMs = Get(d, "waitLeft") is double w ? (double?)w : null,
                Winner = IntOrNull(d, "winner"),
                Version = (long)Num(d, "v"),
            };
            var seats = Arr(Get(d, "seats"));
            if (seats != null)
                foreach (var s in seats)
                {
                    var so = Obj(s);
                    v.Seats.Add(new ServerSeat { Name = Str(so, "name") ?? "", Bot = Bool(so, "bot"), Left = Bool(so, "left") });
                }
            var groups = Arr(Get(d, "groups"));
            if (groups != null)
                for (int i = 0; i < 2 && i < groups.Count; i++) v.Groups[i] = groups[i] as string;
            var balls = Arr(Get(d, "balls"));
            if (balls != null)
                for (int i = 0; i < 16 && i < balls.Count; i++)
                {
                    var p = Arr(balls[i]);
                    if (p != null && p.Count >= 2 && p[0] is double x && p[1] is double y) v.Balls[i] = new Vec2(x, y);
                }
            var last = Obj(Get(d, "last"));
            if (last != null)
            {
                v.Last = new ServerShot
                {
                    Seq = IntOrNull(last, "seq") ?? 0,
                    By = IntOrNull(last, "by") ?? 0,
                    Foul = Str(last, "foul"),
                    Frames = Arr(Get(last, "frames")),
                    Events = Arr(Get(last, "ev")),
                };
                var pots = Arr(Get(last, "pots"));
                if (pots != null) foreach (var p in pots) if (p is double n) v.Last.Pots.Add((int)n);
            }
            return v;
        }
    }

    /// <summary>The player's Saqr account summary (rpc "me").</summary>
    public sealed class SaqrProfile
    {
        public string Name = "";
        public string Code = "";
        public double Chips;
        public int Vip;
        public int Level = 1;
        public double VipPoints;
        public long NextDaily;   // unix ms when the daily gift is ready again, 0 = ready

        public static SaqrProfile Parse(object json)
        {
            var d = Obj(json);
            if (d == null) return null;
            return new SaqrProfile
            {
                Name = Str(d, "name") ?? "",
                Code = Str(d, "code") ?? "",
                Chips = Num(d, "chips"),
                Vip = IntOrNull(d, "vip") ?? 0,
                Level = IntOrNull(d, "level") ?? 1,
                VipPoints = Num(d, "vipPoints"),
                NextDaily = (long)Num(d, "nextDaily"),
            };
        }
    }

    /// <summary>
    /// Converts between the Saqr server table (1000 x 500 units, y pointing down, pockets 0..5 in the same
    /// order as ours) and the PoolVip core table (metres, centred, y up).
    /// </summary>
    public static class SaqrMap
    {
        public const double Width = 1000, Height = 500, Radius = 13;
        public const double FrameInterval = 8.0 / 240.0; // engine.ts snaps every 8 sub-steps of 1/240 s
        public static readonly long[] Stakes = { 1000, 10000, 100000, 1000000, 10000000, 100000000 };

        public static double Scale(PoolConfig c) => c.TableLength / Width;

        public static Vec2 ToCore(PoolConfig c, double x, double y)
        {
            double s = Scale(c);
            return new Vec2((x - Width * 0.5) * s, (Height * 0.5 - y) * s);
        }

        public static Vec2 ToServer(PoolConfig c, Vec2 p)
        {
            double s = Scale(c);
            return new Vec2(p.X / s + Width * 0.5, Height * 0.5 - p.Y / s);
        }

        /// <summary>Server angles are measured with y down, so they are mirrored.</summary>
        public static double AngleToServer(double coreAngle) => -coreAngle;
        public static double AngleToCore(double serverAngle) => -serverAngle;

        /// <summary>Same test as engine.ts canPlaceCue, so the server never refuses a placement we allowed.</summary>
        public static bool CanPlaceCue(PoolConfig c, TableState table, Vec2 corePos)
        {
            Vec2 p = ToServer(c, corePos);
            if (!(p.X >= Radius && p.X <= Width - Radius && p.Y >= Radius && p.Y <= Height - Radius)) return false;
            for (int i = 1; i < TableState.BallCount; i++)
            {
                if (table.Balls[i].Pocketed) continue;
                Vec2 q = ToServer(c, table.Balls[i].Position);
                if ((q - p).Length < 2 * Radius + 1) return false;
            }
            return true;
        }

        public static BallGroup Group(string g) => g == "solid" ? BallGroup.Solids : g == "stripe" ? BallGroup.Stripes : BallGroup.None;

        /// <summary>Builds a match state from the server view (positions, groups, turn, ball in hand).</summary>
        public static MatchState ToMatch(PoolConfig c, ServerView v)
        {
            var m = new MatchState
            {
                Table = new TableState(),
                CurrentPlayer = v.Turn ?? 0,
                IsBreak = v.Brk,
                BallInHand = v.Hand,
                BallInHandBehindHeadString = false,
                Winner = v.Done && v.Winner.HasValue ? v.Winner.Value : -1,
            };
            m.Groups[0] = Group(v.Groups[0]);
            m.Groups[1] = Group(v.Groups[1]);
            for (int i = 0; i < TableState.BallCount; i++)
            {
                ref BallState b = ref m.Table.Balls[i];
                if (v.Balls[i].HasValue)
                {
                    var p = v.Balls[i].Value;
                    b.Position = ToCore(c, p.X, p.Y);
                }
                else
                {
                    b.Pocketed = true;
                    b.PocketIndex = 0;
                }
            }
            return m;
        }

        /// <summary>Turns the server's frames into playback frames, with rolling spin worked out from the motion.</summary>
        public static List<BallFrame[]> ToFrames(PoolConfig c, List<object> raw)
        {
            var result = new List<BallFrame[]>();
            if (raw == null) return result;
            var lastPos = new Vec2[16];
            var seen = new bool[16];
            double R = c.BallRadius;
            double dt = FrameInterval;
            for (int f = 0; f < raw.Count; f++)
            {
                var row = Arr(raw[f]);
                if (row == null || row.Count < 32) continue;
                var frame = new BallFrame[16];
                for (int i = 0; i < 16; i++)
                {
                    double x = row[2 * i] is double a ? a : -100;
                    double y = row[2 * i + 1] is double b ? b : -100;
                    if (x <= -99)
                    {
                        frame[i] = new BallFrame { X = (float)lastPos[i].X, Y = (float)lastPos[i].Y, Pocketed = true };
                        continue;
                    }
                    Vec2 p = ToCore(c, x, y);
                    Vec2 vel = seen[i] ? (p - lastPos[i]) * (1.0 / dt) : default;
                    frame[i] = new BallFrame
                    {
                        X = (float)p.X,
                        Y = (float)p.Y,
                        WX = (float)(-vel.Y / R),
                        WY = (float)(vel.X / R),
                        WZ = 0f,
                    };
                    lastPos[i] = p;
                    seen[i] = true;
                }
                result.Add(frame);
            }
            return result;
        }

        /// <summary>Server events [frame, kind 1 ball-ball | 2 rail | 3 pocket, a, b, speed] as playback events (speed in m/s).</summary>
        public static List<ShotEvent> ToEvents(PoolConfig c, List<object> raw)
        {
            var list = new List<ShotEvent>();
            if (raw == null) return list;
            double s = Scale(c);
            foreach (var r in raw)
            {
                var e = Arr(r);
                if (e == null || e.Count < 5 || !(e[0] is double f) || !(e[1] is double k)) continue;
                var type = k == 1 ? ShotEventType.BallBall : k == 2 ? ShotEventType.BallCushion : ShotEventType.Pocketed;
                list.Add(new ShotEvent
                {
                    Type = type,
                    Time = f * FrameInterval,
                    BallA = e[2] is double a ? (int)a : 0,
                    BallB = e[3] is double b ? (int)b : -1,
                    Speed = type == ShotEventType.Pocketed ? 1.0 : (e[4] is double v ? v * s : 0),
                });
            }
            return list;
        }

        /// <summary>Request body for the "shoot" action.</summary>
        public static Dictionary<string, object> ShootBody(PoolConfig c, long tableId, ShotInput shot, Vec2? cuePlacement)
        {
            var body = new Dictionary<string, object>
            {
                ["action"] = "shoot",
                ["id"] = tableId,
                ["ang"] = AngleToServer(shot.Angle),
                ["power"] = Math.Max(0.03, Math.Min(1.0, shot.Power)),
            };
            if (cuePlacement.HasValue)
            {
                var p = ToServer(c, cuePlacement.Value);
                body["place"] = new Dictionary<string, object> { ["x"] = Math.Round(p.X, 1), ["y"] = Math.Round(p.Y, 1) };
            }
            if (Math.Abs(shot.SpinSide) > 0.01 || Math.Abs(shot.SpinVertical) > 0.01)
                body["spin"] = new Dictionary<string, object> { ["x"] = shot.SpinSide, ["y"] = -shot.SpinVertical }; // server y points down (= draw)
            if (shot.CalledPocket >= 0 && shot.CalledPocket < 6) body["call"] = shot.CalledPocket;
            return body;
        }
    }
}
