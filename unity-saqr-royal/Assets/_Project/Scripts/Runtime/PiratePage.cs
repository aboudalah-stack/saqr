using System.Collections.Generic;
using SaqrRoyal.Core;
using UnityEngine;
using UnityEngine.UI;

namespace SaqrRoyal.Game
{
    /// <summary>
    /// Pirate vs Lady: one shared round every 30 seconds by the Saqr server clock. 20 seconds to bet, then the
    /// server deals two cards to each side and five on the board (settle_round) and pays the winning cells.
    /// </summary>
    public sealed class PiratePage : Page
    {
        private sealed class CellView
        {
            public PirateCell Cell;
            public Image Glow, Bg;
            public Text Bet, Total;
            public RectTransform BetBox, Win;
        }

        private sealed class SeatView
        {
            public RectTransform Root;
            public Image Pic;
            public Text Letter, Chips;
            public string Avatar;
        }

        private long _round = -1;
        private Dictionary<string, double> _bets = new Dictionary<string, double>();
        private Dictionary<string, double> _buf = new Dictionary<string, double>();
        private Dictionary<string, double> _lastBets = new Dictionary<string, double>();
        private Dictionary<string, double> _totals = new Dictionary<string, double>();
        private bool _inflight, _liveBusy;
        private float _nextLive;
        private PirateResult _res;
        private long _resRound = -1;
        private bool _settling;
        private int _settleTries;
        private float _nextSettle, _revealAt;
        private int _revealStep = -1;
        private int _lastSecond = -1;
        private double _chip = 10000;
        private PirateStats _stats;

        private readonly CardView[] _lady = new CardView[2], _pirate = new CardView[2], _board = new CardView[5];
        private Text _phase, _ladyCat, _pirateCat, _banner, _timer, _online;
        private RectTransform _bannerBox, _road, _fxLayer, _balance, _boardModal, _boardGrid, _bigBox, _timerBox;
        private Text _bigText, _boardCounts, _nextText, _bigWinAmount, _bigWinLetter;
        private RectTransform _nextBox, _vs, _bigWin;
        private Image _bigWinPic;
        private readonly Dictionary<string, RectTransform> _cellRects = new Dictionary<string, RectTransform>();
        private readonly List<CellView> _cells = new List<CellView>();
        private readonly List<RectTransform> _chipButtons = new List<RectTransform>();
        private readonly List<SeatView> _seats = new List<SeatView>();
        private Button _repeat;

        private static readonly Color Brown = new Color(0.45f, 0.27f, 0.10f);
        private static readonly Color BrownFaint = new Color(0.45f, 0.27f, 0.10f, 0.45f);
        private const float ChipStep = 106f;

