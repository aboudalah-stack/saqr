using System.Collections.Generic;
using SaqrRoyal.Core;
using UnityEngine;
using UnityEngine.UI;

namespace SaqrRoyal.Game
{
    /// <summary>
    /// The Texas table. The Saqr server deals, runs the timers, plays the bots and pays the pot (pt_* functions);
    /// this page reads the table about twice a second and sends the player's moves.
    /// </summary>
    public sealed class PokerPage : Page
    {
        private string _code;
        private PokerState _st;
        private float _stAt, _nextPoll;
        private bool _polling, _acting, _leaving;
        private int _fails;
        private long _lastHand = -1, _resultHand = -1;
        private int _lastBoard;
        private bool _wasMyTurn;
        private float _winUntil;
        private readonly HashSet<int> _winSeats = new HashSet<int>();

        private RectTransform _table, _seatLayer;
        private readonly List<PokerSeatView> _seats = new List<PokerSeatView>();
        private int _builtSeats = -1;
        private readonly CardView[] _board = new CardView[5];
        private CardView _my1, _my2;
        private Text _title, _pot, _status, _banner;
        private RectTransform _bannerBox;

        private RectTransform _actions, _raisePanel;
        private Button _fold, _check, _raise, _allin;
        private Slider _raiseSlider;
        private Text _raiseAmount;
        private double _raiseMin, _raiseMax, _raiseValue;

        private RectTransform _buyIn;
        private Slider _buySlider;
        private Text _buyAmount, _buyNote;
        private Button _buyOk;
        private double _buyMin, _buyMax, _buyValue;
        private Button _sitBack;

        public override void Build(RectTransform root)
        {
            // felt
            _table = Ui.Box("Table", root, new Vector2(0.5f, 0.5f), new Vector2(0, 10), new Vector2(1560, 760));
            var rim = _table.gameObject.AddComponent<Image>();
            rim.sprite = Ui.Oval; rim.color = Theme.TableRim;
            var gold = Ui.Image(_table, Ui.GoldDark, Ui.Oval);
            Ui.Stretch((RectTransform)gold.transform, 22);
            var felt = Ui.Image(_table, Ui.Felt, Ui.Oval);
            Ui.Stretch((RectTransform)felt.transform, 30);
            if (Ui.UseArt(rim, "poker_table")) { gold.gameObject.SetActive(false); felt.gameObject.SetActive(false); }
            var logo = Ui.Box("Logo", _table, new Vector2(0.5f, 0.5f), new Vector2(0, -150), new Vector2(700, 80));
            Ui.Label(logo, Theme.AppName, 54, new Color(1, 1, 1, 0.10f), TextAnchor.MiddleCenter, true).GetComponent<Shadow>().enabled = false;

            for (int i = 0; i < 5; i++) _board[i] = CardView.Create(_table, new Vector2(0.5f, 0.5f), new Vector2(-250 + i * 125, 30), 110);
            var pot = Ui.Box("Pot", _table, new Vector2(0.5f, 0.5f), new Vector2(0, 160), new Vector2(460, 60));
            var pbg = pot.gameObject.AddComponent<Image>();
            pbg.sprite = Ui.Rounded; pbg.type = Image.Type.Sliced; pbg.color = new Color(0, 0, 0, 0.45f);
            _pot = Ui.Label(pot, "", 34, Ui.Gold, TextAnchor.MiddleCenter, true);
            var status = Ui.Box("Status", _table, new Vector2(0.5f, 0.5f), new Vector2(0, -100), new Vector2(900, 50));
            _status = Ui.Label(status, "", 30, Ui.TextDim);

            _seatLayer = Ui.Fill("Seats", root);

            // my big cards next to my chair
            _my1 = CardView.Create(root, new Vector2(0.5f, 0), new Vector2(-330, 150), 120);
            _my2 = CardView.Create(root, new Vector2(0.5f, 0), new Vector2(-200, 150), 120);
            _my1.transform.localRotation = Quaternion.Euler(0, 0, 6);
            _my2.transform.localRotation = Quaternion.Euler(0, 0, -6);

            // top bar
            Ui.Button(root, "خروج", new Vector2(0, 1), new Vector2(110, -55), new Vector2(180, 80), Leave, Ui.Style.Red, 34);
            var title = Ui.Box("Title", root, new Vector2(0, 1), new Vector2(480, -55), new Vector2(520, 70));
            _title = Ui.Label(title, "", 34, Ui.Text, TextAnchor.MiddleLeft, true);
            BalanceLabel.Create(root, new Vector2(1, 1), new Vector2(-200, -55), null);
            _sitBack = Ui.Button(root, "ارجع عالطاولة", new Vector2(0.5f, 1), new Vector2(0, -55), new Vector2(320, 80), SitBack, Ui.Style.Green, 32);

            // result banner
            _bannerBox = Ui.Box("Banner", root, new Vector2(0.5f, 0.5f), new Vector2(0, 260), new Vector2(1100, 90));
            var bb = _bannerBox.gameObject.AddComponent<Image>();
            bb.sprite = Ui.Rounded; bb.type = Image.Type.Sliced; bb.color = new Color(0.20f, 0.08f, 0.30f, 0.92f);
            _banner = Ui.Label(_bannerBox, "", 38, Ui.Gold, TextAnchor.MiddleCenter, true);
            _bannerBox.gameObject.SetActive(false);

            BuildActions(root);
            BuildBuyIn(root);
        }

