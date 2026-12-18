using System;
using System.Collections.Generic;
using PoolVip.Core.Online;
using UnityEngine;
using UnityEngine.UI;

namespace PoolVip.Game
{
    /// <summary>
    /// Online screens: sign-in with the Saqr account, quick match by stake, private rooms with a code,
    /// and the waiting room. It only raises events; OnlineMatch talks to the server.
    /// </summary>
    public sealed class OnlineLobbyView : MonoBehaviour
    {
        public event Action Guest;
        public event Action<string> Provider;   // "facebook" | "google"
        public event Action SignOut;
        public event Action<long> QuickMatch;
        public event Action<long> CreateRoom;
        public event Action<string> JoinCode;
        public event Action StartNow;
        public event Action LeaveRoom;
        public event Action Back;

        private Canvas _canvas;
        private RectTransform _signIn, _lobby, _waiting;
        private Text _account, _status, _roomTitle, _roomCode, _roomSeats, _roomInfo;
        private InputField _code;
        private Button _start;
        private readonly List<Button> _stakeButtons = new List<Button>();
        private readonly List<Button> _all = new List<Button>();
        private int _stakeIndex;

        public long Stake => SaqrMap.Stakes[_stakeIndex];

        public static OnlineLobbyView Build()
        {
            UIFactory.EnsureEventSystem();
            var canvas = UIFactory.CreateCanvas("OnlineLobby", 25);
            var view = canvas.gameObject.AddComponent<OnlineLobbyView>();
            view._canvas = canvas;
            view.BuildLayout();
            view.SetVisible(false);
            return view;
        }