        public override void Build(RectTransform root)
        {
            // ship deck behind everything
            var deck = Ui.Image(root, new Color(0.35f, 0.22f, 0.10f), null, false, "Deck");
            deck.transform.SetAsFirstSibling();
            Ui.UseArt(deck, "pirate_table");

            // top: results plank, Lady and Pirate banners, their cards and the five board cards
            var plank = Art(root, "pr_plank", new Vector2(0.5f, 0.5f), new Vector2(0, 500), new Vector2(640, 76), new Color(0.35f, 0.2f, 0.08f));
            _road = Ui.Box("Road", plank, new Vector2(0.5f, 0.5f), new Vector2(0, -2), new Vector2(580, 46));
            Ui.Tap(plank, OpenBoard);
            Banner(root, "pr_lady", -570, Theme.LadyColor, Theme.LadyName);
            Banner(root, "pr_pirate", 570, Theme.PirateColor, Theme.PirateSide);
            Side(root, -330, _lady, out _ladyCat);
            Side(root, 330, _pirate, out _pirateCat);
            for (int i = 0; i < 5; i++) _board[i] = CardView.Create(root, new Vector2(0.5f, 0.5f), new Vector2(-200 + i * 100, 395), 80);
            var ph = Ui.Box("Phase", root, new Vector2(0.5f, 0.5f), new Vector2(0, 410), new Vector2(620, 70));
            _phase = Ui.Label(ph, "", 44, Color.white, TextAnchor.MiddleCenter, true);
            _timerBox = Art(root, "pr_timer", new Vector2(0.5f, 0.5f), new Vector2(0, 330), new Vector2(84, 84), Ui.Gold);
            _timer = Ui.Label(Ui.Box("T", _timerBox, new Vector2(0.5f, 0.5f), new Vector2(0, -4), new Vector2(70, 60)), "", 34, Brown, TextAnchor.MiddleCenter, true);
            _timer.GetComponent<Shadow>().enabled = false;

            // upper board: who wins
            Art(root, "pr_board_top", new Vector2(0.5f, 0.5f), new Vector2(0, 190), new Vector2(1340, 230), new Color(0.85f, 0.72f, 0.5f));
            var c = Pirate.Cells;
            AddCell(root, c[0], new Vector2(-430, 190), new Vector2(410, 150), 50);
            AddCell(root, c[1], new Vector2(0, 190), new Vector2(410, 150), 50);
            AddCell(root, c[2], new Vector2(430, 190), new Vector2(410, 150), 50);

            // lower board: hand cards (left) and winning hand (right), title in the first top spot
            Art(root, "pr_board_bottom", new Vector2(0.5f, 0.5f), new Vector2(0, -140), new Vector2(1340, 390), new Color(0.85f, 0.72f, 0.5f));
            var line = Ui.Image(Ui.Box("Divider", root, new Vector2(0.5f, 0.5f), new Vector2(0, -140), new Vector2(3, 330)), BrownFaint);
            BlockTitle(root, "أوراق اليد\nفي أي فريق", new Vector2(-546, -60));
            BlockTitle(root, "شكل الورق\nللفوز", new Vector2(102, -60));
            Vector2 cs = new Vector2(204, 150);
            AddCell(root, c[3], new Vector2(-324, -60), cs, 30);
            AddCell(root, c[4], new Vector2(-102, -60), cs, 30);
            AddCell(root, c[5], new Vector2(-546, -225), cs, 30);
            AddCell(root, c[6], new Vector2(-324, -225), cs, 30);
            AddCell(root, c[7], new Vector2(-102, -225), cs, 30);
            AddCell(root, c[8], new Vector2(324, -60), cs, 30);
            AddCell(root, c[9], new Vector2(546, -60), cs, 30);
            AddCell(root, c[10], new Vector2(102, -225), cs, 30);
            AddCell(root, c[11], new Vector2(324, -225), cs, 30);
            AddCell(root, c[12], new Vector2(546, -225), cs, 30);

            // players around the table: 4 on each side
            float[] ys = { 290, 95, -100, -295 };
            foreach (var y in ys) _seats.Add(Seat(root, new Vector2(0, 0.5f), new Vector2(100, y)));
            foreach (var y in ys) _seats.Add(Seat(root, new Vector2(1, 0.5f), new Vector2(-100, y)));

            // corner buttons
            RoundButton(root, "pr_ic_menu", new Vector2(0, 1), new Vector2(80, -75), 110, "\u25BC", () => App.Go(App.Lobby));
            RoundButton(root, "pr_ic_help", new Vector2(1, 1), new Vector2(-80, -75), 110, "?", ShowHelp);
            var on = Ui.Box("Online", root, new Vector2(1, 1), new Vector2(-80, -150), new Vector2(200, 36));
            _online = Ui.Label(on, "", 24, Color.white);

            // bottom bar: chat, friends, balance, chips, repeat, results
            var bar = Art(root, "pr_bar", new Vector2(0.5f, 0), new Vector2(0, 75), new Vector2(1920, 150), new Color(0.45f, 0.28f, 0.12f));
            bar.anchorMin = new Vector2(0, 0); bar.anchorMax = new Vector2(1, 0); bar.sizeDelta = new Vector2(0, 150);
            RoundButton(root, "pr_ic_chat", new Vector2(0, 0), new Vector2(80, 65), 100, "\u2026", () => App.Toast("الشات قريباً"));
            RoundButton(root, "pr_ic_friends", new Vector2(0, 0), new Vector2(195, 65), 100, "\u263A", () => App.Toast("الأصدقاء قريباً"));
            var bal = BalanceLabel.Create(root, new Vector2(0, 0), new Vector2(420, 58), null);
            _balance = (RectTransform)bal.transform;
            _balance.localScale = new Vector3(0.8f, 0.8f, 1);
            GoldText.Apply(bal.Text, false);
            for (int i = 0; i < Pirate.Chips.Length; i++)
            {
                double v = Pirate.Chips[i];
                var chip = Ui.Chip(root, new Vector2(0.5f, 0), new Vector2(ChipX(i), 70), 96, v);
                Ui.Tap(chip, () => { _chip = v; DrawChips(); Sfx.Play(Sfx.Chip, 0.5f); });
                _chipButtons.Add(chip);
            }
            var rep = Art(root, "pr_repeat", new Vector2(1, 0), new Vector2(-330, 68), new Vector2(320, 96), new Color(0.8f, 0.76f, 0.66f));
            Ui.Label(rep, "الرهان المتكرر", 38, new Color(0.35f, 0.25f, 0.12f), TextAnchor.MiddleCenter, true).GetComponent<Shadow>().enabled = false;
            _repeat = Ui.Tap(rep, Repeat);
            RoundButton(root, "pr_ic_stats", new Vector2(1, 0), new Vector2(-90, 65), 100, "\u2261", OpenBoard);

            // round result banner and big winners
            _bannerBox = Ui.Box("Banner", root, new Vector2(0.5f, 0.5f), new Vector2(0, 190), new Vector2(1000, 90));
            var bb = _bannerBox.gameObject.AddComponent<Image>();
            bb.sprite = Ui.Rounded; bb.type = Image.Type.Sliced; bb.color = new Color(0.22f, 0.12f, 0.04f, 0.92f);
            _banner = Ui.Label(_bannerBox, "", 42, Ui.Gold, TextAnchor.MiddleCenter, true);
            _bannerBox.gameObject.SetActive(false);

            _bigBox = Ui.Box("BigWins", root, new Vector2(0.5f, 0.5f), new Vector2(0, 285), new Vector2(1000, 50));
            var bgb = _bigBox.gameObject.AddComponent<Image>();
            bgb.sprite = Ui.Rounded; bgb.type = Image.Type.Sliced; bgb.color = new Color(0, 0, 0, 0.6f);
            _bigText = Ui.Label(_bigBox, "", 28, Ui.Gold, TextAnchor.MiddleCenter, true);
            _bigBox.gameObject.SetActive(false);

            // "next round" countdown bar, round start banner and BIG WIN
            _nextBox = Ui.Box("Next", root, new Vector2(0.5f, 0.5f), new Vector2(0, 190), new Vector2(560, 78));
            var nb = _nextBox.gameObject.AddComponent<Image>();
            nb.sprite = Ui.Rounded; nb.type = Image.Type.Sliced; nb.color = new Color(0.72f, 0.33f, 0.08f, 0.95f);
            _nextText = Ui.Label(_nextBox, "", 40, Color.white, TextAnchor.MiddleCenter, true);
            _nextBox.gameObject.SetActive(false);

            _vs = Ui.Box("RoundStart", root, new Vector2(0.5f, 0.5f), new Vector2(0, 60), new Vector2(1200, 420));
            var vi = _vs.gameObject.AddComponent<Image>();
            if (!Ui.UseArt(vi, "pr_vs")) { vi.sprite = Ui.Rounded; vi.color = new Color(0.3f, 0.1f, 0.3f, 0.9f); }
            vi.raycastTarget = false;
            var vt = Ui.Box("T", _vs, new Vector2(0.5f, 0), new Vector2(0, -10), new Vector2(800, 90));
            GoldText.Apply(Ui.Label(vt, "بدأت الجولة، راهن هلق", 56, Ui.Gold, TextAnchor.MiddleCenter, true));
            _vs.gameObject.SetActive(false);

            _bigWin = Ui.Box("BigWin", root, new Vector2(0.5f, 0.5f), new Vector2(0, 40), new Vector2(1000, 600));
            var bwi = _bigWin.gameObject.AddComponent<Image>();
            if (!Ui.UseArt(bwi, "pr_bigwin")) { bwi.sprite = Ui.Rounded; bwi.color = new Color(0.7f, 0.08f, 0.1f, 0.95f); }
            bwi.raycastTarget = false;
            var pm = Ui.Box("Pic", _bigWin, new Vector2(0.5f, 0.5f), new Vector2(0, 20), new Vector2(150, 150));
            var pmi = pm.gameObject.AddComponent<Image>(); pmi.sprite = Ui.Circle; pmi.color = Ui.Gold;
            pm.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            _bigWinLetter = Ui.Label(pm, "", 80, new Color(0.5f, 0.2f, 0.05f), TextAnchor.MiddleCenter, true);
            _bigWinPic = Ui.Image(pm, Color.white, null, false, "Photo");
            _bigWinPic.gameObject.SetActive(false);
            var am = Ui.Box("Amount", _bigWin, new Vector2(0.5f, 0), new Vector2(0, 150), new Vector2(900, 100));
            _bigWinAmount = GoldText.Apply(Ui.Label(am, "", 78, Ui.Gold, TextAnchor.MiddleCenter, true));
            _bigWin.gameObject.SetActive(false);

            _fxLayer = Ui.Fill("FxLayer", root);
            BuildBoard(root);
            DrawChips();
        }