        private void BuildActions(RectTransform root)
        {
            _actions = Ui.Box("Actions", root, new Vector2(1, 0), new Vector2(-470, 70), new Vector2(920, 120));
            _fold = Ui.Button(_actions, "طوي", new Vector2(0, 0.5f), new Vector2(105, 0), new Vector2(200, 100), () => Send("fold", 0), Ui.Style.Red, 36);
            _check = Ui.Button(_actions, "تمرير", new Vector2(0, 0.5f), new Vector2(330, 0), new Vector2(230, 100), OnCheckCall, Ui.Style.Blue, 34);
            _raise = Ui.Button(_actions, "زيادة", new Vector2(0, 0.5f), new Vector2(565, 0), new Vector2(220, 100), ToggleRaise, Ui.Style.Gold, 36);
            _allin = Ui.Button(_actions, "كل شي", new Vector2(0, 0.5f), new Vector2(795, 0), new Vector2(220, 100), () => Send("allin", 0), Ui.Style.Purple, 36);

            _raisePanel = Ui.Frame(root, "Raise", new Vector2(1, 0), new Vector2(-360, 290), new Vector2(700, 200));
            var amt = Ui.Box("Amount", _raisePanel, new Vector2(0.5f, 1), new Vector2(0, -40), new Vector2(600, 60));
            _raiseAmount = Ui.Label(amt, "", 40, Ui.Gold, TextAnchor.MiddleCenter, true);
            _raiseSlider = Ui.Slider(_raisePanel, new Vector2(0.5f, 0.5f), new Vector2(-90, -30), new Vector2(460, 60), v =>
            {
                _raiseValue = Step(_raiseMin + (_raiseMax - _raiseMin) * v, _st != null ? _st.Bb : 1, _raiseMin, _raiseMax);
                Ui.Set(_raiseAmount, "زيادة لـ " + Coins.Short(_raiseValue));
            });
            Ui.Button(_raisePanel, "أكّد", new Vector2(1, 0.5f), new Vector2(-95, -30), new Vector2(160, 90), () => { if (_raiseValue >= _raiseMax) Send("allin", 0); else Send("raise", _raiseValue); }, Ui.Style.Green, 36);
            _raisePanel.gameObject.SetActive(false);
        }

        private void BuildBuyIn(RectTransform root)
        {
            _buyIn = Ui.Modal(root, "BuyIn", new Vector2(900, 520));
            var panel = (RectTransform)_buyIn.Find("Panel");
            var t = Ui.Box("Title", panel, new Vector2(0.5f, 1), new Vector2(0, -60), new Vector2(800, 70));
            Ui.Label(t, "قدّيش بدك تقعد؟", 46, Ui.Gold, TextAnchor.MiddleCenter, true);
            var a = Ui.Box("Amount", panel, new Vector2(0.5f, 0.5f), new Vector2(0, 70), new Vector2(800, 80));
            _buyAmount = Ui.Label(a, "", 56, Ui.Text, TextAnchor.MiddleCenter, true);
            _buySlider = Ui.Slider(panel, new Vector2(0.5f, 0.5f), new Vector2(0, -20), new Vector2(720, 70), v =>
            {
                _buyValue = Step(_buyMin + (_buyMax - _buyMin) * v, 1000, _buyMin, _buyMax);
                _buyAmount.text = Coins.Short(_buyValue);
            });
            var n = Ui.Box("Note", panel, new Vector2(0.5f, 0.5f), new Vector2(0, -95), new Vector2(800, 50));
            _buyNote = Ui.Label(n, "", 28, Ui.TextDim);
            _buyOk = Ui.Button(panel, "اقعد", new Vector2(0.5f, 0), new Vector2(150, 80), new Vector2(260, 100), Join, Ui.Style.Green, 42);
            Ui.Button(panel, "تفرّج بس", new Vector2(0.5f, 0), new Vector2(-150, 80), new Vector2(260, 100), () => _buyIn.gameObject.SetActive(false), Ui.Style.Dark, 36);
            _buyIn.gameObject.SetActive(false);
        }

