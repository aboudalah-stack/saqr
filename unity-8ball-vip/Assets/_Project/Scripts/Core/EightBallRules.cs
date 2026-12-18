using System;
using System.Collections.Generic;

namespace PoolVip.Core
{
    public enum FoulType
    {
        None,
        Scratch,            // cue ball pocketed
        NoBallHit,          // cue ball touched nothing
        WrongBallFirst,     // first contact was not a legal target
        NoRail,             // nothing pocketed and no ball reached a cushion after contact
        TimeOut,            // turn timer expired
        IllegalPlacement    // ball in hand placed on another ball / off the cloth
    }

    public enum ShotOutcome { Continue, TurnOver, Foul, Win, Loss }

    /// <summary>Everything the UI needs to know after a shot was judged.</summary>
    public sealed class RuleResult
    {
        public ShotOutcome Outcome;
        public FoulType Foul;
        public int Shooter;
        public int NextPlayer;
        public int Winner = -1;
        public bool GroupsAssigned;
        public bool BallInHand;
        public bool EightRespotted;
        public string Message = "";
    }

    /// <summary>
    /// Match state and rules for 8-ball, following the WPA rules as used by popular mobile games:
    ///  * Table is open after the break; the first legally pocketed group decides the groups.
    ///  * The first ball the cue ball touches must belong to the shooter's group (any non-8 on an open table,
    ///    the 8 once the group is cleared).
    ///  * After contact a ball must be pocketed or any ball must reach a cushion.
    ///  * Any foul gives the opponent ball in hand anywhere on the table.
    ///  * The 8 must be called and pocketed after the group is cleared. Pocketing it early, in the wrong
    ///    pocket or together with a foul loses the frame. An 8 pocketed on the break is re-spotted.
    /// </summary>
    [Serializable]
    public sealed class MatchState
    {
        public TableState Table;
        public int CurrentPlayer;
        public BallGroup[] Groups = { BallGroup.None, BallGroup.None };
        public bool IsBreak = true;
        public bool BallInHand = true;          // breaker places the cue ball behind the head string
        public bool BallInHandBehindHeadString = true;
        public int Winner = -1;
        public int ShotNumber;
        public int RackSeed;

        public bool IsOpenTable => Groups[0] == BallGroup.None;
        public bool IsOver => Winner >= 0;

        public static MatchState NewMatch(PoolPhysics physics, int seed, int breaker = 0)
        {
            return new MatchState
            {
                Table = RackBuilder.NewRack(physics, seed),
                CurrentPlayer = breaker,
                RackSeed = seed
            };
        }

        public MatchState Clone()
        {
            var c = (MatchState)MemberwiseClone();
            c.Table = Table.Clone();
            c.Groups = (BallGroup[])Groups.Clone();
            return c;
        }

        /// <summary>True when the given player has cleared their group and must play the 8.</summary>
        public bool IsOnEight(int player)
        {
            var g = Groups[player];
            return g != BallGroup.None && Table.CountOnTable(g) == 0;
        }

        /// <summary>Balls the current player may legally hit first.</summary>
        public bool IsLegalFirstContact(int player, int ball)
        {
            if (ball <= 0) return false;
            if (IsOnEight(player)) return ball == 8;
            if (ball == 8) return false;
            if (IsOpenTable) return true;
            return BallState.GroupOf(ball) == Groups[player];
        }

        /// <summary>True when the shot must nominate a pocket for the 8.</summary>
        public bool RequiresCalledPocket => !IsBreak && IsOnEight(CurrentPlayer);
    }