        private static float ChipX(int i) => (i - (Pirate.Chips.Length - 1) / 2f) * ChipStep;

        /// <summary>A picture from Theme (or a plain coloured box when it is missing).</summary>
        private static RectTransform Art(RectTransform root, string art, Vector2 anchor, Vector2 pos, Vector2 size, Color fallback)
        {
            var rt = Ui.Box(art, root, anchor, pos, size);
            var img = rt.gameObject.AddComponent<Image>();
            if (!Ui.UseArt(img, art)) { img.sprite = Ui.Rounded; img.type = Image.Type.Sliced; img.color = fallback; }
            img.raycastTarget = false;
            return rt;
        }

        private static void RoundButton(RectTransform root, string art, Vector2 anchor, Vector2 pos, float size, string mark, System.Action onClick)
        {
            var rt = Ui.Box(art, root, anchor, pos, new Vector2(size, size));
            var img = rt.gameObject.AddComponent<Image>();
            if (!Ui.UseArt(img, art)) { img.sprite = Ui.Circle; img.color = Ui.GoldDark; Ui.Label(rt, mark, (int)(size * 0.45f), Ui.Gold, TextAnchor.MiddleCenter, true); }
            Ui.Tap(rt, onClick);
        }

        private static void Banner(RectTransform root, string art, float x, Color color, string name)
        {
            var rt = Art(root, art, new Vector2(0.5f, 0.5f), new Vector2(x, 415), new Vector2(290, 250), color);
            var n = Ui.Box("Name", rt, new Vector2(0.5f, 0), new Vector2(0, 40), new Vector2(260, 50));
            Ui.Label(n, name, 34, Color.white, TextAnchor.MiddleCenter, true);
        }