        // ---------------------------------------------------------------- opening and leaving

        /// <summary>Opens a table. With askToSit the buy-in panel shows if the player is not sitting yet.</summary>
        public void Open(string code, bool askToSit)
        {
            if (string.IsNullOrEmpty(code)) { App.Toast("ما لقيت طاولة"); return; }
            _code = code;
            _st = null; _lastHand = -1; _resultHand = -1; _lastBoard = 0; _wasMyTurn = false; _fails = 0; _leaving = false;
            _winSeats.Clear();
            App.Go(this);
            Draw();
            App.Run(async () =>
            {
                Apply(await Api.Rpc("pt_state", Args("p_code", _code)));
                if (askToSit && _st != null && _st.Me < 0) ShowBuyIn();
            });
        }

        public override void OnShow()
        {
            _nextPoll = Time.unscaledTime + 0.7f;
            _raisePanel.gameObject.SetActive(false);
            _buyIn.gameObject.SetActive(false);
        }

        public override bool Back() { Leave(); return true; }

        private void Leave()
        {
            if (_leaving) return;
            _leaving = true;
            if (_st == null || _st.Me < 0) { App.Go(App.Rooms); return; }
            App.Run(async () =>
            {
                try
                {
                    var d = MiniJson.Obj(await Api.Rpc("pt_leave", Args("p_code", _code)));
                    if (MiniJson.Get(d, "chips") is double c) Api.SetChips(c);
                }
                finally { App.Go(App.Rooms); }
            });
        }

        // ---------------------------------------------------------------- server

        public override void Tick()
        {
            DrawTimers();
            if (_bannerBox.gameObject.activeSelf && Time.unscaledTime > _winUntil) { _bannerBox.gameObject.SetActive(false); _winSeats.Clear(); }
            if (_code == null || _polling || _acting || _leaving || Time.unscaledTime < _nextPoll) return;
            _polling = true;
            _nextPoll = Time.unscaledTime + 0.7f;
            Poll();
        }

        private async void Poll()
        {
            try
            {
                Apply(await Api.Rpc("pt_state", Args("p_code", _code)));
                _fails = 0;
            }
            catch (SaqrException e)
            {
                if (++_fails == 3) App.Toast(e.Message);
                if (e.Status == 401) App.SignOut();
            }
            catch (System.Exception) { if (++_fails == 3) App.Toast("الاتصال ضعيف…"); }
            finally { _polling = false; }
        }

        private void Apply(object json)
        {
            var s = PokerState.Parse(json);
            if (s == null || App.Current != this) return;
            if (!string.IsNullOrEmpty(s.Code) && s.Code != _code) return;
            _st = s;
            _stAt = Time.unscaledTime;
            if (s.Chips >= 0) Api.SetChips(s.Chips);

            if (s.HandNo != _lastHand) { _lastHand = s.HandNo; _lastBoard = 0; _raisePanel.gameObject.SetActive(false); }
            if (s.Board.Count > _lastBoard) { Sfx.Play(Sfx.Card); _lastBoard = s.Board.Count; }
            bool myTurn = s.MyTurn;
            if (myTurn && !_wasMyTurn) Sfx.Play(Sfx.Turn);
            if (!myTurn) _raisePanel.gameObject.SetActive(false);
            _wasMyTurn = myTurn;

            if (s.Result != null && s.Result.Hand != _resultHand && s.Result.Winners.Count > 0 && (s.State == "showdown" || s.State == "waiting"))
            {
                _resultHand = s.Result.Hand;
                ShowResult(s.Result, s.Me);
            }
            Draw();
        }

