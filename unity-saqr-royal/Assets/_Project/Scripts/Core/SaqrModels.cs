using System.Collections.Generic;
using static SaqrRoyal.Core.MiniJson;

namespace SaqrRoyal.Core
{
    /// <summary>The player's Saqr account summary (rpc "me").</summary>
    public sealed class SaqrProfile
    {
        public string Name = "", Code = "";
        public double Chips;
        public int Vip, Level = 1;
        public double VipPoints;
        public long NextDaily; // unix ms, 0 = ready

        public static SaqrProfile Parse(object json)
        {
            var d = Obj(json);
            if (d == null) return null;
            return new SaqrProfile
            {
                Name = Str(d, "name") ?? "", Code = Str(d, "code") ?? "",
                Chips = Num(d, "chips"), Vip = IntOrNull(d, "vip") ?? 0, Level = IntOrNull(d, "level") ?? 1,
                VipPoints = Num(d, "vipPoints"), NextDaily = (long)Num(d, "nextDaily"),
            };
        }

        public string DisplayName => string.IsNullOrEmpty(Name) ? "لاعب " + (Code.Length >= 4 ? Code.Substring(0, 4) : Code) : Name;
    }

    /// <summary>Result of the daily gift (claim_daily) or a wheel spin (spin_wheel).</summary>
    public sealed class SaqrReward
    {
        public double Amount, Chips, Mult = 1;
        public int SpinsLeft = -1;
        public long NextDaily;

        public static SaqrReward Parse(object json)
        {
            var d = Obj(json);
            if (d == null) return null;
            return new SaqrReward
            {
                Amount = Num(d, "amount", Num(d, "prize")), Chips = Num(d, "chips"), Mult = Num(d, "mult", 1),
                SpinsLeft = IntOrNull(d, "left") ?? -1, NextDaily = (long)Num(d, "nextDaily"),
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

    /// <summary>Hall of fame (rpc leaderboard_kind, kind "wealth" or "level").</summary>
    public sealed class SaqrLeaderboard
    {
        public readonly List<LeaderRow> Top = new List<LeaderRow>();
        public long MyRank;
        public double MyValue;

        public static SaqrLeaderboard Parse(object json)
        {
            var d = Obj(json);
            if (d == null) return null;
            var b = new SaqrLeaderboard();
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
}