        private static void Side(RectTransform root, float x, CardView[] cards, out Text cat)
        {
            cards[0] = CardView.Create(root, new Vector2(0.5f, 0.5f), new Vector2(x - 30, 395), 86);
            cards[1] = CardView.Create(root, new Vector2(0.5f, 0.5f), new Vector2(x + 30, 395), 86);
            cards[0].transform.localRotation = Quaternion.Euler(0, 0, 6);
            cards[1].transform.localRotation = Quaternion.Euler(0, 0, -6);
            var c = Ui.Box("Cat", root, new Vector2(0.5f, 0.5f), new Vector2(x, 318), new Vector2(300, 44));
            var bg = c.gameObject.AddComponent<Image>();
            bg.sprite = Ui.Rounded; bg.type = Image.Type.Sliced; bg.color = new Color(0, 0, 0, 0.55f);
            cat = Ui.Label(c, "", 28, Ui.Gold, TextAnchor.MiddleCenter, true);
            c.gameObject.SetActive(false);
        }

        private static void BlockTitle(RectTransform root, string text, Vector2 pos)
        {
            var t = Ui.Box("BlockTitle", root, new Vector2(0.5f, 0.5f), pos, new Vector2(204, 140));
            var l = Ui.Label(t, text, 36, Brown, TextAnchor.MiddleCenter, true);
            l.GetComponent<Shadow>().enabled = false;
        }

        private SeatView Seat(RectTransform root, Vector2 anchor, Vector2 pos)
        {
            var v = new SeatView();
            v.Root = Art(root, "pr_seat", anchor, pos, new Vector2(150, 185), new Color(0, 0, 0, 0.4f));
            var mask = Ui.Box("Pic", v.Root, new Vector2(0.5f, 1), new Vector2(0, -68), new Vector2(118, 118));
            var mimg = mask.gameObject.AddComponent<Image>();
            mimg.sprite = Ui.Circle; mimg.color = new Color(0.85f, 0.85f, 0.85f);
            mask.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            v.Pic = Ui.Image(mask, Color.white, null, false, "Photo");
            v.Pic.gameObject.SetActive(false);
            v.Letter = Ui.Label(mask, "", 54, new Color(0.45f, 0.45f, 0.5f), TextAnchor.MiddleCenter, true);
            var ch = Ui.Box("Chips", v.Root, new Vector2(0.5f, 0), new Vector2(8, 26), new Vector2(140, 40));
            Ui.Coin(v.Root, new Vector2(0, 0), new Vector2(20, 26), 26);
            v.Chips = Ui.Label(ch, "", 28, Color.white, TextAnchor.MiddleCenter, true);
            v.Chips.fontStyle = FontStyle.Normal;
            SetSeat(v, null);
            return v;
        }

        private static void SetSeat(SeatView v, Dictionary<string, object> p)
        {
            string name = p == null ? "" : MiniJson.Str(p, "name") ?? "";
            Ui.Set(v.Letter, p == null ? "+" : name.Length > 0 ? name.Substring(0, 1) : "?");
            Ui.Set(v.Chips, p == null ? "" : Coins.Short(MiniJson.Num(p, "chips")));
            string av = p == null ? null : MiniJson.Str(p, "avatar");
            if (av != v.Avatar)
            {
                v.Avatar = av;
                v.Pic.gameObject.SetActive(false);
                WebPics.Load(v.Pic, av);
            }
        }

        private void AddCell(RectTransform root, PirateCell cell, Vector2 pos, Vector2 size, int labelSize)
        {
            var rt = Ui.Box("Cell " + cell.Id, root, new Vector2(0.5f, 0.5f), pos, size);
            var v = new CellView { Cell = cell };
            v.Glow = Ui.Image(rt, new Color(1f, 0.85f, 0.2f, 0f), Ui.Rounded, false, "Glow");
            Ui.Stretch((RectTransform)v.Glow.transform, -8);
            v.Bg = Ui.Image(rt, new Color(0.85f, 0.71f, 0.5f), Ui.Rounded, false, "Fill");
            Ui.UseArt(v.Bg, "pr_cell");
            var label = Ui.Box("Label", rt, new Vector2(0.5f, 0.5f), new Vector2(0, 8), new Vector2(size.x - 16, size.y * 0.6f));
            var lt = Ui.Label(label, cell.Label, labelSize, cell.Group == 0 ? (cell.Id == "lady" ? new Color(0.75f, 0.15f, 0.15f, 0.55f) : cell.Id == "pirate" ? new Color(0.15f, 0.3f, 0.75f, 0.55f) : BrownFaint) : BrownFaint, TextAnchor.MiddleCenter, true);
            lt.GetComponent<Shadow>().enabled = false;
            var odds = Ui.Box("Odds", rt, new Vector2(0.5f, 0), new Vector2(0, 22), new Vector2(size.x, 36));
            var ot = Ui.Label(odds, cell.Odds.Replace("x", "") + " مضاعف", 24, new Color(0.65f, 0.22f, 0.12f, 0.8f));
            ot.GetComponent<Shadow>().enabled = false;
            var tot = Ui.Box("Total", rt, new Vector2(0.5f, 0.5f), new Vector2(0, 20), new Vector2(size.x, 70));
            v.Total = GoldText.Apply(Ui.Label(tot, "", cell.Group == 0 ? 60 : 50, Ui.Gold, TextAnchor.MiddleCenter, true));
            v.BetBox = Ui.Box("Bet", rt, new Vector2(0.5f, 0), new Vector2(0, 26), new Vector2(Mathf.Min(170, size.x - 30), 40));
            var bb = v.BetBox.gameObject.AddComponent<Image>();
            bb.sprite = Ui.Rounded; bb.type = Image.Type.Sliced; bb.color = new Color(0.25f, 0.14f, 0.04f, 0.85f);
            v.Bet = Ui.Label(v.BetBox, "", 28, Color.white, TextAnchor.MiddleCenter, true);
            v.BetBox.gameObject.SetActive(false);
            v.Win = Ui.Box("Win", rt, new Vector2(0.5f, 0.5f), new Vector2(0, 6), new Vector2(Mathf.Min(200, size.x * 0.6f), Mathf.Min(166, size.x * 0.5f)));
            var wi = v.Win.gameObject.AddComponent<Image>();
            if (!Ui.UseArt(wi, "pr_win")) { wi.sprite = Ui.Circle; wi.color = new Color(1f, 0.8f, 0.2f, 0.8f); }
            wi.raycastTarget = false;
            var wl = Ui.Box("WinText", v.Win, new Vector2(0.5f, 0), new Vector2(0, 14), new Vector2(200, 50));
            GoldText.Apply(Ui.Label(wl, "الفوز", 40, Ui.Gold, TextAnchor.MiddleCenter, true));
            v.Win.gameObject.AddComponent<Pulse>();
            v.Win.gameObject.SetActive(false);
            Ui.Tap(rt, () => AddBet(cell.Id));
            _cells.Add(v);
            _cellRects[cell.Id] = rt;
        }