        private void Send(string action, double amount)
        {
            _raisePanel.gameObject.SetActive(false);
            var args = Args("p_code", _code);
            args["p_action"] = action;
            args["p_amount"] = amount;
            Act(() => Api.Rpc("pt_act", args));
        }

        private void Act(System.Func<System.Threading.Tasks.Task<object>> call)
        {
            if (_acting) return;
            _acting = true;
            SetActionsInteractable(false);
            App.Run(async () =>
            {
                try { Apply(await call()); Sfx.Play(Sfx.Chip); }
                finally { _acting = false; _nextPoll = Time.unscaledTime + 0.4f; Draw(); }
            });
        }

        private void Join()
        {
            _buyIn.gameObject.SetActive(false);
            var a = Args("p_code", _code);
            a["p_buyin"] = _buyValue;
            Act(() => Api.Rpc("pt_join", a));
        }

        private void SitBack()
        {
            var a = Args("p_code", _code);
            a["p_back"] = true;
            Act(() => Api.Rpc("pt_sit", a));
        }

        private static Dictionary<string, object> Args(string k, object v) => new Dictionary<string, object> { [k] = v };

        // ---------------------------------------------------------------- drawing

        private void BuildSeats(int n)
        {
            Ui.Clear(_seatLayer);
            _seats.Clear();
            _builtSeats = n;
            for (int k = 0; k < n; k++)
            {
                float ang = (-90f + k * 360f / n) * Mathf.Deg2Rad;
                var pos = new Vector2(Mathf.Cos(ang) * 820f, Mathf.Sin(ang) * 390f + 10f);
                var toward = -pos.normalized * 170f;
                toward.y = Mathf.Clamp(toward.y, -150, 150);
                _seats.Add(PokerSeatView.Create(_seatLayer, pos, toward, OnEmptySeat));
            }
        }

        private void OnEmptySeat()
        {
            if (_st != null && _st.Me < 0) ShowBuyIn();
        }

        private void Draw()
        {
            var s = _st;
            int n = s != null ? Mathf.Clamp(s.Seats, 2, 10) : 9;
            if (n != _builtSeats) BuildSeats(n);

            Ui.Set(_title, s == null ? "جاري التحميل…" : s.Name + "  •  " + Coins.Short(s.Sb) + "/" + Coins.Short(s.Bb));
            _pot.transform.parent.gameObject.SetActive(s != null && s.Pot > 0);
            if (s != null) Ui.Set(_pot, "المجموع " + Coins.Short(s.Pot));
            string status = s == null ? "" : s.State == "waiting" ? StateWaiting(s) : PokerState.StateText(s.State);
            Ui.Set(_status, status);

            for (int i = 0; i < 5; i++)
            {
                bool has = s != null && i < s.Board.Count && s.State != "waiting";
                _board[i].SetVisible(has);
                if (has) { _board[i].ShowCard(s.Board[i], true); _board[i].SetGlow(false); }
            }

            int me = s?.Me ?? -1;
            for (int seat = 0; seat < _seats.Count; seat++)
            {
                int k = me >= 0 ? (seat - me + n) % n : seat;
                var p = s?.SeatAt(seat);
                float fill = -1;
                if (s != null && p != null && s.Live && s.Turn == seat && s.LeftMs >= 0 && s.TurnMs > 0)
                    fill = Mathf.Clamp01((s.LeftMs - (Time.unscaledTime - _stAt) * 1000f) / s.TurnMs);
                _seats[k].Seat = seat;
                _seats[k].Show(s, p, p != null && p.Me, _winSeats.Contains(seat), fill);
            }

            var mine = s?.MySeat;
            bool showMine = mine != null && mine.Hole.Count >= 2 && s.State != "waiting" && (mine.InHand || mine.Shown);
            _my1.SetVisible(showMine); _my2.SetVisible(showMine);
            if (showMine)
            {
                _my1.ShowCard(mine.Hole[0], true); _my2.ShowCard(mine.Hole[1], true);
                _my1.SetDim(mine.Folded); _my2.SetDim(mine.Folded);
            }

            _sitBack.gameObject.SetActive(mine != null && mine.SitOut);
            DrawActions();
        }

        private static string StateWaiting(PokerState s)
        {
            int seated = 0;
            foreach (var p in s.Players) if (!p.SitOut) seated++;
            return seated < 2 ? "بانتظار لاعبين…" : "الإيد الجاي عم تبلّش…";
        }

