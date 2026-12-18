using System;
using System.Collections.Generic;
using static PoolVip.Core.Online.MiniJson;

namespace PoolVip.Core.Online
{
    /// <summary>Saqr VIP levels (vip_levels table): points needed, one-time reward, daily wheel multiplier.</summary>
    public static class SaqrVip
    {
        public static readonly long[] Need = { 0, 1000, 5000, 15000, 40000, 80000, 150000, 250000, 400000, 650000, 1000000, 3000000, 10000000, 30000000, 100000000, 300000000 };
        public static readonly double[] WheelMult = { 1.0, 1.2, 1.4, 1.6, 1.8, 2.0, 2.2, 2.4, 2.6, 2.8, 3.0, 3.2, 3.4, 3.6, 3.8, 4.0 };
        public static int Max => Need.Length - 1;

        /// <summary>Progress 0..1 from this level to the next (1 at the top level).</summary>
        public static double Progress(int vip, double points)
        {
            if (vip >= Max) return 1;
            vip = Math.Max(0, vip);
            double a = Need[vip], b = Need[vip + 1];
            return Math.Max(0, Math.Min(1, (points - a) / (b - a)));
        }
    }

    /// <summary>A player's card (rpc player_card).</summary>
    public sealed class SaqrCard
    {
        public string Name = "", Code = "";
        public double Chips, Best, Peak;
        public int Level = 1, Vip, Likes, Friends;
        public long Rounds, Wins, Rank, LevelRank;

        public static SaqrCard Parse(object json)
        {
            var d = Obj(json);
            if (d == null) return null;
            return new SaqrCard
            {
                Name = Str(d, "name") ?? "", Code = Str(d, "code") ?? "",
                Chips = Num(d, "chips"), Best = Num(d, "best"), Peak = Num(d, "peak"),
                Level = IntOrNull(d, "level") ?? 1, Vip = IntOrNull(d, "vip") ?? 0, Likes = IntOrNull(d, "likes") ?? 0,
                Friends = IntOrNull(d, "friends") ?? 0,
                Rounds = (long)Num(d, "rounds"), Wins = (long)Num(d, "wins"),
                Rank = (long)Num(d, "rank"), LevelRank = (long)Num(d, "levelRank"),
            };
        }
    }

    public sealed class LeaderRow
    {
        public long Rank;
        public string Name = "";
        public int Vip;
        public double Value;
        public bool Me;
    }

    /// <summary>Hall of fame (rpc leaderboard_kind): kind is "wealth" or "level".</summary>
    public sealed class SaqrLeaderboard
    {
        public string Kind = "wealth";
        public readonly List<LeaderRow> Top = new List<LeaderRow>();
        public long MyRank;
        public double MyValue;
        public long Total;

        public static SaqrLeaderboard Parse(object json)
        {
            var d = Obj(json);
            if (d == null) return null;
            var b = new SaqrLeaderboard { Kind = Str(d, "kind") ?? "wealth", Total = (long)Num(d, "total") };
            var top = Arr(Get(d, "top"));
            if (top != null)
                foreach (var r in top)
                {
                    var o = Obj(r);
                    if (o == null) continue;
                    b.Top.Add(new LeaderRow { Rank = (long)Num(o, "rank"), Name = Str(o, "name") ?? "", Vip = IntOrNull(o, "vip") ?? 0, Value = Num(o, "val"), Me = Bool(o, "me") });
                }
            var me = Obj(Get(d, "me"));
            if (me != null) { b.MyRank = (long)Num(me, "rank"); b.MyValue = Num(me, "val"); }
            return b;
        }
    }

    /// <summary>Result of the daily gift (claim_daily) or a wheel spin (spin_wheel).</summary>
    public sealed class SaqrReward
    {
        public double Amount;      // coins won
        public double Chips;       // balance after
        public int Segment = -1;   // wheel segment 0..9
        public int SpinsLeft = -1;
        public double Mult = 1;
        public long NextDaily;     // unix ms, 0 = ready now

        public static SaqrReward Parse(object json)
        {
            var d = Obj(json);
            if (d == null) return null;
            return new SaqrReward
            {
                Amount = Num(d, "amount", Num(d, "prize")),
                Chips = Num(d, "chips"),
                Segment = IntOrNull(d, "seg") ?? -1,
                SpinsLeft = IntOrNull(d, "left") ?? -1,
                Mult = Num(d, "mult", 1),
                NextDaily = (long)Num(d, "nextDaily"),
            };
        }
    }

    /// <summary>The Saqr daily wheel (wheel_segments): base prizes before the VIP multiplier. Segment 1 gives table kicks, not coins.</summary>
    public static class SaqrWheel
    {
        public static readonly long[] Prizes = { 500000000, 0, 1000000000, 2000000000, 5000000000, 10000000000, 20000000000, 30000000000, 50000000000, 100000000000 };
        public const int SpinsPerDay = 3;
    }
}