        private void ShowHelp()
        {
            App.Toast("راهن على الليدي أو القرصان أو التعادل، أو على شكل الورق. كل جولة 30 ثانية: 20 للرهان وبعدين بينكشف الورق", 5f);
        }

        // ---------------------------------------------------------------- show and hide

        public override void OnShow()
        {
            _round = -1;
            _res = null; _resRound = -1; _revealStep = -1;
            _bets.Clear(); _buf.Clear();
            Roll();
            App.Run(async () =>
            {
                await Api.InitPlayer();
                long r = Pirate.Round(Api.ServerNow);
                if (r == _round && _buf.Count == 0 && !_inflight) _bets = Pirate.BetsFrom(MiniJson.Get(Api.LastInit, "bets"));
                DrawCells();
                LoadStats();
            });
        }

        public override void OnHide()
        {
            App.Run(async () => { try { await Api.Rpc("pr_leave"); } catch (System.Exception) { } });
        }

        private void LoadStats()
        {
            App.Run(async () =>
            {
                _stats = PirateStats.Parse(await Api.Rpc("pirate_stats"));
                DrawRoad();
            });
        }

        // ---------------------------------------------------------------- the round clock

        public override void Tick()
        {
            long now = Api.ServerNow;
            if (Pirate.Round(now) != _round) Roll();
            long t = Pirate.InRound(now);
            var phase = Pirate.PhaseAt(now);
            int secs = Pirate.SecondsLeft(now);

            if (phase == PiratePhase.Bet)
            {
                Ui.Set(_phase, "تفضل لاختيار المنطقة");
                _phase.color = Color.white;
                _timerBox.gameObject.SetActive(true);
                Ui.Set(_timer, secs.ToString());
                _timer.color = secs <= 5 ? Ui.Red : new Color(0.45f, 0.27f, 0.10f);
                if (secs <= 5 && secs != _lastSecond) Sfx.Play(Sfx.Tick, 0.6f);
            }
            else
            {
                Ui.Set(_phase, phase == PiratePhase.Show ? "كشف الورق" : "");
                _phase.color = Ui.Gold;
                _timerBox.gameObject.SetActive(false);
                bool wait = phase == PiratePhase.Wait;
                if (wait) { _bannerBox.gameObject.SetActive(false); Ui.Set(_nextText, "ستبدأ اللعبة فوراً : " + secs); }
                _nextBox.gameObject.SetActive(wait);
            }
            _lastSecond = secs;
            _repeat.interactable = phase == PiratePhase.Bet && _bets.Count == 0 && _lastBets.Count > 0;

            if (phase != PiratePhase.Bet && t >= 20500 && _resRound != _round && !_settling && _settleTries < 5 && Time.unscaledTime >= _nextSettle)
                Settle(_round, t);

            if (_res != null && _resRound == _round) Reveal();
            if (Time.unscaledTime >= _nextLive && !_liveBusy) Live();
        }

        /// <summary>Everyone's bets on each box, the players at the table and the first board card (lw_live).</summary>
        private async void Live()
        {
            _liveBusy = true;
            _nextLive = Time.unscaledTime + 2f;
            long rid = _round;
            try
            {
                var d = MiniJson.Obj(await Api.Rpc("lw_live", new Dictionary<string, object> { ["p_round"] = rid }));
                if (d == null || rid != _round) return;
                _totals.Clear();
                if (MiniJson.Get(d, "totals") is Dictionary<string, object> t)
                    foreach (var kv in t) if (kv.Value is double x) _totals[kv.Key] = x;
                var seats = MiniJson.Arr(MiniJson.Get(d, "seats"));
                for (int i = 0; i < _seats.Count; i++)
                    SetSeat(_seats[i], seats != null && i < seats.Count ? MiniJson.Obj(seats[i]) : null);
                Ui.Set(_online, "متصل " + (int)MiniJson.Num(d, "online"));
                if (_revealStep < 0 && MiniJson.Get(d, "card") is double cid)
                {
                    _board[0].SetVisible(true);
                    _board[0].ShowCard(Card.FromId((int)cid));
                }
                DrawCells();
            }
            catch (System.Exception) { }
            finally { _liveBusy = false; }
        }