        private void DrawActions()
        {
            var s = _st;
            bool my = s != null && s.MyTurn && !_acting;
            _actions.gameObject.SetActive(my);
            if (!my) return;
            var m = s.MySeat;
            double toCall = s.ToCall;
            Ui.Set(Ui.ButtonLabel(_check), toCall <= 0 ? "تمرير" : "متابعة " + Coins.Short(System.Math.Min(toCall, m.Stack)));
            _raiseMin = s.CurBet + System.Math.Max(s.MinRaise, s.Bb);
            _raiseMax = m.Bet + m.Stack;
            _raise.gameObject.SetActive(_raiseMax > _raiseMin && m.Stack > toCall);
            SetActionsInteractable(true);
        }

        private void SetActionsInteractable(bool on)
        {
            _fold.interactable = on; _check.interactable = on; _raise.interactable = on; _allin.interactable = on;
        }

        private void OnCheckCall()
        {
            if (_st == null) return;
            Send(_st.ToCall <= 0 ? "check" : "call", 0);
        }

        private void ToggleRaise()
        {
            if (_raisePanel.gameObject.activeSelf) { _raisePanel.gameObject.SetActive(false); return; }
            _raisePanel.gameObject.SetActive(true);
            _raiseSlider.value = 0;
            _raiseValue = _raiseMin;
            Ui.Set(_raiseAmount, "زيادة لـ " + Coins.Short(_raiseValue));
        }

        private void ShowBuyIn()
        {
            var s = _st;
            if (s == null) return;
            double chips = Api.Profile?.Chips ?? 0;
            _buyMin = s.MinBuy;
            _buyMax = System.Math.Min(s.MaxBuy, chips);
            _buyIn.gameObject.SetActive(true);
            _buyIn.SetAsLastSibling();
            if (_buyMax < _buyMin)
            {
                _buyOk.interactable = false;
                _buySlider.interactable = false;
                _buyAmount.text = Coins.Short(_buyMin);
                Ui.Set(_buyNote, "بدّك عالأقل " + Coins.Short(_buyMin) + " لتقعد هون");
                return;
            }
            _buyOk.interactable = true;
            _buySlider.interactable = _buyMax > _buyMin;
            _buySlider.SetValueWithoutNotify(1);
            _buyValue = Step(_buyMax, 1000, _buyMin, _buyMax);
            _buyAmount.text = Coins.Short(_buyValue);
            Ui.Set(_buyNote, "بين " + Coins.Short(_buyMin) + " و " + Coins.Short(System.Math.Min(s.MaxBuy, chips)));
        }

        private void ShowResult(PokerResult r, int me)
        {
            _winSeats.Clear();
            bool iWon = false;
            var parts = new List<string>();
            foreach (var w in r.Winners)
            {
                _winSeats.Add(w.Seat);
                if (w.Seat == me && me >= 0) iWon = true;
                parts.Add(w.Name + " ربح " + Coins.Short(w.Amount) + (string.IsNullOrEmpty(w.Hand) ? "" : " (" + w.Hand + ")"));
            }
            Ui.Set(_banner, string.Join(" • ", parts));
            _bannerBox.gameObject.SetActive(true);
            _winUntil = Time.unscaledTime + 4.5f;
            if (iWon) Sfx.Play(Sfx.Win);
            else if (me >= 0) Sfx.Play(Sfx.Lose);
        }

        private void DrawTimers()
        {
            if (_st == null || !_st.Live) return;
            int me = _st.Me, n = _seats.Count;
            int seat = _st.Turn;
            if (seat < 0 || seat >= n) return;
            int k = me >= 0 ? (seat - me + n) % n : seat;
            var p = _st.SeatAt(seat);
            if (p == null || _st.LeftMs < 0 || _st.TurnMs <= 0) return;
            float fill = Mathf.Clamp01((_st.LeftMs - (Time.unscaledTime - _stAt) * 1000f) / _st.TurnMs);
            _seats[k].Show(_st, p, p.Me, _winSeats.Contains(seat), fill);
        }

        /// <summary>Rounds an amount to a tidy step inside [min, max].</summary>
        private static double Step(double v, double step, double min, double max)
        {
            if (step <= 0) step = 1;
            double r = System.Math.Round(v / step) * step;
            if (r < min) r = min;
            if (r > max) r = max;
            return r;
        }
    }
}
