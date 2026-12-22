using System;
using SaqrRoyal.Core;
using UnityEngine;
using UnityEngine.UI;

namespace SaqrRoyal.Game
{
    /// <summary>
    /// The hall: player bar on top, two big game tiles in the middle, and the daily gift, wheel, ranking
    /// and settings along the bottom.
    /// </summary>
    public sealed class LobbyPage : Page
    {
        private Text _name, _vip, _dailyLabel;
        private RectTransform _modal, _modalBody;

        public override void Build(RectTransform root)
        {
            // top bar
            var bar = Ui.Box("TopBar", root, new Vector2(0.5f, 1), new Vector2(0, -60), new Vector2(1920, 120));
            var barBg = bar.gameObject.AddComponent<Image>();
            barBg.color = new Color(0, 0, 0, 0.35f);
            Ui.UseArt(barBg, "bar_top");
            var av = Ui.Avatar(bar, new Vector2(0, 0.5f), new Vector2(80, 0), 92, "S", Ui.Gold);
            Ui.Tap(av, () => PlayerCardView.Show(null));
            var nm = Ui.Box("Name", bar, new Vector2(0, 0.5f), new Vector2(330, 16), new Vector2(400, 50));
            _name = Ui.Label(nm, "", 38, Ui.Text, TextAnchor.MiddleLeft, true);
            var vp = Ui.Box("Vip", bar, new Vector2(0, 0.5f), new Vector2(330, -28), new Vector2(400, 40));
            _vip = Ui.Label(vp, "", 28, Ui.Gold, TextAnchor.MiddleLeft);
            BalanceLabel.Create(bar, new Vector2(0.5f, 0.5f), new Vector2(0, 0), ClaimDaily);
            Ui.Button(bar, "الإعدادات", new Vector2(1, 0.5f), new Vector2(-130, 0), new Vector2(220, 80), OpenSettings, Ui.Style.Gold, 32);

            // game tiles
            Tile(root, new Vector2(-400, 40), Theme.PokerName, Theme.PokerSub, Theme.PokerTile, "\u2660\u2665", "tile_poker", () => App.Go(App.Rooms));
            Tile(root, new Vector2(400, 40), Theme.PirateName, Theme.PirateSub, Theme.PirateTile, "\u2666\u2663", "tile_pirate", () => App.Go(App.PirateTable));

            // bottom bar
            var bottom = Ui.Box("BottomBar", root, new Vector2(0.5f, 0), new Vector2(0, 80), new Vector2(1920, 160));
            var bb = bottom.gameObject.AddComponent<Image>();
            bb.color = new Color(0, 0, 0, 0.35f);
            Ui.UseArt(bb, "bar_bottom");
            _dailyLabel = NavIcon(bottom, 0, "الهدية", "\u2666", "icon_gift", ClaimDaily);
            NavIcon(bottom, 1, "الدولاب", "\u2663", "icon_wheel", WheelView.Show);
            NavIcon(bottom, 2, "الترتيب", "\u2660", "icon_ranking", OpenRanking);
            NavIcon(bottom, 3, "بروفايلي", "\u2665", "icon_profile", () => PlayerCardView.Show(null));
            NavIcon(bottom, 4, "الإعدادات", "\u2022\u2022\u2022", "icon_settings", OpenSettings);

            BuildModal(root);
        }

        /// <summary>A round icon with its name under it, like the bottom bar of Arabic card-game lobbies.</summary>
        private Text NavIcon(RectTransform bar, int i, string label, string mark, string artName, Action onClick)
        {
            var rt = Ui.Box("Nav " + label, bar, new Vector2(0.5f, 0.5f), new Vector2(-640 + i * 320, 8), new Vector2(240, 150));
            var circle = Ui.Box("Icon", rt, new Vector2(0.5f, 1), new Vector2(0, -50), new Vector2(96, 96));
            var ring = circle.gameObject.AddComponent<Image>();
            ring.sprite = Ui.Circle; ring.color = Ui.Gold;
            var fill = Ui.Image(circle, Ui.Purple, Ui.Circle, false, "Fill");
            Ui.Stretch((RectTransform)fill.transform, 5);
            if (!Ui.UseArt(ring, artName)) Ui.Label(circle, mark, 46, Ui.Gold, TextAnchor.MiddleCenter, true);
            else fill.gameObject.SetActive(false);
            var l = Ui.Box("Label", rt, new Vector2(0.5f, 0), new Vector2(0, 22), new Vector2(240, 44));
            var text = Ui.Label(l, label, 28, Ui.Text, TextAnchor.MiddleCenter, true);
            Ui.Tap(rt, onClick);
            return text;
        }

