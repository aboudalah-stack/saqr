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
            public Text Bet;
            public RectTransform BetBox;
        }

        private long _round = -1;
        private Dictionary<string, double> _bets = new Dictionary<string, double>();
        private Dictionary<string, double> _buf = new Dictionary<string, double>();
        private Dictionary<string, double> _lastBets = new Dictionary<string, double>();
        private bool _inflight;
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
        private Text _phase, _ladyCat, _pirateCat, _banner, _counts;
        private RectTransform _bannerBox, _road, _fxLayer, _balance, _boardModal, _boardGrid, _bigBox;
        private Text _bigText, _boardCounts;
        private readonly Dictionary<string, RectTransform> _cellRects = new Dictionary<string, RectTransform>();
        private readonly List<CellView> _cells = new List<CellView>();
        private readonly List<RectTransform> _chipButtons = new List<RectTransform>();
        private Button _repeat;

        public override void Build(RectTransform root)
        {
            var felt = Ui.Image(root, new Color(0.03f, 0.25f, 0.20f, 0.55f), null, false, "Felt");
            felt.transform.SetAsFirstSibling();
            Ui.UseArt(felt, "pirate_table");

            // top bar
            var bar = Ui.Box("TopBar", root, new Vector2(0.5f, 1), new Vector2(0, -55), new Vector2(1920, 110));
            bar.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, 0.35f);
            Ui.Button(bar, "رجوع", new Vector2(0, 0.5f), new Vector2(110, 0), new Vector2(180, 80), () => App.Go(App.Lobby), Ui.Style.Purple, 34);
            var t = Ui.Box("Title", bar, new Vector2(0.5f, 0.5f), new Vector2(-330, 0), new Vector2(560, 90));
            Ui.Label(t, Theme.PirateName, 50, Ui.Gold, TextAnchor.MiddleCenter, true);
            var ph = Ui.Box("Phase", bar, new Vector2(0.5f, 0.5f), new Vector2(250, 0), new Vector2(560, 80));
            var phb = ph.gameObject.AddComponent<Image>();
            phb.sprite = Ui.Rounded; phb.type = Image.Type.Sliced; phb.color = new Color(0, 0, 0, 0.5f);
            _phase = Ui.Label(ph, "", 38, Ui.Text, TextAnchor.MiddleCenter, true);
            _balance = (RectTransform)BalanceLabel.Create(bar, new Vector2(1, 0.5f), new Vector2(-200, 0), null).transform;

            // road of last winners
            _road = Ui.Box("Road", root, new Vector2(0.5f, 1), new Vector2(-200, -150), new Vector2(1200, 46));
            Ui.Button(root, "لوح النتايج", new Vector2(0, 1), new Vector2(110, -150), new Vector2(200, 56), OpenBoard, Ui.Style.Dark, 26);
            var cnt = Ui.Box("Counts", root, new Vector2(1, 1), new Vector2(-260, -150), new Vector2(480, 46));
            _counts = Ui.Label(cnt, "", 28, Ui.TextDim);

            // cards
            BuildSide(root, Theme.LadyName, -650, Theme.LadyColor, _lady, out _ladyCat);
            BuildSide(root, Theme.PirateSide, 650, Theme.PirateColor, _pirate, out _pirateCat);
            for (int i = 0; i < 5; i++) _board[i] = CardView.Create(root, new Vector2(0.5f, 0.5f), new Vector2(-260 + i * 130, 255), 108);

            // bet cells
            var c = Pirate.Cells;
            AddCell(root, c[0], new Vector2(-560, 25), new Vector2(620, 150), new Color(0.62f, 0.12f, 0.30f));
            AddCell(root, c[1], new Vector2(0, 25), new Vector2(420, 150), new Color(0.10f, 0.45f, 0.25f));
            AddCell(root, c[2], new Vector2(560, 25), new Vector2(620, 150), new Color(0.12f, 0.25f, 0.62f));
            for (int i = 0; i < 5; i++) AddCell(root, c[3 + i], new Vector2(-724 + i * 362, -140), new Vector2(350, 140), new Color(0.26f, 0.12f, 0.46f));
            for (int i = 0; i < 5; i++) AddCell(root, c[8 + i], new Vector2(-724 + i * 362, -295), new Vector2(350, 140), new Color(0.32f, 0.16f, 0.40f));

            // chips and repeat
            for (int i = 0; i < Pirate.Chips.Length; i++)
            {
                double v = Pirate.Chips[i];
                var chip = Ui.Chip(root, new Vector2(0.5f, 0), new Vector2(-280 + i * 122, 70), 104, v);
                Ui.Tap(chip, () => { _chip = v; DrawChips(); });
                _chipButtons.Add(chip);
            }
            _repeat = Ui.Button(root, "نفس الرهان", new Vector2(0.5f, 0), new Vector2(-640, 70), new Vector2(280, 96), Repeat, Ui.Style.Purple, 34);

            _bannerBox = Ui.Box("Banner", root, new Vector2(0.5f, 0.5f), new Vector2(0, 120), new Vector2(1000, 90));
            var bb = _bannerBox.gameObject.AddComponent<Image>();
            bb.sprite = Ui.Rounded; bb.type = Image.Type.Sliced; bb.color = new Color(0.20f, 0.08f, 0.30f, 0.94f);
            _banner = Ui.Label(_bannerBox, "", 40, Ui.Gold, TextAnchor.MiddleCenter, true);
            _bannerBox.gameObject.SetActive(false);

            _bigBox = Ui.Box("BigWins", root, new Vector2(0.5f, 0.5f), new Vector2(0, 205), new Vector2(1000, 56));
            var bgb = _bigBox.gameObject.AddComponent<Image>();
            bgb.sprite = Ui.Rounded; bgb.type = Image.Type.Sliced; bgb.color = new Color(0.55f, 0.35f, 0.05f, 0.92f);
            _bigText = Ui.Label(_bigBox, "", 30, Color.white, TextAnchor.MiddleCenter, true);
            _bigBox.gameObject.SetActive(false);

            _fxLayer = Ui.Fill("FxLayer", root);
            BuildBoard(root);
            DrawChips();
        }

        private static void BuildSide(RectTransform root, string name, float x, Color color, CardView[] cards, out Text cat)
        {
            var head = Ui.Box(name, root, new Vector2(0.5f, 0.5f), new Vector2(x, 370), new Vector2(300, 56));
            var hb = head.gameObject.AddComponent<Image>();
            hb.sprite = Ui.Rounded; hb.type = Image.Type.Sliced; hb.color = color;
            Ui.Label(head, name, 36, Color.white, TextAnchor.MiddleCenter, true);
            cards[0] = CardView.Create(root, new Vector2(0.5f, 0.5f), new Vector2(x - 58, 250), 108);
            cards[1] = CardView.Create(root, new Vector2(0.5f, 0.5f), new Vector2(x + 58, 250), 108);
            cards[0].transform.localRotation = Quaternion.Euler(0, 0, 6);
            cards[1].transform.localRotation = Quaternion.Euler(0, 0, -6);
            var c = Ui.Box("Cat", root, new Vector2(0.5f, 0.5f), new Vector2(x, 140), new Vector2(360, 48));
            cat = Ui.Label(c, "", 32, Ui.Gold, TextAnchor.MiddleCenter, true);
        }

        private void AddCell(RectTransform root, PirateCell cell, Vector2 pos, Vector2 size, Color color)
        {
            var rt = Ui.Box("Cell " + cell.Id, root, new Vector2(0.5f, 0.5f), pos, size);
            var v = new CellView { Cell = cell };
            v.Glow = Ui.Image(rt, new Color(1f, 0.85f, 0.2f, 0f), Ui.Rounded, false, "Glow");
            Ui.Stretch((RectTransform)v.Glow.transform, -8);
            var frame = Ui.Image(rt, new Color(1f, 0.85f, 0.45f, 0.65f), Ui.Rounded, false, "Frame");
            v.Bg = Ui.Image(rt, color, Ui.Rounded, false, "Fill");
            Ui.Stretch((RectTransform)v.Bg.transform, 3);
            var label = Ui.Box("Label", rt, new Vector2(0.5f, 1), new Vector2(0, -size.y * 0.27f), new Vector2(size.x - 16, size.y * 0.42f));
            Ui.Label(label, cell.Label, cell.Group == 0 ? 42 : 30, Ui.Text, TextAnchor.MiddleCenter, true);
            var odds = Ui.Box("Odds", rt, new Vector2(0, 0), new Vector2(70, 32), new Vector2(120, 50));
            Ui.Label(odds, cell.Odds, 30, Ui.Gold, TextAnchor.MiddleCenter, true);
            v.BetBox = Ui.Box("Bet", rt, new Vector2(1, 0), new Vector2(-95, 34), new Vector2(170, 52));
            var bb = v.BetBox.gameObject.AddComponent<Image>();
            bb.sprite = Ui.Rounded; bb.type = Image.Type.Sliced; bb.color = new Color(0, 0, 0, 0.6f);
            v.Bet = Ui.Label(v.BetBox, "", 30, Ui.Gold, TextAnchor.MiddleCenter, true);
            v.BetBox.gameObject.SetActive(false);
            Ui.Tap(rt, () => AddBet(cell.Id));
            _cells.Add(v);
            _cellRects[cell.Id] = rt;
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
                Ui.Set(_phase, "راهن هلق  •  " + secs);
                _phase.color = secs <= 5 ? Ui.Red : Ui.Text;
                if (secs <= 5 && secs != _lastSecond) Sfx.Play(Sfx.Tick, 0.6f);
            }
            else
            {
                Ui.Set(_phase, phase == PiratePhase.Show ? "كشف الورق" : "الجولة الجاي بعد " + secs);
                _phase.color = Ui.Gold;
            }
            _lastSecond = secs;
            _repeat.interactable = phase == PiratePhase.Bet && _bets.Count == 0 && _lastBets.Count > 0;

            if (phase != PiratePhase.Bet && t >= 20500 && _resRound != _round && !_settling && _settleTries < 5 && Time.unscaledTime >= _nextSettle)
                Settle(_round, t);

            if (_res != null && _resRound == _round) Reveal();
        }

        /// <summary>A new round started: keep the last bets for "same bet" and turn the cards over.</summary>
        private void Roll()
        {
            if (_round >= 0 && _bets.Count > 0) _lastBets = new Dictionary<string, double>(_bets);
            _round = Pirate.Round(Api.ServerNow);
            _bets.Clear(); _buf.Clear();
            _res = null; _resRound = -1; _revealStep = -1; _settleTries = 0; _nextSettle = 0;
            foreach (var c in _lady) c.ShowBack();
            foreach (var c in _pirate) c.ShowBack();
            foreach (var c in _board) { c.ShowBack(); c.SetVisible(false); }
            Ui.Set(_ladyCat, ""); Ui.Set(_pirateCat, "");
            _bannerBox.gameObject.SetActive(false);
            _bigBox.gameObject.SetActive(false);
            foreach (var v in _cells) v.Glow.color = new Color(1f, 0.85f, 0.2f, 0f);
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
            foreach (var v in _cells)
            {
                bool hit = r.Hits.Contains(v.Cell.Id) || v.Cell.Id == r.Win;
                v.Glow.color = new Color(1f, 0.85f, 0.2f, hit ? 0.95f : 0f);
            }
            string text = Pirate.WinnerText(r.Win);
            if (r.Payout > 0)
            {
                text += "  •  ربحت " + Coins.Short(r.Payout);
                Sfx.Play(Sfx.Win);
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
            }
        }

        private void DrawChips()
        {
            for (int i = 0; i < _chipButtons.Count; i++)
            {
                bool on = Pirate.Chips[i] == _chip;
                _chipButtons[i].localScale = on ? new Vector3(1.2f, 1.2f, 1) : Vector3.one;
                _chipButtons[i].anchoredPosition = new Vector2(-280 + i * 122, on ? 82 : 70);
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
            int n = Mathf.Min(_stats.Road.Count, 26);
            int start = _stats.Road.Count - n;
            for (int i = 0; i < n; i++)
            {
                string w = _stats.Road[start + i];
                var dot = Ui.Box("R", _road, new Vector2(1, 0.5f), new Vector2(-24 - (n - 1 - i) * 50, 0), new Vector2(44, 44));
                var img = dot.gameObject.AddComponent<Image>();
                img.sprite = Ui.Circle;
                img.color = w == "lady" ? Theme.LadyColor : w == "pirate" ? Theme.PirateColor : Theme.TieColor;
                Ui.Label(dot, w == "lady" ? "L" : w == "pirate" ? "P" : "T", 24, Color.white, TextAnchor.MiddleCenter, true);
            }
            if (_boardModal != null && _boardModal.gameObject.activeSelf) DrawBoard();
            Ui.Set(_counts, Theme.LadyName + " " + _stats.Lady + "  •  القرصان " + _stats.PirateWins + "  •  تعادل " + _stats.Tie);
        }
    }
}
