using SaqrRoyal.Core;
using UnityEngine;
using UnityEngine.UI;

namespace SaqrRoyal.Game
{
    /// <summary>One chair around the poker table: avatar, name, chips, last move, cards, bet and turn timer.</summary>
    public sealed class PokerSeatView
    {
        public RectTransform Root;
        private RectTransform _person, _empty, _betBox, _dealer;
        private Image _ring, _timer, _avatarBg;
        private Text _name, _stack, _action, _initial, _bet;
        private CardView _c1, _c2;
        private RectTransform _winGlow;

        public int Seat = -1;
        public double LastBet;
        public Vector3 BetPos => _betBox.position;
        public Vector3 AvatarPos => _avatarBg.transform.position;

        public static PokerSeatView Create(Transform parent, Vector2 pos, Vector2 towardCentre, System.Action onEmptyTap, System.Action<int> onAvatarTap)
        {
            var v = new PokerSeatView();
            v.Root = Ui.Box("Seat", parent, new Vector2(0.5f, 0.5f), pos, new Vector2(230, 230));

            v._empty = Ui.Box("Empty", v.Root, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(130, 130));
            var e = v._empty.gameObject.AddComponent<Image>();
            e.sprite = Ui.Circle; e.color = new Color(0, 0, 0, 0.35f);
            Ui.Label(v._empty, "+", 70, new Color(1, 1, 1, 0.6f), TextAnchor.MiddleCenter, true);
            Ui.Tap(v._empty, onEmptyTap);

            v._person = Ui.Fill("Person", v.Root);
            v._winGlow = Ui.Box("Glow", v._person, new Vector2(0.5f, 0.5f), new Vector2(0, 20), new Vector2(190, 190));
            var g = v._winGlow.gameObject.AddComponent<Image>();
            g.sprite = Ui.Circle; g.color = new Color(1f, 0.85f, 0.2f, 0.55f);
            var av = Ui.Box("Avatar", v._person, new Vector2(0.5f, 0.5f), new Vector2(0, 20), new Vector2(140, 140));
            v._ring = av.gameObject.AddComponent<Image>();
            v._ring.sprite = Ui.Circle; v._ring.color = Ui.Gold;
            v._avatarBg = Ui.Image(av, Ui.Purple, Ui.Circle);
            Ui.Stretch((RectTransform)v._avatarBg.transform, 7);
            v._initial = Ui.Label(av, "", 64, Ui.Text, TextAnchor.MiddleCenter, true);
            v._timer = Ui.Image(av, new Color(0.2f, 1f, 0.4f, 0.95f), Ui.Ring);
            Ui.Stretch((RectTransform)v._timer.transform, -10);
            Ui.Tap(av, () => onAvatarTap?.Invoke(v.Seat));
            v._timer.type = Image.Type.Filled; v._timer.fillMethod = Image.FillMethod.Radial360; v._timer.fillOrigin = 2; v._timer.fillClockwise = false;

            v._c1 = CardView.Create(v._person, new Vector2(0.5f, 0.5f), new Vector2(70, 40), 62);
            v._c2 = CardView.Create(v._person, new Vector2(0.5f, 0.5f), new Vector2(105, 34), 62);
            v._c1.transform.localRotation = Quaternion.Euler(0, 0, 8);
            v._c2.transform.localRotation = Quaternion.Euler(0, 0, -6);

            var plate = Ui.Box("Plate", v._person, new Vector2(0.5f, 0), new Vector2(0, 40), new Vector2(230, 84));
            var pb = plate.gameObject.AddComponent<Image>();
            pb.sprite = Ui.Rounded; pb.type = Image.Type.Sliced; pb.color = new Color(0.12f, 0.13f, 0.17f, 0.9f);
            var pbo = plate.gameObject.AddComponent<Outline>(); pbo.effectColor = new Color(0.6f, 0.62f, 0.7f, 0.5f); pbo.effectDistance = new Vector2(2, -2);
            var nm = Ui.Box("Name", plate, new Vector2(0.5f, 1), new Vector2(0, -20), new Vector2(220, 40));
            v._name = Ui.Label(nm, "", 26, Ui.Text);
            var st = Ui.Box("Stack", plate, new Vector2(0.5f, 0), new Vector2(0, 20), new Vector2(220, 40));
            v._stack = Ui.Label(st, "", 28, new Color(1f, 0.86f, 0.4f), TextAnchor.MiddleCenter, true);

            var act = Ui.Box("Action", v._person, new Vector2(0.5f, 1), new Vector2(0, 10), new Vector2(200, 46));
            var ab = act.gameObject.AddComponent<Image>();
            ab.sprite = Ui.Rounded; ab.type = Image.Type.Sliced; ab.color = new Color(0.1f, 0.4f, 0.9f, 0.9f);
            v._action = Ui.Label(act, "", 26, Color.white, TextAnchor.MiddleCenter, true);

            v._dealer = Ui.Box("Dealer", v._person, new Vector2(0.5f, 0.5f), new Vector2(-95, 60), new Vector2(50, 50));
            var db = v._dealer.gameObject.AddComponent<Image>();
            db.sprite = Ui.Circle; db.color = Color.white;
            var dl = Ui.Label(v._dealer, "D", 30, Color.black, TextAnchor.MiddleCenter, true);
            dl.GetComponent<Shadow>().enabled = false;

            v._betBox = Ui.Box("Bet", v.Root, new Vector2(0.5f, 0.5f), towardCentre, new Vector2(200, 56));
            var bb = v._betBox.gameObject.AddComponent<Image>();
            bb.sprite = Ui.Rounded; bb.type = Image.Type.Sliced; bb.color = new Color(0, 0, 0, 0.55f);
            Ui.Chip(v._betBox, new Vector2(0, 0.5f), new Vector2(26, 0), 46, 1000);
            var bl = Ui.Box("Amount", v._betBox, new Vector2(0.5f, 0.5f), new Vector2(22, 0), new Vector2(150, 50));
            v._bet = Ui.Label(bl, "", 28, Ui.Gold, TextAnchor.MiddleCenter, true);
            return v;
        }

