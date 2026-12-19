using System.Collections.Generic;
using SaqrRoyal.Core;
using UnityEngine;
using UnityEngine.UI;

namespace SaqrRoyal.Game
{
    /// <summary>A player's card (name, level, VIP, coins, wins, ranking) shown over any page, from player_card.</summary>
    public static class PlayerCardView
    {
        private static RectTransform _root, _body;

        public static void Show(string userId)
        {
            var app = App.Instance;
            app.Run(async () =>
            {
                var args = new Dictionary<string, object>();
                if (!string.IsNullOrEmpty(userId)) args["p_id"] = userId;
                var c = PlayerCard.Parse(await app.Api.Rpc("player_card", args));
                if (c != null) Draw(c);
            });
        }

        private static void Draw(PlayerCard c)
        {
            var app = App.Instance;
            if (_root == null)
            {
                _root = Ui.Modal(app.Overlay, "PlayerCard", new Vector2(980, 640));
                var close = Ui.Fill("Close", _root);
                close.SetAsFirstSibling();
                Ui.Tap(close, Hide);
                var panel = (RectTransform)_root.Find("Panel");
                Ui.Button(panel, "سكّر", new Vector2(0.5f, 0), new Vector2(0, 70), new Vector2(260, 90), Hide, Ui.Style.Purple, 36);
                _body = Ui.Fill("Body", panel);
            }
            Ui.Clear(_body);
            _root.gameObject.SetActive(true);
            _root.SetAsLastSibling();

            Ui.Avatar(_body, new Vector2(0, 1), new Vector2(150, -150), 190, c.Name, c.Vip > 0 ? Ui.Gold : Ui.PurpleLight);
            var name = Ui.Box("Name", _body, new Vector2(0, 1), new Vector2(570, -95), new Vector2(620, 70));
            Ui.Label(name, c.Name, 52, Ui.Text, TextAnchor.MiddleLeft, true);
            var sub = Ui.Box("Sub", _body, new Vector2(0, 1), new Vector2(570, -160), new Vector2(620, 50));
            Ui.Label(sub, "VIP " + c.Vip + "  ·  المستوى " + c.Level + (c.Online ? "  ·  أونلاين" : ""), 32, Ui.Gold, TextAnchor.MiddleLeft);
            var code = Ui.Box("Code", _body, new Vector2(0, 1), new Vector2(570, -215), new Vector2(620, 44));
            Ui.Label(code, "الكود " + c.Code, 28, Ui.TextDim, TextAnchor.MiddleLeft);

            Stat(0, "الكوينز", Coins.Short(c.Chips));
            Stat(1, "الترتيب", "#" + c.Rank);
            Stat(2, "أعلى ربح", Coins.Short(c.Best));
            Stat(3, "الألعاب", c.Rounds.ToString());
            Stat(4, "الربح", c.Wins.ToString());
            Stat(5, "اللايكات", c.Likes.ToString());
        }

        private static void Stat(int i, string label, string value)
        {
            int col = i % 3, row = i / 3;
            var box = Ui.Box("Stat", _body, new Vector2(0.5f, 0.5f), new Vector2(-300 + col * 300, -20 - row * 130), new Vector2(280, 115));
            var bg = box.gameObject.AddComponent<Image>();
            bg.sprite = Ui.Rounded; bg.type = Image.Type.Sliced; bg.color = new Color(1, 1, 1, 0.08f);
            var v = Ui.Box("Value", box, new Vector2(0.5f, 1), new Vector2(0, -38), new Vector2(270, 60));
            Ui.Label(v, value, 40, Ui.Gold, TextAnchor.MiddleCenter, true);
            var l = Ui.Box("Label", box, new Vector2(0.5f, 0), new Vector2(0, 26), new Vector2(270, 40));
            Ui.Label(l, label, 28, Ui.TextDim);
        }

        public static void Hide() { if (_root != null) _root.gameObject.SetActive(false); }
    }
}
