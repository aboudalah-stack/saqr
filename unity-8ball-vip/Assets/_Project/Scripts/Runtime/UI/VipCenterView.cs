using System;
using System.Collections.Generic;
using PoolVip.Core;
using PoolVip.Core.Online;
using UnityEngine;
using UnityEngine.UI;

namespace PoolVip.Game
{
    /// <summary>
    /// The VIP centre: profile with VIP progress, the cue shop, the daily gift and wheel, and the hall of fame.
    /// It only draws and raises events; VipCenter talks to the Saqr server.
    /// </summary>
    public sealed class VipCenterView : MonoBehaviour
    {
        public enum Tab { Profile, Cues, Daily, Ranking }

        public event Action<Tab> TabOpened;
        public event Action Closed;
        public event Action SignIn;
        public event Action<string> CueSelected;
        public event Action ClaimDaily;
        public event Action Spin;
        public event Action<string> RankingKind;

        private Canvas _canvas;
        private RectTransform _content;
        private Text _status;
        private readonly Button[] _tabs = new Button[4];
        private Tab _tab;

        // Wheel animation
        private RectTransform _wheel;
        private float _wheelFrom, _wheelTo, _wheelTime = -1f;
        private const float WheelSeconds = 3.6f;
        private Action _wheelDone;

        public Tab Current => _tab;
        public bool Visible => _canvas.gameObject.activeSelf;
        public bool Spinning => _wheelTime >= 0f;

        public static VipCenterView Build()
        {
            UIFactory.EnsureEventSystem();
            var canvas = UIFactory.CreateCanvas("VipCenter", 30);
            var view = canvas.gameObject.AddComponent<VipCenterView>();
            view._canvas = canvas;
            view.BuildLayout();
            canvas.gameObject.SetActive(false);
            return view;
        }