        private void Tile(RectTransform root, Vector2 pos, string title, string sub, Color color, string mark, string artName, Action onClick)
        {
            var rt = Ui.Frame(root, "Tile " + title, new Vector2(0.5f, 0.5f), pos, new Vector2(680, 520), color);
            var pic = Ui.Image(rt, Color.white, null, false, "Picture");
            Ui.Stretch((RectTransform)pic.transform, 4);
            if (!Ui.UseArt(pic, artName))
            {
                UnityEngine.Object.Destroy(pic.gameObject);
                var art = Ui.Box("Art", rt, new Vector2(0.5f, 0.5f), new Vector2(0, 70), new Vector2(600, 260));
                Ui.Label(art, mark, 200, new Color(1, 1, 1, 0.85f), TextAnchor.MiddleCenter, true);
            }
            var t = Ui.Box("Title", rt, new Vector2(0.5f, 0), new Vector2(0, 150), new Vector2(640, 80));
            Ui.Label(t, title, 62, Ui.Gold, TextAnchor.MiddleCenter, true);
            var s = Ui.Box("Sub", rt, new Vector2(0.5f, 0), new Vector2(0, 85), new Vector2(640, 50));
            Ui.Label(s, sub, 30, Ui.Text);
            Ui.Tap(rt, onClick);
        }

        public override void OnShow()
        {
            Refresh();
            Updater.CheckOnce(App.Overlay);
            App.Run(async () => { await Api.RefreshProfile(); Refresh(); });
        }

        private void Refresh()
        {
            var p = Api.Profile;
            if (p == null) return;
            Ui.Set(_name, p.DisplayName);
            Ui.Set(_vip, "VIP " + p.Vip + "   ·   المستوى " + p.Level);
            long now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            Ui.Set(_dailyLabel, p.NextDaily > now ? "بعد " + Mathf.CeilToInt((p.NextDaily - now) / 3600000f) + " ساعة" : "الهدية");
        }

        private void ClaimDaily() => App.Run(async () =>
        {
            var r = await Api.ClaimDaily();
            Sfx.Play(Sfx.Win);
            App.Toast("أخدت " + Coins.Short(r?.Amount ?? 0) + " كوينز");
            Refresh();
        });

        private void Spin() => App.Run(async () =>
        {
            var r = await Api.SpinWheel();
            Sfx.Play(Sfx.Win);
            string left = r != null && r.SpinsLeft >= 0 ? "   (باقي " + r.SpinsLeft + ")" : "";
            App.Toast(r != null && r.Amount > 0 ? "ربحت من الدولاب " + Coins.Short(r.Amount) + left : "لفّة الدولاب خلصت" + left);
        });

        // ---------------------------------------------------------------- modal (ranking / settings)

        private void BuildModal(RectTransform root)
        {
            _modal = Ui.Fill("Modal", root);
            var dim = _modal.gameObject.AddComponent<Image>();
            dim.color = new Color(0, 0, 0, 0.6f);
            var panel = Ui.Frame(_modal, "Panel", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1200, 880));
            _modalBody = Ui.Fill("Body", panel);
            Ui.Button(panel, "سكّر", new Vector2(0.5f, 0), new Vector2(0, 70), new Vector2(300, 90), () => _modal.gameObject.SetActive(false), Ui.Style.Gold, 36);
            _modal.gameObject.SetActive(false);
        }

        private void OpenModal(string title)
        {
            Ui.Clear(_modalBody);
            var t = Ui.Box("Title", _modalBody, new Vector2(0.5f, 1), new Vector2(0, -60), new Vector2(1000, 80));
            Ui.Label(t, title, 52, Ui.Gold, TextAnchor.MiddleCenter, true);
            _modal.gameObject.SetActive(true);
            _modal.SetAsLastSibling();
        }

        private void Line(string text, float y, Color color, int size = 36)
        {
            var r = Ui.Box("Line", _modalBody, new Vector2(0.5f, 1), new Vector2(0, y), new Vector2(1000, 60));
            Ui.Label(r, text, size, color);
        }

        private void OpenRanking() => App.Run(async () =>
        {
            OpenModal("الأغنى بصقر");
            var b = await Api.Leaderboard("wealth");
            if (b == null) return;
            float y = -150;
            for (int i = 0; i < b.Top.Count && i < 10; i++, y -= 58)
            {
                var r = b.Top[i];
                Line(r.Rank + ".  " + r.Name + "   ·   " + Coins.Short(r.Value), y, r.Me ? Ui.Gold : Ui.Text, 34);
            }
            if (b.MyRank > 0) Line("ترتيبك: " + b.MyRank, y - 20, Ui.Gold, 36);
        });

        private void OpenSettings()
        {
            OpenModal("الإعدادات");
            var p = Api.Profile;
            Line("كودك: " + (p?.Code ?? ""), -170, Ui.Text);
            Ui.Button(_modalBody, Sfx.Muted ? "الصوت: مسكّر" : "الصوت: شغّال", new Vector2(0.5f, 0.5f), new Vector2(0, 60), new Vector2(520, 100), () =>
            {
                Sfx.Muted = !Sfx.Muted;
                OpenSettings();
            }, Ui.Style.Purple, 38);
            Ui.Button(_modalBody, "تسجيل خروج", new Vector2(0.5f, 0.5f), new Vector2(0, -80), new Vector2(520, 100), () =>
            {
                _modal.gameObject.SetActive(false);
                App.SignOut();
            }, Ui.Style.Red, 38);
        }

        public override bool Back()
        {
            if (_modal.gameObject.activeSelf) { _modal.gameObject.SetActive(false); return true; }
            return false;
        }
    }
}