        /// <summary>A new round started: keep the last bets for "same bet" and turn the cards over.</summary>
        private void Roll()
        {
            if (_round >= 0 && _bets.Count > 0) _lastBets = new Dictionary<string, double>(_bets);
            bool newRound = _round >= 0;
            _round = Pirate.Round(Api.ServerNow);
            _bets.Clear(); _buf.Clear();
            _res = null; _resRound = -1; _revealStep = -1; _settleTries = 0; _nextSettle = 0;
            foreach (var c in _lady) c.ShowBack();
            foreach (var c in _pirate) c.ShowBack();
            foreach (var c in _board) { c.ShowBack(); c.SetVisible(true); }
            _totals.Clear();
            _nextLive = 0;
            Ui.Set(_ladyCat, ""); Ui.Set(_pirateCat, "");
            _ladyCat.transform.parent.gameObject.SetActive(false);
            _pirateCat.transform.parent.gameObject.SetActive(false);
            _bannerBox.gameObject.SetActive(false);
            _bigBox.gameObject.SetActive(false);
            foreach (var v in _cells) { v.Glow.color = new Color(1f, 0.85f, 0.2f, 0f); v.Win.gameObject.SetActive(false); }
            foreach (var c in _lady) c.SetDim(false);
            foreach (var c in _pirate) c.SetDim(false);
            foreach (var c in _board) c.SetDim(false);
            if (_nextBox != null) _nextBox.gameObject.SetActive(false);
            if (newRound && Pirate.InRound(Api.ServerNow) < 3000) { PopShow.Show(_vs.gameObject, 1.1f); Sfx.Play(Sfx.Card, 0.7f); }
            DrawCells();
        }

        private async void Settle(long round, long t)
        {
            _settling = true;
            try
            {
                var r = PirateResult.Parse(await Api.Rpc("settle_round", new Dictionary<string, object> { ["p_round"] = round }));
                if (r == null || round != _round) return;
                _res = r; _resRound = round; _revealStep = -1;
                // arriving late (for example after coming back to the app): show everything at once
                _revealAt = Time.unscaledTime - (t > 20500 + 1500 ? 2.1f : 0f);
                LoadStats();
            }
            catch (System.Exception)
            {
                _settleTries++;
                _nextSettle = Time.unscaledTime + 1f;
            }
            finally { _settling = false; }
        }

        private void Reveal()
        {
            float e = (Time.unscaledTime - _revealAt) * 1000f;
            int step = e >= 2100 ? 3 : e >= 1500 ? 2 : e >= 900 ? 1 : 0;
            if (step == _revealStep) return;
            var r = _res;
            if (_revealStep < 0 && r.Lady.Count >= 2) { _lady[0].ShowCard(r.Lady[0], true); _lady[1].ShowCard(r.Lady[1], true); Sfx.Play(Sfx.Card); }
            if (step >= 1 && _revealStep < 1 && r.PirateCards.Count >= 2) { _pirate[0].ShowCard(r.PirateCards[0], true); _pirate[1].ShowCard(r.PirateCards[1], true); Sfx.Play(Sfx.Card); }
            if (step >= 2 && _revealStep < 2)
            {
                for (int i = 0; i < _board.Length && i < r.Board.Count; i++) { _board[i].SetVisible(true); _board[i].ShowCard(r.Board[i], true); }
                Sfx.Play(Sfx.Card);
            }
            if (step >= 3 && _revealStep < 3) ShowWinner(r);
            _revealStep = step;
        }

        private void ShowWinner(PirateResult r)
        {
            Ui.Set(_ladyCat, Pirate.CategoryText(r.LadyCat));
            Ui.Set(_pirateCat, Pirate.CategoryText(r.PirateCat));
            _ladyCat.transform.parent.gameObject.SetActive(true);
            _pirateCat.transform.parent.gameObject.SetActive(true);
            foreach (var v in _cells)
            {
                bool hit = r.Hits.Contains(v.Cell.Id) || v.Cell.Id == r.Win;
                v.Glow.color = new Color(1f, 0.85f, 0.2f, hit ? 0.55f : 0f);
                v.Win.gameObject.SetActive(hit);
            }
            DimLosingCards(r);
            string text = Pirate.WinnerText(r.Win);
            if (r.Payout > 0)
            {
                text += "  •  ربحت " + Coins.Short(r.Payout);
                Sfx.Play(Sfx.Win);
                if (r.Payout >= 3 * System.Math.Max(1, r.Staked)) ShowBigWin(r.Payout);
                int n = 0;
                foreach (var kv in r.Bets)
                {
                    if (!r.Hits.Contains(kv.Key) && kv.Key != r.Win) continue;
                    if (!_cellRects.TryGetValue(kv.Key, out var from)) continue;
                    for (int k = 0; k < 3; k++) Fx.FlyChip(_fxLayer, from.position, _balance.position, kv.Value, n * 0.12f + k * 0.08f, 0.7f);
                    n++;
                }
            }
            else if (r.Staked > 0) Sfx.Play(Sfx.Lose);
            Ui.Set(_banner, text);
            _bannerBox.gameObject.SetActive(true);
            var big = new List<string>();
            foreach (var b in r.BigWins) { if (big.Count < 3) big.Add(b.Name + " ربح " + Coins.Short(b.Payout)); }
            _bigBox.gameObject.SetActive(big.Count > 0);
            if (big.Count > 0) Ui.Set(_bigText, string.Join("  •  ", big));
            if (r.Chips >= 0 && _buf.Count == 0 && !_inflight) Api.SetChips(r.Chips);
        }

