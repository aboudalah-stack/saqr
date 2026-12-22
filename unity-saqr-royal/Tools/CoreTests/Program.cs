using System;
using System.Collections.Generic;
using SaqrRoyal.Core;

// Small self-contained test runner (no NuGet packages needed): dotnet run --project Tools/CoreTests
public static class Program
{
    private static int _failed;
    private static int _passed;

    public static int Main()
    {
        Run("Cards: numbers 0..51 map to rank and suit", CardIds);
        Run("Coins: short amounts like the Saqr app", CoinsShort);
        Run("JSON: whole numbers are sent without exponent", JsonNumbers);
        Run("Poker: table state parses", PokerParse);
        Run("Poker: room list parses", RoomsParse);
        Run("Pirate: round clock and phases", PirateClock);
        Run("Pirate: bets are sent in whole thousands", PirateBets);
        Run("Pirate: round result parses", PirateResultParse);
        Run("Pirate: cells match the server keys", PirateCells);
        Run("Hand names: from high card to straight flush", HandNames);
        Run("Table: player card, emotes and big wins parse", TableParse);

        Console.WriteLine($"\n{_passed} passed, {_failed} failed");
        return _failed == 0 ? 0 : 1;
    }

    private static void Run(string name, Action test)
    {
        try { test(); _passed++; Console.WriteLine("PASS  " + name); }
        catch (Exception e) { _failed++; Console.WriteLine("FAIL  " + name + "\n      " + e.Message); }
    }