        /// <summary>Shows a seat. hideHole hides this player's small cards (my own big cards are drawn apart).</summary>
        public void Show(PokerState st, PokerSeat p, bool hideHole, bool winner, float timerFill)
        {
            _empty.gameObject.SetActive(p == null);
            _person.gameObject.SetActive(p != null);
            _betBox.gameObject.SetActive(p != null && p.Bet > 0);
            if (p == null) return;

            Ui.Set(_name, p.Name);
            _initial.text = ArabicText.Fix(string.IsNullOrEmpty(p.Name) ? "?" : p.Name.Substring(0, 1));
            _stack.text = p.SitOut ? ArabicText.Fix("واقف") : p.Stack.ToString("#,0", System.Globalization.CultureInfo.InvariantCulture);
            string a = p.AllIn ? "allin" : p.Action;
            Ui.Set(_action, PokerState.ActionText(a));
            _action.transform.parent.gameObject.SetActive(!string.IsNullOrEmpty(_action.text) && (st.Live || st.State == "showdown"));
            _bet.text = Coins.Short(p.Bet);
            _dealer.gameObject.SetActive(st.Dealer == p.Seat && st.State != "waiting");
            _ring.color = p.Me ? new Color(0.3f, 0.9f, 1f) : p.Vip > 0 ? Ui.Gold : new Color(0.7f, 0.7f, 0.75f);
            _avatarBg.color = p.Folded ? new Color(0.22f, 0.18f, 0.28f) : Ui.Purple;
            _winGlow.gameObject.SetActive(winner);

            bool inHand = p.InHand && !p.Folded && st.State != "waiting";
            bool showCards = !hideHole && (inHand || p.Hole.Count > 0) && st.State != "waiting";
            _c1.SetVisible(showCards); _c2.SetVisible(showCards);
            if (showCards)
            {
                if (p.Hole.Count >= 2) { _c1.ShowCard(p.Hole[0], true); _c2.ShowCard(p.Hole[1], true); }
                else { _c1.ShowBack(); _c2.ShowBack(); }
                _c1.SetDim(p.Folded); _c2.SetDim(p.Folded);
            }

            _timer.gameObject.SetActive(timerFill >= 0);
            if (timerFill >= 0)
            {
                _timer.fillAmount = timerFill;
                _timer.color = timerFill > 0.5f ? new Color(0.2f, 1f, 0.4f) : timerFill > 0.25f ? new Color(1f, 0.7f, 0.1f) : new Color(1f, 0.2f, 0.1f);
            }
        }
    }
}