        /// <summary>Like JoPoker: the cards that are not in the winning hand turn grey.</summary>
        private void DimLosingCards(PirateResult r)
        {
            bool ladyWins = r.Win != "pirate";
            var hole = ladyWins ? r.Lady : r.PirateCards;
            var seven = new List<Card>(hole);
            seven.AddRange(r.Board);
            var used = PokerHand.BestFive(seven);
            var mine = ladyWins ? _lady : _pirate;
            var other = ladyWins ? _pirate : _lady;
            for (int i = 0; i < mine.Length && i < used.Length; i++) mine[i].SetDim(!used[i]);
            if (r.Win != "tie") foreach (var c in other) c.SetDim(true);
            for (int i = 0; i < _board.Length && hole.Count + i < used.Length; i++) _board[i].SetDim(!used[hole.Count + i]);
        }

        private void ShowBigWin(double amount)
        {
            var p = Api.Profile;
            string name = p?.Name ?? "";
            Ui.Set(_bigWinLetter, name.Length > 0 ? name.Substring(0, 1) : "S");
            WebPics.Load(_bigWinPic, p?.Avatar);
            _bigWinAmount.text = "+" + amount.ToString("#,0", System.Globalization.CultureInfo.InvariantCulture);
            PopShow.Show(_bigWin.gameObject, 2.6f);
        }

        // ---------------------------------------------------------------- betting

        private void AddBet(string id)
        {
            long now = Api.ServerNow;
            if (Pirate.PhaseAt(now) != PiratePhase.Bet || Pirate.InRound(now) > Pirate.BetMs - 400) { App.Toast("انتهى وقت الرهان، استنى الجولة الجاي"); return; }
            double chips = Api.Profile?.Chips ?? 0;
            if (chips < _chip) { App.Toast("ما عندك كوينز كفاية"); return; }
            Put(id, _chip);
            Sfx.Play(Sfx.Chip);
            int ci = System.Array.IndexOf(Pirate.Chips, _chip);
            if (ci >= 0 && _cellRects.TryGetValue(id, out var target)) Fx.FlyChip(_fxLayer, _chipButtons[ci].position, target.position, _chip, 0, 0.3f);
            Flush();
        }

        private void Repeat()
        {
            double total = 0;
            foreach (var kv in _lastBets) total += kv.Value;
            if ((Api.Profile?.Chips ?? 0) < total) { App.Toast("ما عندك كوينز كفاية"); return; }
            if (Pirate.PhaseAt(Api.ServerNow) != PiratePhase.Bet) return;
            foreach (var kv in _lastBets) Put(kv.Key, kv.Value);
            Sfx.Play(Sfx.Chip);
            Flush();
        }

        private void Put(string id, double v)
        {
            _bets[id] = (_bets.TryGetValue(id, out var a) ? a : 0) + v;
            _buf[id] = (_buf.TryGetValue(id, out var b) ? b : 0) + v;
            Api.SetChips((Api.Profile?.Chips ?? 0) - v);
            DrawCells();
        }

        /// <summary>Sends the waiting bets, one request at a time (the server adds them to this round).</summary>
        private async void Flush()
        {
            if (_inflight || _buf.Count == 0) return;
            var send = _buf;
            _buf = new Dictionary<string, double>();
            long rid = _round;
            _inflight = true;
            try
            {
                var d = MiniJson.Obj(await Api.Rpc("place_bets", new Dictionary<string, object> { ["p_round"] = rid, ["p_bets"] = Pirate.BetsJson(send) }));
                if (rid == _round && _buf.Count == 0)
                {
                    var b = MiniJson.Get(d, "bets");
                    if (b != null) _bets = Pirate.BetsFrom(b);
                    if (MiniJson.Get(d, "chips") is double c) Api.SetChips(c);
                }
            }
            catch (System.Exception e)
            {
                double back = 0;
                foreach (var kv in send)
                {
                    back += kv.Value;
                    if (rid == _round && _bets.TryGetValue(kv.Key, out var cur))
                    {
                        if (cur - kv.Value <= 0) _bets.Remove(kv.Key); else _bets[kv.Key] = cur - kv.Value;
                    }
                }
                Api.SetChips((Api.Profile?.Chips ?? 0) + back);
                string m = App.Msg(e);
                if (!m.Contains("انتهى وقت") && !m.Contains("راهنت بالفعل")) App.Toast(m);
                if (e is SaqrException s && s.Status == 401) App.SignOut();
            }
            finally
            {
                _inflight = false;
                DrawCells();
                if (_buf.Count > 0) Flush();
            }
        }