    private static void Eq<T>(T expected, T actual, string what)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual)) throw new Exception($"{what}: expected {expected}, got {actual}");
    }

    private static void True(bool ok, string what) { if (!ok) throw new Exception(what); }

    private static void CardIds()
    {
        var a = Card.FromId(0);
        Eq(2, a.Rank, "rank of 0"); Eq(0, a.Suit, "suit of 0");
        var b = Card.FromId(51);
        Eq(14, b.Rank, "rank of 51"); Eq(3, b.Suit, "suit of 51"); Eq("A", b.RankText, "text of 51");
        var c = Card.FromId(49);
        True(c.Red, "49 is a red ace");
        for (int i = 0; i < 52; i++) Eq(i, Card.FromId(i).Id, "id round trip");
    }

    private static void CoinsShort()
    {
        Eq("0", Coins.Short(0), "0");
        Eq("999", Coins.Short(999), "999");
        Eq("1500", Coins.Short(1500), "1500");
        Eq("14.05M", Coins.Short(14056000), "14.05M");
        Eq("653.45K", Coins.Short(653450), "653.45K");
        Eq("3.4M", Coins.Short(3400000), "3.4M");
        Eq("25.3M", Coins.Short(25300000), "25.3M");
        Eq("2B", Coins.Short(2000000000), "2B");
    }

    private static void JsonNumbers()
    {
        var s = MiniJson.Serialize(new Dictionary<string, object> { ["p_buyin"] = 50000000000000000.0, ["x"] = 1.5 });
        True(s.Contains("50000000000000000") && !s.Contains("E+"), "big whole number: " + s);
        True(s.Contains("1.5"), "fraction kept: " + s);
    }

    private const string PokerJson = @"{""code"":""T1"",""name"":""Royal"",""sb"":500,""bb"":1000,""seats"":9,""hand"":12,
        ""state"":""flop"",""board"":[48,44,0],""dealer"":2,""turn"":4,""curBet"":2000,""minRaise"":1000,""pot"":7500,
        ""left"":9000,""turnMs"":15000,""minBuy"":20000,""maxBuy"":200000,""me"":4,""chips"":123456,
        ""players"":[{""seat"":2,""name"":""Sami"",""stack"":50000,""bet"":2000,""inHand"":true,""bot"":true},
                     {""seat"":4,""name"":""Ayman"",""stack"":30000,""bet"":500,""inHand"":true,""me"":true,""hole"":[51,50]}],
        ""result"":{""hand"":11,""pot"":4000,""winners"":[{""seat"":2,""name"":""Sami"",""amount"":4000,""hand"":""Pair""}]}}";

    private static void PokerParse()
    {
        var s = PokerState.Parse(MiniJson.Parse(PokerJson));
        True(s != null, "parsed");
        Eq("flop", s.State, "state"); True(s.Live, "live");
        Eq(3, s.Board.Count, "board"); Eq(14, s.Board[0].Rank, "first board card");
        Eq(4, s.Me, "me"); True(s.MyTurn, "my turn");
        Eq(1500.0, s.ToCall, "to call");
        Eq(2, s.MySeat.Hole.Count, "my cards");
        Eq(123456.0, s.Chips, "chips");
        Eq(9000L, s.LeftMs, "left");
        Eq(1, s.Result.Winners.Count, "winners"); Eq(2, s.Result.Winners[0].Seat, "winner seat");
        var w = PokerState.Parse(MiniJson.Parse(@"{""state"":""waiting"",""left"":null}"));
        Eq(-1L, w.LeftMs, "no timer"); Eq(-1, w.Me, "watching"); True(!w.MyTurn, "not my turn");
    }

    private static void RoomsParse()
    {
        var list = PokerRoom.ParseList(MiniJson.Parse(@"[{""code"":""A1"",""name"":""Beirut"",""tier"":""mid"",""sb"":5000,""bb"":10000,""seats"":9,""minBuy"":200000,""maxBuy"":2000000,""players"":3,""names"":[""x""]}]"));
        Eq(1, list.Count, "rooms"); Eq("mid", list[0].Tier, "tier"); Eq(10000.0, list[0].Bb, "bb"); Eq(3, list[0].Players, "players");
    }

    private static void PirateClock()
    {
        long r = 1000;
        long start = r * Pirate.RoundMs;
        Eq(r, Pirate.Round(start + 5), "round");
        Eq(PiratePhase.Bet, Pirate.PhaseAt(start), "bet at start");
        Eq(PiratePhase.Bet, Pirate.PhaseAt(start + 19999), "bet at 19.999s");
        Eq(PiratePhase.Show, Pirate.PhaseAt(start + 20000), "show at 20s");
        Eq(PiratePhase.Wait, Pirate.PhaseAt(start + 27000), "wait at 27s");
        Eq(20, Pirate.SecondsLeft(start), "20 seconds to bet");
        Eq(1, Pirate.SecondsLeft(start + 19500), "last second");
    }

    private static void PirateBets()
    {
        var j = Pirate.BetsJson(new Dictionary<string, double> { ["lady"] = 12345, ["tie"] = 500 });
        Eq(12000.0, (double)j["lady"], "floored");
        True(!j.ContainsKey("tie"), "under 1000 dropped");
    }

    private static void PirateResultParse()
    {
        var r = PirateResult.Parse(MiniJson.Parse(@"{""id"":77,""lady"":[0,1],""pirate"":[50,51],""board"":[4,8,12,16,20],""win"":""pirate"",""lCat"":0,""pCat"":1,""hits"":[""pirate"",""pr""],""staked"":10000,""payout"":20000,""chips"":99000,""bets"":{""pirate"":10000}}"));
        Eq(77L, r.Round, "round"); Eq("pirate", r.Win, "winner");
        Eq(2, r.PirateCards.Count, "pirate cards"); Eq(5, r.Board.Count, "board");
        True(r.Hits.Contains("pr"), "hits"); Eq(20000.0, r.Payout, "payout"); Eq(99000.0, r.Chips, "chips");
        Eq(10000.0, r.Bets["pirate"], "bets");
        Eq("زوج", Pirate.CategoryText(1), "category");
    }

    private static void PirateCells()
    {
        var keys = new HashSet<string> { "lady", "tie", "pirate", "hc", "tp", "tsf", "fh", "q", "su", "co", "pr", "sc", "aa" };
        Eq(keys.Count, Pirate.Cells.Length, "cell count");
        foreach (var c in Pirate.Cells) True(keys.Contains(c.Id), "unknown key " + c.Id);
    }

    private static List<Card> H(params int[] ids) { var l = new List<Card>(); foreach (var i in ids) l.Add(Card.FromId(i)); return l; }
    private static int Id(int rank, int suit) => (rank - 2) * 4 + suit;

    private static void HandNames()
    {
        Eq(0, PokerHand.Category(H(Id(2, 0), Id(5, 1), Id(9, 2), Id(11, 3), Id(13, 0))), "high card");
        Eq(1, PokerHand.Category(H(Id(9, 0), Id(9, 1))), "pair from hole cards");
        Eq(2, PokerHand.Category(H(Id(9, 0), Id(9, 1), Id(4, 2), Id(4, 3), Id(13, 0))), "two pair");
        Eq(3, PokerHand.Category(H(Id(7, 0), Id(7, 1), Id(7, 2), Id(2, 3), Id(13, 0))), "three of a kind");
        Eq(4, PokerHand.Category(H(Id(14, 0), Id(2, 1), Id(3, 2), Id(4, 3), Id(5, 0))), "wheel straight");
        Eq(4, PokerHand.Category(H(Id(10, 0), Id(11, 1), Id(12, 2), Id(13, 3), Id(14, 0), Id(2, 2), Id(2, 3))), "broadway with a pair");
        Eq(5, PokerHand.Category(H(Id(2, 1), Id(6, 1), Id(9, 1), Id(11, 1), Id(13, 1), Id(13, 0))), "flush");
        Eq(6, PokerHand.Category(H(Id(8, 0), Id(8, 1), Id(8, 2), Id(3, 0), Id(3, 1))), "full house");
        Eq(7, PokerHand.Category(H(Id(12, 0), Id(12, 1), Id(12, 2), Id(12, 3), Id(3, 1))), "four of a kind");
        Eq(8, PokerHand.Category(H(Id(5, 2), Id(6, 2), Id(7, 2), Id(8, 2), Id(9, 2), Id(14, 0))), "straight flush");
        Eq(-1, PokerHand.Category(new List<Card>()), "no cards");
    }

    private static void TableParse()
    {
        var c = PlayerCard.Parse(MiniJson.Parse(@"{""id"":""abc"",""name"":""Ayman"",""chips"":5000000,""level"":12,""vip"":3,""wins"":40,""rank"":7,""me"":true}"));
        Eq("Ayman", c.Name, "name"); Eq(12, c.Level, "level"); Eq(7L, c.Rank, "rank"); True(c.Me, "me");
        var fx = new List<TableFx>();
        long last = TableFx.ParseSince(MiniJson.Parse(@"{""last"":42,""fx"":[{""id"":41,""from"":3,""to"":null,""kind"":""emote"",""item"":""e13""}]}"), fx, 10);
        Eq(42L, last, "last id"); Eq(1, fx.Count, "fx count"); Eq(13, fx[0].EmoteIndex, "emote"); Eq(3, fx[0].From, "from seat");
        var r = PirateResult.Parse(MiniJson.Parse(@"{""id"":5,""win"":""tie"",""bigWins"":[{""id"":""u1"",""name"":""Sami"",""payout"":19000000,""staked"":1000000}]}"));
        Eq(1, r.BigWins.Count, "big wins"); Eq("Sami", r.BigWins[0].Name, "big winner"); Eq(19000000.0, r.BigWins[0].Payout, "payout");
    }
}
