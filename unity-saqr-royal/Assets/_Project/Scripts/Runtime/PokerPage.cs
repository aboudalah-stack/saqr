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

        private RectTransform _fxLayer, _emotePanel;
        private Text _handName, _jackpot;
        private RectTransform _potBox;
        private float _nextFx;
        private bool _fxBusy;
        private long _fxLast = -1;
        private PokerState _prev;

        public override void Build(RectTransform root)
        {
            // room, dealer behind the table rail, then the table
            var roomImg = Ui.Image(root, new Color(0.17f, 0.08f, 0.22f), null, false, "Room");
            Ui.UseArt(roomImg, "poker_room");
            var dealer = Ui.Box("Dealer", root, new Vector2(0.5f, 0.5f), new Vector2(0, 400), new Vector2(250, 267));
            var di = dealer.gameObject.AddComponent<Image>();
            if (!Ui.UseArt(di, "poker_dealer")) dealer.gameObject.SetActive(false);
            di.raycastTarget = false;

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
            Ui.Label(logo, Theme.AppName, 54, new Color(1, 1, 1, 0.06f), TextAnchor.MiddleCenter, true).GetComponent<Shadow>().enabled = false;

            for (int i = 0; i < 5; i++) _board[i] = CardView.Create(_table, new Vector2(0.5f, 0.5f), new Vector2(-250 + i * 125, 30), 110);
            var pot = Ui.Box("Pot", _table, new Vector2(0.5f, 0.5f), new Vector2(0, -110), new Vector2(500, 70));
            var pbg = pot.gameObject.AddComponent<Image>();
            pbg.sprite = Ui.Rounded; pbg.type = Image.Type.Sliced; pbg.color = new Color(0.03f, 0.25f, 0.13f, 0.85f);
            var pol = pot.gameObject.AddComponent<Outline>(); pol.effectColor = new Color(0.95f, 0.78f, 0.35f, 0.7f); pol.effectDistance = new Vector2(2, -2);
            _pot = Ui.Label(pot, "", 40, Ui.Gold, TextAnchor.MiddleCenter, true);
            _potBox = pot;
            var jp = Ui.Box("Jackpot", _table, new Vector2(0.5f, 0.5f), new Vector2(0, 140), new Vector2(520, 50));
            _jackpot = Ui.Label(jp, "", 30, new Color(1f, 0.9f, 0.5f), TextAnchor.MiddleCenter, true);
            var status = Ui.Box("Status", _table, new Vector2(0.5f, 0.5f), new Vector2(0, -175), new Vector2(900, 50));
            _status = Ui.Label(status, "", 30, Ui.TextDim);

            _seatLayer = Ui.Fill("Seats", root);

            // my big cards next to my chair
            _my1 = CardView.Create(root, new Vector2(0.5f, 0), new Vector2(-330, 150), 120);
            _my2 = CardView.Create(root, new Vector2(0.5f, 0), new Vector2(-200, 150), 120);
            _my1.transform.localRotation = Quaternion.Euler(0, 0, 6);
            _my2.transform.localRotation = Quaternion.Euler(0, 0, -6);
            var hn = Ui.Box("HandName", root, new Vector2(0.5f, 0), new Vector2(-265, 40), new Vector2(260, 54));
            var hnb = hn.gameObject.AddComponent<Image>();
            hnb.sprite = Ui.Rounded; hnb.type = Image.Type.Sliced; hnb.color = new Color(0, 0, 0, 0.7f);
            _handName = Ui.Label(hn, "", 30, Ui.Gold, TextAnchor.MiddleCenter, true);

            // top bar
            IconButton(root, "tx_ic_back", new Vector2(0, 1), new Vector2(70, -60), 96, "<", Leave);
            var tb = Ui.Box("TitleBar", root, new Vector2(0, 1), new Vector2(420, -60), new Vector2(560, 84));
            var tbi = tb.gameObject.AddComponent<Image>();
            tbi.sprite = Ui.Rounded; tbi.type = Image.Type.Sliced; tbi.color = new Color(0.10f, 0.11f, 0.15f, 0.85f);
            var wifi = Ui.Box("Wifi", tb, new Vector2(1, 0.5f), new Vector2(-45, 0), new Vector2(64, 64));
            var wi = wifi.gameObject.AddComponent<Image>(); if (!Ui.UseArt(wi, "tx_ic_wifi")) wifi.gameObject.SetActive(false);
            var title = Ui.Box("Title", tb, new Vector2(0.5f, 0.5f), new Vector2(-30, 0), new Vector2(470, 70));
            _title = Ui.Label(title, "", 32, Ui.Text, TextAnchor.MiddleCenter, true);
            IconButton(root, "tx_ic_chat", new Vector2(1, 1), new Vector2(-70, -60), 96, "…", ToggleEmotes);
            IconButton(root, "tx_ic_gift", new Vector2(1, 1), new Vector2(-180, -60), 96, "G", () => App.Toast("الهدايا قريباً"));
            IconButton(root, "tx_ic_settings", new Vector2(1, 1), new Vector2(-290, -60), 96, "S", () => { Sfx.Muted = !Sfx.Muted; App.Toast(Sfx.Muted ? "الصوت مسكّر" : "الصوت شغّال"); });
            var bal = BalanceLabel.Create(root, new Vector2(1, 1), new Vector2(-530, -60), null);
            ((RectTransform)bal.transform).localScale = new Vector3(0.85f, 0.85f, 1);
            _sitBack = Ui.Button(root, "ارجع عالطاولة", new Vector2(0.5f, 0.5f), new Vector2(0, 170), new Vector2(320, 80), SitBack, Ui.Style.Green, 32);

            // result banner
            _bannerBox = Ui.Box("Banner", root, new Vector2(0.5f, 0.5f), new Vector2(0, 260), new Vector2(1100, 90));
            var bb = _bannerBox.gameObject.AddComponent<Image>();
            bb.sprite = Ui.Rounded; bb.type = Image.Type.Sliced; bb.color = new Color(0.20f, 0.08f, 0.30f, 0.92f);
            _banner = Ui.Label(_bannerBox, "", 38, Ui.Gold, TextAnchor.MiddleCenter, true);
            _bannerBox.gameObject.SetActive(false);

            // bottom left: chat and gifts
            IconButton(root, "tx_ic_chat", new Vector2(0, 0), new Vector2(70, 65), 96, "…", ToggleEmotes);
            var gift = Ui.Box("Gifts", root, new Vector2(0, 0), new Vector2(285, 65), new Vector2(270, 100));
            var gi = gift.gameObject.AddComponent<Image>();
            if (!Ui.UseArt(gi, "tx_gift_btn")) { gi.sprite = Ui.Rounded; gi.type = Image.Type.Sliced; gi.color = new Color(0.15f, 0.17f, 0.22f); }
            Ui.Label(Ui.Box("T", gift, new Vector2(0.5f, 0.5f), new Vector2(40, 0), new Vector2(160, 70)), "هدايا", 40, Color.white, TextAnchor.MiddleCenter, true);
            Ui.Tap(gift, () => App.Toast("الهدايا قريباً"));

            BuildActions(root);
            BuildEmotes(root);
            _fxLayer = Ui.Fill("FxLayer", root);
            BuildBuyIn(root);
        }

        private static void IconButton(RectTransform root, string art, Vector2 anchor, Vector2 pos, float size, string mark, System.Action onClick)
        {
            var rt = Ui.Box(art, root, anchor, pos, new Vector2(size, size));
            var img = rt.gameObject.AddComponent<Image>();
            if (!Ui.UseArt(img, art)) { img.sprite = Ui.Rounded; img.type = Image.Type.Sliced; img.color = new Color(0.15f, 0.17f, 0.22f); Ui.Label(rt, mark, (int)(size * 0.45f), Color.white, TextAnchor.MiddleCenter, true); }
            Ui.Tap(rt, onClick);
        }

        private void BuildActions(RectTransform root)
        {
            // bottom right, like the reference: انسحاب (gold), تحقق / مجاراة (red), رفع (green), أول إن (gold)
            _actions = Ui.Box("Actions", root, new Vector2(1, 0), new Vector2(-490, 70), new Vector2(960, 120));
            _fold = Ui.Button(_actions, "انسحاب", new Vector2(0, 0.5f), new Vector2(115, 0), new Vector2(220, 104), () => Send("fold", 0), Ui.Style.Gold, 38);
            _check = Ui.Button(_actions, "تحقق / تمرير", new Vector2(0, 0.5f), new Vector2(355, 0), new Vector2(250, 104), OnCheckCall, Ui.Style.Red, 34);
            _allin = Ui.Button(_actions, "أول إن", new Vector2(0, 0.5f), new Vector2(600, 0), new Vector2(230, 104), () => Send("allin", 0), Ui.Style.Gold, 38);
            _raise = Ui.Button(_actions, "رفع", new Vector2(0, 0.5f), new Vector2(835, 0), new Vector2(230, 104), ToggleRaise, Ui.Style.Green, 40);

            _raisePanel = Ui.Frame(root, "Raise", new Vector2(1, 0), new Vector2(-400, 320), new Vector2(780, 270));
            string[] quick = { "الأقل", "نص المجموع", "المجموع", "كل شي" };
            float[] frac = { 0f, 0.5f, 1f, -1f };
            for (int i = 0; i < quick.Length; i++)
            {
                float f = frac[i];
                Ui.Button(_raisePanel, quick[i], new Vector2(0.5f, 0), new Vector2(-285 + i * 190, 55), new Vector2(180, 70), () => QuickRaise(f), Ui.Style.Dark, 26);
            }
            var amt = Ui.Box("Amount", _raisePanel, new Vector2(0.5f, 1), new Vector2(0, -40), new Vector2(700, 60));
            _raiseAmount = Ui.Label(amt, "", 40, Ui.Gold, TextAnchor.MiddleCenter, true);
            _raiseSlider = Ui.Slider(_raisePanel, new Vector2(0.5f, 0.5f), new Vector2(-100, 10), new Vector2(500, 60), v =>
            {
                _raiseValue = Step(_raiseMin + (_raiseMax - _raiseMin) * v, _st != null ? _st.Bb : 1, _raiseMin, _raiseMax);
                Ui.Set(_raiseAmount, "زيادة لـ " + Coins.Short(_raiseValue));
            });
            Ui.Button(_raisePanel, "أكّد", new Vector2(1, 0.5f), new Vector2(-95, 10), new Vector2(160, 84), () => { if (_raiseValue >= _raiseMax) Send("allin", 0); else Send("raise", _raiseValue); }, Ui.Style.Green, 36);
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
            _st = null; _prev = null; _lastHand = -1; _resultHand = -1; _lastBoard = 0; _wasMyTurn = false; _fails = 0; _leaving = false;
            _fxLast = -1; _nextFx = 0;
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
            _emotePanel.gameObject.SetActive(false);
            Ui.Clear(_fxLayer);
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
            if (_code != null && !_fxBusy && !_leaving && Time.unscaledTime >= _nextFx) PollFx();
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
            Animate(_st, s);
            _prev = _st;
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
                PotToWinners(s.Result);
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
                // keep the top of the table free for the dealer: squeeze the seats into a gap-less arc
                float t = k * 360f / n;
                const float half = 150f;
                t = t <= 180f ? t * half / 180f : 360f - (360f - t) * half / 180f;
                float ang = (-90f + t) * Mathf.Deg2Rad;
                var pos = new Vector2(Mathf.Cos(ang) * 820f, Mathf.Sin(ang) * 390f + 10f);
                var toward = -pos.normalized * 170f;
                toward.y = Mathf.Clamp(toward.y, -150, 150);
                _seats.Add(PokerSeatView.Create(_seatLayer, pos, toward, OnEmptySeat, OnAvatar));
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
            if (s != null) Ui.Set(_pot, "POT: " + s.Pot.ToString("#,0", System.Globalization.CultureInfo.InvariantCulture));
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

            _handName.transform.parent.gameObject.SetActive(showMine && !mine.Folded);
            if (showMine)
            {
                var all = new List<Card>(mine.Hole);
                all.AddRange(s.Board);
                Ui.Set(_handName, PokerHand.Name(all));
            }
            _jackpot.gameObject.SetActive(s != null && s.JackpotPool > 0);
            if (s != null && s.JackpotPool > 0) Ui.Set(_jackpot, "الجاكبوت " + Coins.Short(s.JackpotPool));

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
            Ui.Set(Ui.ButtonLabel(_check), toCall <= 0 ? "تحقق / تمرير" : "مجاراة " + Coins.Short(System.Math.Min(toCall, m.Stack)));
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

        // ---------------------------------------------------------------- chips moving

        private PokerSeatView ViewOf(PokerState s, int seat)
        {
            int n = _seats.Count;
            if (seat < 0 || seat >= n) return null;
            int me = s?.Me ?? -1;
            return _seats[me >= 0 ? (seat - me + n) % n : seat];
        }

        /// <summary>Chips go from a player to the table when they bet, and from the bets to the pot when a street ends.</summary>
        private void Animate(PokerState old, PokerState now)
        {
            if (old == null || now == null || old.HandNo != now.HandNo || old.Me != now.Me) return;
            bool collected = now.Board.Count > old.Board.Count || (old.Live && !now.Live);
            var pot = _potBox.position;
            foreach (var p in now.Players)
            {
                var o = old.SeatAt(p.Seat);
                var v = ViewOf(now, p.Seat);
                if (o == null || v == null) continue;
                if (p.Bet > o.Bet) Fx.FlyChip(_fxLayer, v.AvatarPos, v.BetPos, p.Bet - o.Bet);
                else if (collected && o.Bet > 0) Fx.FlyChip(_fxLayer, v.BetPos, pot, o.Bet, 0, 0.5f);
            }
        }

        private void PotToWinners(PokerResult r)
        {
            var pot = _potBox.position;
            int i = 0;
            foreach (var w in r.Winners)
            {
                var v = ViewOf(_st, w.Seat);
                if (v == null) continue;
                for (int k = 0; k < 4; k++) Fx.FlyChip(_fxLayer, pot, v.AvatarPos, w.Amount, 0.25f + i * 0.15f + k * 0.07f, 0.6f);
                i++;
            }
        }

        // ---------------------------------------------------------------- raise shortcuts

        private void QuickRaise(float frac)
        {
            if (_st == null) return;
            double v = frac < 0 ? _raiseMax : frac == 0 ? _raiseMin : _st.CurBet + System.Math.Max(_st.MinRaise, _st.Pot * frac);
            v = Step(v, _st.Bb > 0 ? _st.Bb : 1, _raiseMin, _raiseMax);
            if (frac < 0) v = _raiseMax;
            _raiseSlider.SetValueWithoutNotify(_raiseMax > _raiseMin ? (float)((v - _raiseMin) / (_raiseMax - _raiseMin)) : 1f);
            _raiseValue = v;
            Ui.Set(_raiseAmount, v >= _raiseMax ? "كل شي " + Coins.Short(v) : "زيادة لـ " + Coins.Short(v));
        }

        // ---------------------------------------------------------------- quick messages and player cards

        private void BuildEmotes(RectTransform root)
        {
            // 12 stickers (stk_01..stk_12), sent as e0..e11
            _emotePanel = Ui.Frame(root, "Emotes", new Vector2(0, 0), new Vector2(520, 330), new Vector2(980, 380));
            for (int i = 0; i < StickerCount; i++)
            {
                int idx = i;
                int col = i % 6, row = i / 6;
                var cell = Ui.Box("Sticker" + i, _emotePanel, new Vector2(0, 1), new Vector2(95 + col * 158, -100 - row * 172), new Vector2(150, 150));
                var img = cell.gameObject.AddComponent<Image>();
                var sp = Sticker(i);
                if (sp != null) { img.sprite = sp; img.preserveAspect = true; }
                else { img.sprite = Ui.Rounded; img.color = new Color(0.2f, 0.2f, 0.3f); Ui.Label(cell, Theme.Emotes[i], 26, Color.white); }
                Ui.Tap(cell, () => SendEmote(idx));
            }
            _emotePanel.gameObject.SetActive(false);
        }

        private void ToggleEmotes()
        {
            bool on = !_emotePanel.gameObject.activeSelf;
            _emotePanel.gameObject.SetActive(on);
            if (on) _emotePanel.SetAsLastSibling();
        }

        private void SendEmote(int i)
        {
            _emotePanel.gameObject.SetActive(false);
            if (_st == null || _st.Me < 0) { App.Toast("اقعد عالطاولة لتبعت رسائل"); return; }
            var a = Args("p_code", _code);
            a["p_kind"] = "emote";
            a["p_item"] = "e" + i;
            a["p_to"] = null;
            a["p_count"] = 1;
            App.Run(async () =>
            {
                var d = MiniJson.Obj(await Api.Rpc("pt_fx_send", a));
                if (MiniJson.Get(d, "id") is double id) _shownFx.Add((long)id);
                ShowEmote(_st.Me, i);
            });
        }

        private readonly HashSet<long> _shownFx = new HashSet<long>();

        private async void PollFx()
        {
            _fxBusy = true;
            _nextFx = Time.unscaledTime + 1.5f;
            try
            {
                var a = Args("p_code", _code);
                a["p_after"] = _fxLast;
                var list = new List<TableFx>();
                bool first = _fxLast < 0;
                _fxLast = TableFx.ParseSince(await Api.Rpc("pt_fx_since", a), list, _fxLast);
                if (first || App.Current != this) return;
                foreach (var f in list)
                {
                    if (!_shownFx.Add(f.Id)) continue;
                    if (f.EmoteIndex >= 0) ShowEmote(f.From, f.EmoteIndex);
                }
            }
            catch (System.Exception) { }
            finally { _fxBusy = false; }
        }

        private const int StickerCount = 12;
        private static Sprite Sticker(int i) => Theme.Art("stk_" + (i + 1).ToString("00"));

        private void ShowEmote(int seat, int index)
        {
            var e = Theme.Emotes;
            if (index < 0 || index >= e.Length) return;
            var v = ViewOf(_st, seat);
            if (v == null) return;
            var sp = index < StickerCount ? Sticker(index) : null;
            if (sp != null)
            {
                var b = Ui.Box("Sticker", _fxLayer, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(190, 190));
                b.position = v.AvatarPos + new Vector3(70, 120, 0) * _fxLayer.lossyScale.y;
                var bi = b.gameObject.AddComponent<Image>(); bi.sprite = sp; bi.preserveAspect = true; bi.raycastTarget = false;
                PopShow.Show(b.gameObject, 2.2f);
                Object.Destroy(b.gameObject, 3.2f);
                return;
            }
            Fx.Bubble(_fxLayer, v.AvatarPos + new Vector3(0, 110, 0) * _fxLayer.lossyScale.y, e[index], new Color(0.45f, 0.15f, 0.65f, 0.95f));
        }

        private void OnAvatar(int seat)
        {
            var p = _st?.SeatAt(seat);
            if (p == null) return;
            if (p.Bot || string.IsNullOrEmpty(p.Uid)) { App.Toast(p.Name); return; }
            PlayerCardView.Show(p.Uid);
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
