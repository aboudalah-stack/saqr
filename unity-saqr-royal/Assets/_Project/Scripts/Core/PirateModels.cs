using System.Collections.Generic;
using static SaqrRoyal.Core.MiniJson;

namespace SaqrRoyal.Core
{
    public enum PiratePhase { Bet, Show, Wait }

    /// <summary>One betting box on the Pirate vs Lady board (same boxes and odds as the Saqr server).</summary>
    public sealed class PirateCell
    {
        public readonly string Id, Label, Odds;
        public readonly int Group; // 0 = who wins, 1 = the two cards of either team, 2 = the winning hand
        public PirateCell(string id, string label, string odds, int group) { Id = id; Label = label; Odds = odds; Group = group; }
    }

    /// <summary>
    /// Pirate vs Lady (القرصان والليدي) as the Saqr server runs it: a round every 30 seconds for everyone,
    /// betting in the first 20 seconds (place_bets), then the server deals two cards to the lady, two to the
    /// pirate and five on the board, picks the winner and pays every bet (settle_round).
    /// </summary>
    public static class Pirate
    {
        public const long RoundMs = 30000, BetMs = 20000, ShowMs = 7000;

        /// <summary>Chip values the player can pick (bets are rounded down to thousands by the server).</summary>
        public static readonly double[] Chips = { 1000, 10000, 50000, 100000, 500000, 1000000, 10000000, 100000000 };

        public static readonly PirateCell[] Cells =
        {
            new PirateCell("lady", "الليدي تربح", "x2", 0),
            new PirateCell("tie", "تعادل", "x19", 0),
            new PirateCell("pirate", "القرصان يربح", "x2", 0),
            new PirateCell("su", "ورقتين نفس الشكل", "x2.3", 1),
            new PirateCell("co", "ورقتين متتاليتين", "x3.3", 1),
            new PirateCell("pr", "زوج", "x8.4", 1),
            new PirateCell("sc", "متتاليتين نفس الشكل", "x12.5", 1),
            new PirateCell("aa", "زوج آص AA", "x100", 1),
            new PirateCell("hc", "ورقة عليا / زوج", "x2.2", 2),
            new PirateCell("tp", "زوجين", "x3", 2),
            new PirateCell("tsf", "ثلاثة / ستريت / فلاش", "x4.5", 2),
            new PirateCell("fh", "فول هاوس", "x20", 2),
            new PirateCell("q", "أربعة / ستريت فلاش", "x246", 2),
        };

        public static long Round(long serverMs) => serverMs / RoundMs;
        public static long InRound(long serverMs) => serverMs % RoundMs;

        public static PiratePhase PhaseAt(long serverMs)
        {
            long t = InRound(serverMs);
            return t < BetMs ? PiratePhase.Bet : t < BetMs + ShowMs ? PiratePhase.Show : PiratePhase.Wait;
        }

        /// <summary>Seconds left in the current phase (for the countdown).</summary>
        public static int SecondsLeft(long serverMs)
        {
            long t = InRound(serverMs);
            long end = t < BetMs ? BetMs : t < BetMs + ShowMs ? BetMs + ShowMs : RoundMs;
            return (int)((end - t + 999) / 1000);
        }

        public static readonly string[] Categories =
            { "ورقة عليا", "زوج", "زوجين", "ثلاثة", "ستريت", "فلاش", "فول هاوس", "أربعة", "ستريت فلاش" };

        public static string CategoryText(int c) => c >= 0 && c < Categories.Length ? Categories[c] : "";

        public static string WinnerText(string w) => w == "lady" ? "الليدي ربحت" : w == "pirate" ? "القرصان ربح" : "تعادل";

        /// <summary>Bets as the JSON object place_bets wants: whole thousands only.</summary>
        public static Dictionary<string, object> BetsJson(Dictionary<string, double> bets)
        {
            var d = new Dictionary<string, object>();
            foreach (var kv in bets)
            {
                double v = System.Math.Floor(kv.Value / 1000) * 1000;
                if (v > 0) d[kv.Key] = v;
            }
            return d;
        }

        public static Dictionary<string, double> BetsFrom(object json)
        {
            var r = new Dictionary<string, double>();
            var d = Obj(json);
            if (d == null) return r;
            foreach (var kv in d) if (kv.Value is double v && v > 0) r[kv.Key] = v;
            return r;
        }
    }

    /// <summary>A finished round (rpc settle_round).</summary>
    public sealed class PirateResult
    {
        public long Round;
        public List<Card> Lady = new List<Card>(), PirateCards = new List<Card>(), Board = new List<Card>();
        public string Win = "";
        public int LadyCat = -1, PirateCat = -1;
        public readonly List<string> Hits = new List<string>();
        public double Staked, Payout, Chips = -1;
        public Dictionary<string, double> Bets = new Dictionary<string, double>();
        public List<BigWin> BigWins = new List<BigWin>();

        public static PirateResult Parse(object json)
        {
            var d = Obj(json);
            if (d == null) return null;
            var r = new PirateResult
            {
                Round = (long)Num(d, "id"), Win = Str(d, "win") ?? "",
                Lady = Card.ListFrom(Get(d, "lady")), PirateCards = Card.ListFrom(Get(d, "pirate")), Board = Card.ListFrom(Get(d, "board")),
                LadyCat = IntOrNull(d, "lCat") ?? -1, PirateCat = IntOrNull(d, "pCat") ?? -1,
                Staked = Num(d, "staked"), Payout = Num(d, "payout"), Bets = Pirate.BetsFrom(Get(d, "bets")),
            };
            if (Get(d, "chips") is double c) r.Chips = c;
            r.BigWins = BigWin.ParseList(Get(d, "bigWins"));
            var h = Arr(Get(d, "hits"));
            if (h != null) foreach (var x in h) if (x is string s) r.Hits.Add(s);
            return r;
        }
    }

    /// <summary>Today's history (rpc pirate_stats): the road of winners and the counts.</summary>
    public sealed class PirateStats
    {
        public readonly List<string> Road = new List<string>();
        public int Lady, PirateWins, Tie, AA, SuitedConn, FullHouse, Quads;

        public static PirateStats Parse(object json)
        {
            var d = Obj(json);
            if (d == null) return null;
            var s = new PirateStats
            {
                Lady = IntOrNull(d, "lady") ?? 0, PirateWins = IntOrNull(d, "pirate") ?? 0, Tie = IntOrNull(d, "tie") ?? 0,
                AA = IntOrNull(d, "aa") ?? 0, SuitedConn = IntOrNull(d, "sc") ?? 0, FullHouse = IntOrNull(d, "fh") ?? 0, Quads = IntOrNull(d, "q") ?? 0,
            };
            var r = Arr(Get(d, "road"));
            if (r != null)
                foreach (var o in r)
                {
                    var x = Obj(o);
                    var w = Str(x, "w");
                    if (w != null) s.Road.Add(w);
                }
            return s;
        }
    }
}
