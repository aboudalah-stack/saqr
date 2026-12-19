using System.Collections.Generic;
using SaqrRoyal.Core;
using UnityEngine;
using UnityEngine.UI;

namespace SaqrRoyal.Game
{
    /// <summary>Texas rooms by level (new, middle, pro), with who is sitting, and a "play now" button.</summary>
    public sealed class RoomsPage : Page
    {
        private static readonly string[] TierIds = { "new", "mid", "pro" };
        private static readonly string[] TierNames = { "الجدد", "المتوسط", "المحترف" };
        private string _tier = "new";
        private List<PokerRoom> _rooms = new List<PokerRoom>();
        private RectTransform _content;
        private readonly List<Button> _tabs = new List<Button>();
        private float _nextLoad;
        private bool _loading;

        public override void Build(RectTransform root)
        {
            var bar = Ui.Box("TopBar", root, new Vector2(0.5f, 1), new Vector2(0, -60), new Vector2(1920, 120));
            bar.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, 0.35f);
            Ui.Button(bar, "رجوع", new Vector2(0, 0.5f), new Vector2(120, 0), new Vector2(200, 80), () => App.Go(App.Lobby), Ui.Style.Purple, 34);
            var t = Ui.Box("Title", bar, new Vector2(0.5f, 0.5f), new Vector2(-200, 0), new Vector2(600, 90));
            Ui.Label(t, Theme.PokerName, 56, Ui.Gold, TextAnchor.MiddleCenter, true);
            BalanceLabel.Create(bar, new Vector2(1, 0.5f), new Vector2(-470, 0), null);
            Ui.Button(bar, "العب الآن", new Vector2(1, 0.5f), new Vector2(-140, 0), new Vector2(240, 90), PlayNow, Ui.Style.Green, 36);

            // level tabs on the left
            for (int i = 0; i < TierIds.Length; i++)
            {
                string id = TierIds[i];
                _tabs.Add(Ui.Button(root, TierNames[i], new Vector2(0, 0.5f), new Vector2(170, 260 - i * 150), new Vector2(280, 120), () => { _tier = id; Draw(); }, Ui.Style.Purple, 42));
            }

            // list
            var frame = Ui.Frame(root, "List", new Vector2(0.5f, 0.5f), new Vector2(160, -60), new Vector2(1500, 840));
            var view = Ui.Fill("Viewport", frame);
            Ui.Stretch(view, 12);
            view.gameObject.AddComponent<RectMask2D>();
            view.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, 0.01f);
            _content = new GameObject("Content", typeof(RectTransform)).GetComponent<RectTransform>();
            _content.SetParent(view, false);
            _content.anchorMin = new Vector2(0, 1); _content.anchorMax = new Vector2(1, 1);
            _content.pivot = new Vector2(0.5f, 1);
            _content.sizeDelta = new Vector2(0, 0);
            var layout = _content.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 12; layout.padding = new RectOffset(10, 10, 10, 10);
            layout.childControlHeight = false; layout.childControlWidth = true; layout.childForceExpandHeight = false;
            _content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var scroll = view.gameObject.AddComponent<ScrollRect>();
            scroll.content = _content; scroll.viewport = view; scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Elastic;
        }

        public override void OnShow() { _nextLoad = 0; Draw(); }

        public override void Tick()
        {
            if (Time.unscaledTime < _nextLoad || _loading) return;
            _nextLoad = Time.unscaledTime + 6f;
            _loading = true;
            App.Run(async () =>
            {
                try { _rooms = PokerRoom.ParseList(await Api.Rpc("pt_rooms")); Draw(); }
                finally { _loading = false; }
            });
        }

        private void Draw()
        {
            for (int i = 0; i < _tabs.Count; i++)
                _tabs[i].transform.localScale = TierIds[i] == _tier ? new Vector3(1.08f, 1.08f, 1) : Vector3.one;
            Ui.Clear(_content);
            int n = 0;
            foreach (var r in _rooms)
            {
                if (r.Tier != _tier) continue;
                n++;
                Row(r);
            }
            if (n == 0)
            {
                var e = new GameObject("Empty", typeof(RectTransform)).GetComponent<RectTransform>();
                e.SetParent(_content, false); e.sizeDelta = new Vector2(0, 140);
                Ui.Label(e, _rooms.Count == 0 ? "جاري تحميل الطاولات…" : "ما في طاولات بهالمستوى هلق", 40, Ui.TextDim);
            }
        }

        private void Row(PokerRoom r)
        {
            var row = new GameObject("Room " + r.Code, typeof(RectTransform)).GetComponent<RectTransform>();
            row.SetParent(_content, false);
            row.sizeDelta = new Vector2(0, 130);
            var bg = row.gameObject.AddComponent<Image>();
            bg.sprite = Ui.Rounded; bg.type = Image.Type.Sliced; bg.color = new Color(0.20f, 0.10f, 0.38f, 0.95f);

            var name = Ui.Box("Name", row, new Vector2(0, 0.5f), new Vector2(230, 22), new Vector2(420, 60));
            Ui.Label(name, r.Name, 40, Ui.Text, TextAnchor.MiddleCenter, true);
            var code = Ui.Box("Code", row, new Vector2(0, 0.5f), new Vector2(230, -30), new Vector2(420, 40));
            Ui.Label(code, "رقم الطاولة " + r.Code, 26, Ui.TextDim);

            var blinds = Ui.Box("Blinds", row, new Vector2(0.5f, 0.5f), new Vector2(-150, 22), new Vector2(420, 60));
            Ui.Label(blinds, "الرهان " + Coins.Short(r.Sb) + " / " + Coins.Short(r.Bb), 36, Ui.Gold, TextAnchor.MiddleCenter, true);
            var buy = Ui.Box("Buy", row, new Vector2(0.5f, 0.5f), new Vector2(-150, -30), new Vector2(520, 40));
            Ui.Label(buy, "الدخول " + Coins.Short(r.MinBuy) + " - " + Coins.Short(r.MaxBuy), 28, Ui.TextDim);

            var seats = Ui.Box("Seats", row, new Vector2(1, 0.5f), new Vector2(-420, 0), new Vector2(240, 80));
            Ui.Label(seats, r.Players + " / " + r.Seats, 40, r.Players >= r.Seats ? Ui.Red : Ui.Green, TextAnchor.MiddleCenter, true);

            bool full = r.Area == null && r.Players >= r.Seats;
            var b = Ui.Button(row, full ? "مليانة" : "ادخل", new Vector2(1, 0.5f), new Vector2(-140, 0), new Vector2(220, 90), () => Open(r), Ui.Style.Gold, 36);
            b.interactable = !full;
        }

        private void Open(PokerRoom r)
        {
            if (r.Area == null) { App.Poker.Open(r.Code, true); return; }
            App.Run(async () =>
            {
                var d = MiniJson.Obj(await Api.Rpc("pt_area", new Dictionary<string, object> { ["p_area"] = r.Area }));
                App.Poker.Open(MiniJson.Str(d, "code"), !(MiniJson.Get(d, "seated") is bool s && s));
            });
        }

        private void PlayNow() => App.Run(async () =>
        {
            var d = MiniJson.Obj(await Api.Rpc("pt_quick"));
            App.Poker.Open(MiniJson.Str(d, "code"), !(MiniJson.Get(d, "seated") is bool s && s));
        });
    }
}