        private void BuildLayout()
        {
            Transform root = _canvas.transform;
            UIFactory.Image(root, "Backdrop", new Color(0, 0, 0, 0.75f), null, true);
            var panel = UIFactory.GoldPanel(root, "Panel", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -10), new Vector2(1640, 960));
            string[] names = { "PROFILE", "CUES", "DAILY", "RANKING" };
            for (int i = 0; i < 4; i++)
            {
                var tab = (Tab)i;
                _tabs[i] = UIFactory.Button(panel, names[i], new Vector2(0.5f, 1), new Vector2(-480 + i * 300, -60), new Vector2(280, 80),
                    () => { SoundBank.Instance?.PlayTap(); Open(tab); }, false, 34);
            }
            UIFactory.Button(panel, "X", new Vector2(1, 1), new Vector2(-60, -60), new Vector2(80, 80), () => { SoundBank.Instance?.PlayTap(); Closed?.Invoke(); }, false, 40);
            _content = UIFactory.Rect("Content", panel, Vector2.zero, Vector2.one, new Vector2(40, 90), new Vector2(-40, -120));
            var st = UIFactory.Anchored("Status", panel, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 45), new Vector2(1500, 50));
            _status = UIFactory.Label(st, "", 32, UIFactory.GoldBright);
        }

        public void SetVisible(bool v) => _canvas.gameObject.SetActive(v);

        public void Open(Tab tab)
        {
            _tab = tab;
            _wheelTime = -1f;
            _wheel = null;
            for (int i = 0; i < 4; i++)
            {
                var img = _tabs[i].targetGraphic as Image;
                if (img != null) img.color = i == (int)tab ? UIFactory.GoldBright : new Color(0.35f, 0.3f, 0.2f);
            }
            Clear();
            SetStatus("");
            TabOpened?.Invoke(tab);
        }

        public void SetStatus(string text) => _status.text = text == null ? "" : ArabicText.Fix(text);

        private void Clear()
        {
            for (int i = _content.childCount - 1; i >= 0; i--) Destroy(_content.GetChild(i).gameObject);
        }

        private Text Line(string text, Vector2 pos, Vector2 size, int fontSize, Color color, TextAnchor align = TextAnchor.MiddleLeft, FontStyle style = FontStyle.Normal)
        {
            var rt = UIFactory.Anchored("Line", _content, new Vector2(0.5f, 1), new Vector2(0.5f, 1), pos, size);
            return UIFactory.Label(rt, text, fontSize, color, align, style);
        }

        // ------------------------------------------------------------------ pages

        public void ShowLoading() { Clear(); Line("Loading...", new Vector2(0, -300), new Vector2(800, 80), 40, UIFactory.TextLight, TextAnchor.MiddleCenter); }

        public void ShowSignInNeeded()
        {
            Clear();
            Line("Sign in with your Saqr account to see this page", new Vector2(0, -250), new Vector2(1400, 80), 40, UIFactory.TextLight, TextAnchor.MiddleCenter);
            UIFactory.Button(_content, "SIGN IN", new Vector2(0.5f, 1), new Vector2(0, -400), new Vector2(500, 110), () => SignIn?.Invoke(), true, 44);
        }

        public void ShowProfile(SaqrProfile p, SaqrCard c)
        {
            Clear();
            string name = ArabicText.Fix(string.IsNullOrEmpty(c?.Name) ? p?.Name ?? "Player" : c.Name);
            int vip = c?.Vip ?? p?.Vip ?? 0;
            Line(name, new Vector2(0, -20), new Vector2(1400, 90), 64, UIFactory.GoldBright, TextAnchor.MiddleCenter, FontStyle.Bold);
            Line("ID " + (c?.Code ?? p?.Code ?? ""), new Vector2(0, -105), new Vector2(1400, 50), 30, UIFactory.TextLight, TextAnchor.MiddleCenter);

            // VIP badge and progress to the next level
            Line("VIP " + vip, new Vector2(-520, -190), new Vector2(300, 80), 56, UIFactory.GoldBright, TextAnchor.MiddleCenter, FontStyle.Bold);
            double points = p?.VipPoints ?? 0;
            var barRt = UIFactory.Anchored("VipBar", _content, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(150, -205), new Vector2(900, 36));
            UIFactory.Image(barRt, "Back", new Color(1, 1, 1, 0.1f), UIFactory.Rounded);
            var fill = UIFactory.Image(barRt, "Fill", UIFactory.Gold, UIFactory.Rounded);
            var frt = (RectTransform)fill.transform;
            frt.anchorMax = new Vector2(Mathf.Max(0.02f, (float)SaqrVip.Progress(vip, points)), 1);
            string next = vip >= SaqrVip.Max ? "Top VIP level" : OnlineLobbyView.Coins(points) + " / " + OnlineLobbyView.Coins(SaqrVip.Need[vip + 1]) + " points to VIP " + (vip + 1);
            Line(next, new Vector2(150, -245), new Vector2(900, 44), 28, UIFactory.TextLight, TextAnchor.MiddleCenter);

            var stats = new List<(string, string)>
            {
                ("COINS", OnlineLobbyView.Coins(c?.Chips ?? p?.Chips ?? 0)),
                ("LEVEL", (c?.Level ?? p?.Level ?? 1).ToString()),
                ("GAMES", (c?.Rounds ?? 0).ToString()),
                ("WINS", c == null || c.Rounds == 0 ? "0" : c.Wins + "  (" + Mathf.RoundToInt(100f * c.Wins / c.Rounds) + "%)"),
                ("BEST WIN", OnlineLobbyView.Coins(c?.Best ?? 0)),
                ("RICHEST RANK", c == null || c.Rank == 0 ? "-" : "#" + c.Rank),
                ("LIKES", (c?.Likes ?? 0).ToString()),
                ("FRIENDS", (c?.Friends ?? 0).ToString()),
            };
            for (int i = 0; i < stats.Count; i++)
            {
                float x = (i % 4) * 370 - 555, y = -340 - (i / 4) * 190;
                var box = UIFactory.GoldPanel(_content, "Stat", new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(x, y), new Vector2(340, 160), false);
                UIFactory.Label(UIFactory.Anchored("K", box, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -15), new Vector2(320, 44)), stats[i].Item1, 26, UIFactory.Gold);
                UIFactory.Label(UIFactory.Anchored("V", box, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 20), new Vector2(320, 80)), stats[i].Item2, 46, UIFactory.TextLight, TextAnchor.MiddleCenter, FontStyle.Bold);
            }
            Line("Saqr games count towards your level and VIP points", new Vector2(0, -720), new Vector2(1400, 44), 26, new Color(1, 1, 1, 0.5f), TextAnchor.MiddleCenter);
        }

        public void ShowCues(string selected, int vip, int level, bool signedIn)
        {
            Clear();
            var all = CueCatalog.All;
            for (int i = 0; i < all.Length; i++)
            {
                var cue = all[i];
                float x = (i % 4) * 380 - 570, y = -10 - (i / 4) * 330;
                var card = UIFactory.GoldPanel(_content, "Cue", new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(x, y), new Vector2(350, 310), false);
                DrawCue(card, cue);
                UIFactory.Label(UIFactory.Anchored("N", card, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -110), new Vector2(330, 50)), cue.Name, 32, UIFactory.GoldBright, TextAnchor.MiddleCenter, FontStyle.Bold);
                UIFactory.Label(UIFactory.Anchored("R", card, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -155), new Vector2(330, 40)), CueCatalog.Requirement(cue), 26, UIFactory.TextLight);
                bool unlocked = cue.Unlocked(vip, level);
                bool isSel = cue.Id == selected;
                string label = isSel ? "IN USE" : unlocked ? "USE" : "LOCKED";
                string id = cue.Id;
                var b = UIFactory.Button(card, label, new Vector2(0.5f, 0), new Vector2(0, 55), new Vector2(260, 80), () => { SoundBank.Instance?.PlayTap(); CueSelected?.Invoke(id); }, unlocked && !isSel, 32);
                b.interactable = unlocked && !isSel;
            }
            Line(signedIn ? "Cues unlock with your Saqr VIP level and player level. They change the look only."
                          : "Sign in from PLAY ONLINE to unlock cues with your Saqr VIP level.",
                new Vector2(0, -690), new Vector2(1500, 44), 26, new Color(1, 1, 1, 0.55f), TextAnchor.MiddleCenter);
        }

        private static void DrawCue(RectTransform card, CueStyle c)
        {
            var bar = UIFactory.Anchored("CueArt", card, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -50), new Vector2(310, 26));
            // tip | shaft | ring | forearm | ring | wrap | ring | butt
            var parts = new (float w, float[] col)[] { (0.03f, c.Tip), (0.42f, c.Shaft), (0.02f, c.Rings), (0.2f, c.Forearm), (0.015f, c.Rings), (0.17f, c.Wrap), (0.015f, c.Rings), (0.13f, c.Butt) };
            float x = 0f;
            foreach (var (w, col) in parts)
            {
                var img = UIFactory.Image(bar, "Part", new Color(col[0], col[1], col[2]));
                var rt = (RectTransform)img.transform;
                rt.anchorMin = new Vector2(x, 0.35f - 0.35f * x);
                rt.anchorMax = new Vector2(x + w, 0.65f + 0.35f * x);
                x += w;
            }
        }

        public void ShowDaily(SaqrProfile p, long nowMs)
        {
            Clear();
            // Daily gift
            var gift = UIFactory.GoldPanel(_content, "Gift", new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(-480, -30), new Vector2(560, 620), false);
            UIFactory.Label(UIFactory.Anchored("T", gift, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -40), new Vector2(520, 70)), "DAILY GIFT", 48, UIFactory.GoldBright, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIFactory.Label(UIFactory.Anchored("A", gift, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 60), new Vector2(520, 120)), "200K", 110, UIFactory.GoldBright, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIFactory.Label(UIFactory.Anchored("S", gift, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -30), new Vector2(520, 50)), "coins every 20 hours", 30, UIFactory.TextLight);
            long next = p?.NextDaily ?? 0;
            bool ready = next == 0 || next <= nowMs;
            string label = ready ? "CLAIM" : "IN " + Wait(next - nowMs);
            var claim = UIFactory.Button(gift, label, new Vector2(0.5f, 0), new Vector2(0, 90), new Vector2(380, 110), () => ClaimDaily?.Invoke(), ready, 44);
            claim.interactable = ready;

            // Wheel
            var holder = UIFactory.Anchored("WheelHolder", _content, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(330, -40), new Vector2(560, 560));
            _wheel = UIFactory.Anchored("Wheel", holder, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(540, 540));
            var rim = UIFactory.Image(_wheel, "Rim", UIFactory.Gold, UIFactory.CircleSprite);
            int n = SaqrWheel.Prizes.Length;
            for (int i = 0; i < n; i++)
            {
                var seg = UIFactory.Image(_wheel, "Seg" + i, i % 2 == 0 ? new Color(0.08f, 0.08f, 0.09f) : new Color(0.45f, 0.33f, 0.08f), UIFactory.CircleSprite);
                seg.type = Image.Type.Filled;
                seg.fillMethod = Image.FillMethod.Radial360;
                seg.fillOrigin = 2; // top
                seg.fillAmount = 1f / n;
                var srt = (RectTransform)seg.transform;
                srt.offsetMin = new Vector2(10, 10);
                srt.offsetMax = new Vector2(-10, -10);
                srt.localRotation = Quaternion.Euler(0, 0, -i * 360f / n);

                // label in the middle of the segment, reading outwards
                var lab = UIFactory.Anchored("L" + i, _wheel, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(180, 40));
                float mid = -(i + 0.5f) * 360f / n;
                lab.localRotation = Quaternion.Euler(0, 0, mid + 90f);
                lab.anchoredPosition = Quaternion.Euler(0, 0, mid) * new Vector2(0, 175);
                UIFactory.Label(lab, i == 1 ? "5 KICKS" : OnlineLobbyView.Coins(SaqrWheel.Prizes[i]), 26, UIFactory.GoldBright, TextAnchor.MiddleCenter, FontStyle.Bold);
            }
            var hub = UIFactory.Anchored("Hub", _wheel, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(90, 90));
            UIFactory.Image(hub, "HubImg", UIFactory.GoldBright, UIFactory.CircleSprite);
            var pointer = UIFactory.Anchored("Pointer", holder, new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0, 0), new Vector2(50, 50));
            var pimg = UIFactory.Image(pointer, "P", UIFactory.GoldBright, UIFactory.Rounded);
            pointer.localRotation = Quaternion.Euler(0, 0, 45);
            int vip = p?.Vip ?? 0;
            Line("3 spins a day  ·  VIP " + vip + " pays x" + SaqrVip.WheelMult[Mathf.Clamp(vip, 0, SaqrVip.Max)].ToString("0.0"),
                new Vector2(330, -615), new Vector2(700, 44), 28, UIFactory.TextLight, TextAnchor.MiddleCenter);
            UIFactory.Button(_content, "SPIN", new Vector2(0.5f, 1), new Vector2(330, -700), new Vector2(340, 100), () => { if (!Spinning) Spin?.Invoke(); }, true, 46);
            _ = rim; _ = pimg;
        }

        private static string Wait(long ms)
        {
            if (ms < 0) ms = 0;
            long m = ms / 60000;
            return m >= 60 ? (m / 60) + "h " + (m % 60) + "m" : m + "m";
        }

        /// <summary>Spins the wheel to land on a segment, then calls back.</summary>
        public void SpinTo(int segment, Action done)
        {
            if (_wheel == null) { done?.Invoke(); return; }
            int n = SaqrWheel.Prizes.Length;
            float current = _wheel.localEulerAngles.z;
            // Segment i is centred at -(i + 0.5) * 360/n; bring it under the pointer at the top.
            float target = (segment + 0.5f) * 360f / n + UnityEngine.Random.Range(-10f, 10f);
            float delta = Mathf.Repeat(target - current, 360f) + 360f * 5;
            _wheelFrom = current;
            _wheelTo = current + delta;
            _wheelTime = 0f;
            _wheelDone = done;
        }

        private void Update()
        {
            if (_wheelTime < 0f || _wheel == null) return;
            _wheelTime += Time.deltaTime;
            float t = Mathf.Clamp01(_wheelTime / WheelSeconds);
            float ease = 1f - Mathf.Pow(1f - t, 3f);
            _wheel.localRotation = Quaternion.Euler(0, 0, Mathf.Lerp(_wheelFrom, _wheelTo, ease));
            if (t >= 1f)
            {
                _wheelTime = -1f;
                var d = _wheelDone;
                _wheelDone = null;
                d?.Invoke();
            }
        }

        public void ShowRanking(SaqrLeaderboard b, string kind)
        {
            Clear();
            UIFactory.Button(_content, "RICHEST", new Vector2(0.5f, 1), new Vector2(-170, -10), new Vector2(300, 76), () => RankingKind?.Invoke("wealth"), kind == "wealth", 32);
            UIFactory.Button(_content, "TOP LEVEL", new Vector2(0.5f, 1), new Vector2(170, -10), new Vector2(300, 76), () => RankingKind?.Invoke("level"), kind == "level", 32);
            if (b == null) return;
            int rows = Mathf.Min(10, b.Top.Count);
            for (int i = 0; i < rows; i++)
            {
                var r = b.Top[i];
                float y = -80 - i * 56;
                Color col = r.Me ? UIFactory.GoldBright : UIFactory.TextLight;
                Line("#" + r.Rank, new Vector2(-560, y), new Vector2(160, 54), 34, r.Rank <= 3 ? UIFactory.GoldBright : col, TextAnchor.MiddleLeft, FontStyle.Bold);
                Line(ArabicText.Fix(r.Name) + (r.Vip > 0 ? "   VIP " + r.Vip : ""), new Vector2(-60, y), new Vector2(800, 54), 34, col, TextAnchor.MiddleLeft);
                Line(kind == "level" ? "Lv " + (long)r.Value : OnlineLobbyView.Coins(r.Value), new Vector2(560, y), new Vector2(300, 54), 34, col, TextAnchor.MiddleRight, FontStyle.Bold);
            }
            string mine = b.MyRank > 0 ? "Your rank: #" + b.MyRank + " of " + b.Total + "   ·   " + (kind == "level" ? "Lv " + (long)b.MyValue : OnlineLobbyView.Coins(b.MyValue)) : "";
            Line(mine, new Vector2(0, -660), new Vector2(1400, 56), 36, UIFactory.GoldBright, TextAnchor.MiddleCenter, FontStyle.Bold);
        }
    }
}