    public static class EightBallRules
    {
        /// <summary>Judges a finished shot and advances the match state.</summary>
        public static RuleResult Apply(PoolPhysics physics, MatchState match, ShotRecord shot)
        {
            int shooter = match.CurrentPlayer;
            int opponent = 1 - shooter;
            var result = new RuleResult { Shooter = shooter };
            bool wasBreak = match.IsBreak;
            bool wasOnEight = match.IsOnEight(shooter);
            BallGroup groupBefore = match.Groups[shooter];

            match.Table = shot.Final.Clone();
            match.ShotNumber++;
            match.IsBreak = false;

            List<int> potted = shot.PocketedBalls;
            bool scratch = potted.Contains(0);
            bool eightPotted = potted.Contains(8);
            int firstHit = shot.FirstBallHit;

            // ---------- Fouls ----------
            FoulType foul = FoulType.None;
            if (scratch) foul = FoulType.Scratch;
            else if (firstHit < 0) foul = FoulType.NoBallHit;
            else if (!wasBreak && !IsLegalFirstForShot(match, shooter, groupBefore, wasOnEight, firstHit)) foul = FoulType.WrongBallFirst;
            else if (!wasBreak && CountObjectPotted(potted) == 0 && !shot.CushionAfterFirstContact) foul = FoulType.NoRail;

            // ---------- The eight ball ----------
            if (eightPotted)
            {
                if (wasBreak)
                {
                    RackBuilder.SpotBall(physics, match.Table, 8);
                    result.EightRespotted = true;
                }
                else
                {
                    bool calledOk = shot.Input.CalledPocket < 0 || shot.Input.CalledPocket == shot.PocketOf(8);
                    if (wasOnEight && foul == FoulType.None && calledOk)
                        return Finish(match, result, shooter, ShotOutcome.Win, "Eight ball pocketed. You win!");

                    string why = !wasOnEight ? "8 ball pocketed too early" :
                                 !calledOk ? "8 ball went into the wrong pocket" : "Foul on the 8 ball";
                    result.Foul = foul;
                    return Finish(match, result, opponent, ShotOutcome.Loss, why);
                }
            }

            // ---------- Group assignment on an open table ----------
            if (match.IsOpenTable && !wasBreak && foul == FoulType.None)
            {
                foreach (int b in potted)
                {
                    var g = BallState.GroupOf(b);
                    if (g == BallGroup.None) continue;
                    match.Groups[shooter] = g;
                    match.Groups[opponent] = g == BallGroup.Solids ? BallGroup.Stripes : BallGroup.Solids;
                    result.GroupsAssigned = true;
                    break;
                }
            }

            // ---------- Scratch: cue ball comes back for ball in hand ----------
            if (scratch)
            {
                match.Table.Balls[0].Pocketed = false;
                match.Table.Balls[0].PocketIndex = -1;
                match.Table.Balls[0].Position = physics.Geometry.HeadSpot;
            }

            if (foul != FoulType.None)
            {
                result.Foul = foul;
                result.BallInHand = true;
                match.BallInHand = true;
                match.BallInHandBehindHeadString = false;
                match.CurrentPlayer = opponent;
                result.Outcome = ShotOutcome.Foul;
                result.NextPlayer = opponent;
                result.Message = FoulMessage(foul);
                return result;
            }

            match.BallInHand = false;

            // ---------- Did the shooter earn another shot? ----------
            bool keepsTable;
            if (wasBreak)
            {
                keepsTable = CountObjectPotted(potted) > 0;
            }
            else
            {
                BallGroup own = match.Groups[shooter];
                keepsTable = false;
                foreach (int b in potted)
                {
                    if (b == 0 || b == 8) continue;
                    if (own == BallGroup.None || BallState.GroupOf(b) == own) { keepsTable = true; break; }
                }
            }

            if (keepsTable)
            {
                result.Outcome = ShotOutcome.Continue;
                result.NextPlayer = shooter;
                result.Message = result.GroupsAssigned
                    ? (match.Groups[shooter] == BallGroup.Solids ? "You are solids" : "You are stripes")
                    : "Nice shot!";
            }
            else
            {
                match.CurrentPlayer = opponent;
                result.Outcome = ShotOutcome.TurnOver;
                result.NextPlayer = opponent;
                result.Message = "Turn over";
            }
            return result;
        }

        /// <summary>Called when the turn timer runs out: foul, opponent gets ball in hand.</summary>
        public static RuleResult TimeOut(MatchState match)
        {
            int opponent = 1 - match.CurrentPlayer;
            var r = new RuleResult
            {
                Shooter = match.CurrentPlayer,
                Outcome = ShotOutcome.Foul,
                Foul = FoulType.TimeOut,
                BallInHand = true,
                NextPlayer = opponent,
                Message = FoulMessage(FoulType.TimeOut)
            };
            match.IsBreak = false;
            match.BallInHand = true;
            match.BallInHandBehindHeadString = false;
            match.CurrentPlayer = opponent;
            return r;
        }

        /// <summary>A player leaving or conceding loses the frame.</summary>
        public static RuleResult Concede(MatchState match, int player)
        {
            var r = new RuleResult { Shooter = player };
            return Finish(match, r, 1 - player, ShotOutcome.Loss, "Opponent left the game");
        }

        private static bool IsLegalFirstForShot(MatchState match, int shooter, BallGroup groupBefore, bool wasOnEight, int ball)
        {
            if (wasOnEight) return ball == 8;
            if (ball == 8) return false;
            if (groupBefore == BallGroup.None) return true;
            return BallState.GroupOf(ball) == groupBefore;
        }

        private static int CountObjectPotted(List<int> potted)
        {
            int n = 0;
            foreach (int b in potted) if (b != 0) n++;
            return n;
        }

        private static RuleResult Finish(MatchState match, RuleResult r, int winner, ShotOutcome outcome, string message)
        {
            match.Winner = winner;
            r.Winner = winner;
            r.Outcome = outcome;
            r.NextPlayer = winner;
            r.Message = message;
            return r;
        }

        public static string FoulMessage(FoulType foul)
        {
            switch (foul)
            {
                case FoulType.Scratch: return "Foul: cue ball pocketed";
                case FoulType.NoBallHit: return "Foul: no ball hit";
                case FoulType.WrongBallFirst: return "Foul: wrong ball hit first";
                case FoulType.NoRail: return "Foul: no ball hit a cushion";
                case FoulType.TimeOut: return "Foul: time ran out";
                case FoulType.IllegalPlacement: return "Foul: illegal cue ball placement";
                default: return "";
            }
        }
    }
}