        private void BuildLayout()
        {
            Transform root = _canvas.transform;
            UIFactory.Image(root, "Backdrop", new Color(0, 0, 0, 0.7f), null, true);

            var title = UIFactory.Anchored("Title", root, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -50), new Vector2(1400, 120));
            UIFactory.Label(title, "ONLINE  ·  SAQR", 84, UIFactory.GoldBright, TextAnchor.MiddleCenter, FontStyle.Bold);
            var acc = UIFactory.Anchored("Account", root, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -170), new Vector2(1400, 60));
            _account = UIFactory.Label(acc, "", 36, UIFactory.TextLight);
            var st = UIFactory.Anchored("Status", root, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 130), new Vector2(1600, 60));
            _status = UIFactory.Label(st, "", 34, UIFactory.GoldBright);
            Add(UIFactory.Button(root, "BACK", new Vector2(0, 1), new Vector2(130, -70), new Vector2(200, 90), () => Back?.Invoke(), false, 36));

            // Sign-in
            _signIn = UIFactory.Rect("SignIn", root, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var note = UIFactory.Anchored("Note", _signIn, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 230), new Vector2(1400, 70));
            UIFactory.Label(note, "Sign in with your Saqr account: same coins as the Saqr app", 36, UIFactory.TextLight);
            Add(UIFactory.Button(_signIn, "PLAY AS GUEST", new Vector2(0.5f, 0.5f), new Vector2(0, 100), new Vector2(760, 120), () => Guest?.Invoke(), true, 46));
            Add(UIFactory.Button(_signIn, "FACEBOOK", new Vector2(0.5f, 0.5f), new Vector2(-195, -50), new Vector2(370, 110), () => Provider?.Invoke("facebook"), false, 40));
            Add(UIFactory.Button(_signIn, "GOOGLE", new Vector2(0.5f, 0.5f), new Vector2(195, -50), new Vector2(370, 110), () => Provider?.Invoke("google"), false, 40));

            // Lobby
            _lobby = UIFactory.Rect("Lobby", root, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var stakeLbl = UIFactory.Anchored("StakeLabel", _lobby, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 270), new Vector2(1000, 60));
            UIFactory.Label(stakeLbl, "STAKE  (winner takes double)", 34, UIFactory.TextLight);
            for (int i = 0; i < SaqrMap.Stakes.Length; i++)
            {
                int idx = i;
                var b = UIFactory.Button(_lobby, Short(SaqrMap.Stakes[i]), new Vector2(0.5f, 0.5f), new Vector2(-475 + i * 190, 190), new Vector2(175, 80),
                    () => SelectStake(idx), false, 34);
                _stakeButtons.Add(b);
                Add(b);
            }
            Add(UIFactory.Button(_lobby, "QUICK MATCH", new Vector2(0.5f, 0.5f), new Vector2(0, 60), new Vector2(760, 120), () => QuickMatch?.Invoke(Stake), true, 48));
            Add(UIFactory.Button(_lobby, "CREATE PRIVATE ROOM", new Vector2(0.5f, 0.5f), new Vector2(0, -80), new Vector2(760, 110), () => CreateRoom?.Invoke(Stake), false, 42));
            _code = CodeField(_lobby, new Vector2(-150, -220));
            Add(UIFactory.Button(_lobby, "JOIN", new Vector2(0.5f, 0.5f), new Vector2(270, -220), new Vector2(220, 100), () => JoinCode?.Invoke(_code.text.Trim()), false, 40));
            Add(UIFactory.Button(_lobby, "SIGN OUT", new Vector2(1, 1), new Vector2(-150, -70), new Vector2(240, 80), () => SignOut?.Invoke(), false, 30));

            // Waiting room
            _waiting = UIFactory.GoldPanel(root, "Waiting", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -20), new Vector2(1100, 620));
            _roomTitle = UIFactory.Label(UIFactory.Anchored("T", _waiting, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -30), new Vector2(1000, 70)), "", 44, UIFactory.GoldBright, TextAnchor.MiddleCenter, FontStyle.Bold);
            _roomCode = UIFactory.Label(UIFactory.Anchored("C", _waiting, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -110), new Vector2(1000, 120)), "", 100, UIFactory.GoldBright, TextAnchor.MiddleCenter, FontStyle.Bold);
            _roomSeats = UIFactory.Label(UIFactory.Anchored("S", _waiting, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 10), new Vector2(1000, 130)), "", 40, UIFactory.TextLight);
            _roomInfo = UIFactory.Label(UIFactory.Anchored("I", _waiting, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -90), new Vector2(1000, 60)), "", 32, UIFactory.TextLight);
            _start = UIFactory.Button(_waiting, "START NOW", new Vector2(0.5f, 0), new Vector2(-220, 90), new Vector2(400, 110), () => StartNow?.Invoke(), true, 42);
            Add(_start);
            Add(UIFactory.Button(_waiting, "LEAVE", new Vector2(0.5f, 0), new Vector2(220, 90), new Vector2(400, 110), () => LeaveRoom?.Invoke(), false, 42));

            SelectStake(0);
            ShowSignIn();
        }

        private void Add(Button b) => _all.Add(b);

        private static InputField CodeField(Transform parent, Vector2 pos)
        {
            var rt = UIFactory.Anchored("Code", parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, new Vector2(460, 100));
            var bg = rt.gameObject.AddComponent<Image>();
            bg.sprite = UIFactory.Rounded;
            bg.type = Image.Type.Sliced;
            bg.color = UIFactory.Gold;
            var inner = UIFactory.Image(rt, "Inner", UIFactory.PanelSolid, UIFactory.Rounded);
            ((RectTransform)inner.transform).offsetMin = new Vector2(3, 3);
            ((RectTransform)inner.transform).offsetMax = new Vector2(-3, -3);
            var placeholder = UIFactory.Label(rt, "ROOM CODE", 36, new Color(1, 1, 1, 0.35f));
            var text = UIFactory.Label(rt, "", 48, UIFactory.GoldBright, TextAnchor.MiddleCenter, FontStyle.Bold);
            text.supportRichText = false;
            var field = rt.gameObject.AddComponent<InputField>();
            field.targetGraphic = bg;
            field.textComponent = text;
            field.placeholder = placeholder;
            field.contentType = InputField.ContentType.IntegerNumber;
            field.characterLimit = 6;
            return field;
        }

        private static string Short(long n) =>
            n >= 1000000000 ? n / 1000000000 + "B" : n >= 1000000 ? n / 1000000 + "M" : n >= 1000 ? n / 1000 + "K" : n.ToString();

        public static string Coins(double n)
        {
            if (n >= 1e9) return (n / 1e9).ToString("0.#") + "B";
            if (n >= 1e6) return (n / 1e6).ToString("0.#") + "M";
            if (n >= 1e4) return (n / 1e3).ToString("0.#") + "K";
            return ((long)n).ToString();
        }

        private void SelectStake(int index)
        {
            _stakeIndex = index;
            for (int i = 0; i < _stakeButtons.Count; i++)
            {
                var img = _stakeButtons[i].targetGraphic as Image;
                if (img != null) img.color = i == index ? UIFactory.GoldBright : new Color(0.35f, 0.3f, 0.2f);
            }
        }

        // ------------------------------------------------------------------ public API

        public void SetVisible(bool v) => _canvas.gameObject.SetActive(v);
        public bool Visible => _canvas.gameObject.activeSelf;

        public void ShowSignIn()
        {
            _signIn.gameObject.SetActive(true);
            _lobby.gameObject.SetActive(false);
            _waiting.gameObject.SetActive(false);
            _account.text = "";
        }

        public void ShowLobby(SaqrProfile p)
        {
            _signIn.gameObject.SetActive(false);
            _lobby.gameObject.SetActive(true);
            _waiting.gameObject.SetActive(false);
            SetAccount(p);
        }

        public void SetAccount(SaqrProfile p)
        {
            if (p == null) { _account.text = ""; return; }
            string name = string.IsNullOrEmpty(p.Name) ? "Player" : ArabicText.Fix(p.Name);
            _account.text = name + "   ·   " + Coins(p.Chips) + " coins" + (p.Vip > 0 ? "   ·   VIP " + p.Vip : "");
        }

        public void ShowWaiting(ServerView v)
        {
            _signIn.gameObject.SetActive(false);
            _lobby.gameObject.SetActive(false);
            _waiting.gameObject.SetActive(true);
            bool privateRoom = !string.IsNullOrEmpty(v.Code);
            _roomTitle.text = privateRoom ? "PRIVATE ROOM  ·  SEND THIS CODE" : "FINDING A PLAYER...";
            _roomCode.text = privateRoom ? v.Code : "";
            var names = new List<string>();
            foreach (var s in v.Seats) names.Add(ArabicText.Fix(s.Name) + (s.Bot ? " (bot)" : ""));
            _roomSeats.text = string.Join("\n", names);
            string left = v.WaitLeftMs.HasValue ? "   ·   " + Mathf.CeilToInt((float)v.WaitLeftMs.Value / 1000f) + " s" : "";
            _roomInfo.text = "Stake " + Coins(v.Stake) + "   ·   Prize " + Coins(v.Prize) + left;
            _start.gameObject.SetActive(privateRoom);
        }

        public void SetStatus(string text) => _status.text = text == null ? "" : ArabicText.Fix(text);

        public void SetBusy(bool busy)
        {
            foreach (var b in _all) b.interactable = !busy;
            _code.interactable = !busy;
        }
    }
}