        // ---------------------------------------------------------------- drawing

        private void DrawCells()
        {
            foreach (var v in _cells)
            {
                bool has = _bets.TryGetValue(v.Cell.Id, out var amount) && amount > 0;
                v.BetBox.gameObject.SetActive(has);
                if (has) v.Bet.text = Coins.Short(amount);
                double all = _totals.TryGetValue(v.Cell.Id, out var t) ? t : 0;
                if (all < amount) all = amount;
                v.Total.text = all > 0 ? Coins.Short(all) : "";
            }
        }

        private void DrawChips()
        {
            for (int i = 0; i < _chipButtons.Count; i++)
            {
                bool on = Pirate.Chips[i] == _chip;
                _chipButtons[i].localScale = on ? new Vector3(1.18f, 1.18f, 1) : Vector3.one;
                _chipButtons[i].anchoredPosition = new Vector2(ChipX(i), on ? 80 : 70);
            }
        }

        // ---------------------------------------------------------------- results board

        private void BuildBoard(RectTransform root)
        {
            _boardModal = Ui.Modal(root, "Board", new Vector2(1500, 760));
            var panel = (RectTransform)_boardModal.Find("Panel");
            var t = Ui.Box("Title", panel, new Vector2(0.5f, 1), new Vector2(0, -50), new Vector2(1200, 70));
            Ui.Label(t, "نتايج اليوم", 48, Ui.Gold, TextAnchor.MiddleCenter, true);
            _boardGrid = Ui.Box("Grid", panel, new Vector2(0.5f, 1), new Vector2(0, -290), new Vector2(1380, 360));
            var gbg = _boardGrid.gameObject.AddComponent<Image>();
            gbg.sprite = Ui.Rounded; gbg.type = Image.Type.Sliced; gbg.color = new Color(1, 1, 1, 0.06f);
            var c = Ui.Box("Counts", panel, new Vector2(0.5f, 0), new Vector2(0, 190), new Vector2(1380, 110));
            _boardCounts = Ui.Label(c, "", 28, Ui.Text);
            Ui.Button(panel, "سكّر", new Vector2(0.5f, 0), new Vector2(0, 70), new Vector2(260, 90), () => _boardModal.gameObject.SetActive(false), Ui.Style.Purple, 36);
            _boardModal.gameObject.SetActive(false);
        }

        private void OpenBoard()
        {
            _boardModal.gameObject.SetActive(true);
            _boardModal.SetAsLastSibling();
            DrawBoard();
            LoadStats();
        }

        /// <summary>The road as a grid: 6 rows, filled top to bottom, column after column (newest on the right).</summary>
        private void DrawBoard()
        {
            if (_boardGrid == null) return;
            Ui.Clear(_boardGrid);
            if (_stats == null) { Ui.Set(_boardCounts, "جاري التحميل…"); return; }
            const int rows = 6, cols = 24;
            const float cell = 54f;
            int n = Mathf.Min(_stats.Road.Count, rows * cols);
            int start = _stats.Road.Count - n;
            for (int i = 0; i < n; i++)
            {
                string w = _stats.Road[start + i];
                int col = i / rows, row = i % rows;
                var dot = Ui.Box("D", _boardGrid, new Vector2(0, 1), new Vector2(36 + col * (cell + 2), -30 - row * (cell + 2)), new Vector2(cell - 6, cell - 6));
                var img = dot.gameObject.AddComponent<Image>();
                img.sprite = Ui.Circle;
                img.color = w == "lady" ? Theme.LadyColor : w == "pirate" ? Theme.PirateColor : Theme.TieColor;
                Ui.Label(dot, w == "lady" ? "L" : w == "pirate" ? "P" : "T", 26, Color.white, TextAnchor.MiddleCenter, true);
            }
            var s = _stats;
            Ui.Set(_boardCounts, Theme.LadyName + " " + s.Lady + "   •   " + Theme.PirateSide + " " + s.PirateWins + "   •   تعادل " + s.Tie
                + "   •   زوج آص " + s.AA + "   •   متتاليتين نفس الشكل " + s.SuitedConn + "   •   فول هاوس " + s.FullHouse + "   •   أربعة " + s.Quads);
        }

        private void DrawRoad()
        {
            Ui.Clear(_road);
            if (_stats == null) return;
            int n = Mathf.Min(_stats.Road.Count, 11);
            int start = _stats.Road.Count - n;
            for (int i = 0; i < n; i++)
            {
                string w = _stats.Road[start + i];
                var dot = Ui.Box("R", _road, new Vector2(1, 0.5f), new Vector2(-24 - (n - 1 - i) * 50, 0), new Vector2(38, 38));
                var img = dot.gameObject.AddComponent<Image>();
                img.sprite = Ui.Circle;
                img.color = w == "lady" ? new Color(0.92f, 0.38f, 0.22f) : w == "pirate" ? new Color(0.22f, 0.72f, 0.82f) : new Color(0.62f, 0.62f, 0.62f);
                var ring = Ui.Image(dot, new Color(1, 1, 1, 0.7f), Ui.Ring);
            }
            if (_boardModal != null && _boardModal.gameObject.activeSelf) DrawBoard();
        }
    }
}
