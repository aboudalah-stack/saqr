using SaqrRoyal.Core;
using UnityEngine;
using UnityEngine.UI;

namespace SaqrRoyal.Game
{
    /// <summary>A playing card drawn with UI pieces: white face with rank and suit, or a purple and gold back.</summary>
    public sealed class CardView : MonoBehaviour
    {
        private Image _face, _back, _glow;
        private Text _rank, _suit, _big;
        private RectTransform _rt;
        private float _flip = 1f; // 0..1 while turning over
        public bool HasCard { get; private set; }

        public static CardView Create(Transform parent, Vector2 anchor, Vector2 pos, float width)
        {
            var rt = Ui.Box("Card", parent, anchor, pos, new Vector2(width, width * 1.4f));
            var v = rt.gameObject.AddComponent<CardView>();
            v._rt = rt;
            v._glow = Ui.Image(rt, new Color(1f, 0.85f, 0.2f, 0f), Ui.Rounded, false, "Glow");
            Ui.Stretch((RectTransform)v._glow.transform, -width * 0.07f);
            v._back = Ui.Image(rt, Color.white, Ui.Rounded, false, "Back");
            v._back.color = Ui.Gold;
            var inner = Ui.Image(v._back.transform, Theme.CardBack, Ui.Rounded);
            Ui.Stretch((RectTransform)inner.transform, width * 0.07f);
            var mark = Ui.Label(inner.transform, "S", (int)(width * 0.5f), Ui.Gold, TextAnchor.MiddleCenter, true);
            mark.GetComponent<Shadow>().enabled = false;
            if (Ui.UseArt(v._back, "card_back")) inner.gameObject.SetActive(false);

            v._face = Ui.Image(rt, Color.white, Ui.Rounded, false, "Face");
            Ui.UseArt(v._face, "card_face");
            v._rank = Ui.Label(v._face.transform, "", (int)(width * 0.36f), Color.black, TextAnchor.UpperLeft, true);
            Ui.Stretch((RectTransform)v._rank.transform, width * 0.08f);
            v._rank.GetComponent<Shadow>().enabled = false;
            v._suit = Ui.Label(v._face.transform, "", (int)(width * 0.24f), Color.black, TextAnchor.UpperLeft);
            var srt = (RectTransform)v._suit.transform;
            srt.offsetMin = new Vector2(width * 0.09f, 0); srt.offsetMax = new Vector2(0, -width * 0.44f);
            v._suit.GetComponent<Shadow>().enabled = false;
            v._big = Ui.Label(v._face.transform, "", (int)(width * 0.62f), Color.black, TextAnchor.LowerRight);
            Ui.Stretch((RectTransform)v._big.transform, width * 0.08f);
            v._big.GetComponent<Shadow>().enabled = false;
            v.ShowBack();
            return v;
        }

        public void ShowBack()
        {
            HasCard = false;
            _face.gameObject.SetActive(false);
            _back.gameObject.SetActive(true);
            SetGlow(false);
        }

        public void ShowCard(Card c, bool animate = false)
        {
            bool wasFace = HasCard && _rank.text == c.RankText && _suit.text == c.SuitText;
            HasCard = true;
            var col = c.Red ? new Color(0.80f, 0.02f, 0.06f) : new Color(0.05f, 0.05f, 0.08f);
            _rank.text = c.RankText; _rank.color = col;
            _suit.text = c.SuitText; _suit.color = col;
            _big.text = c.SuitText; _big.color = col;
            _face.gameObject.SetActive(true);
            _back.gameObject.SetActive(false);
            if (animate && !wasFace) { _flip = 0f; Sfx.Play(Sfx.Card, 0.8f); }
        }

        public void SetGlow(bool on) => _glow.color = new Color(1f, 0.85f, 0.2f, on ? 0.95f : 0f);
        public void SetDim(bool dim) => _face.color = dim ? new Color(0.6f, 0.6f, 0.6f) : Color.white;
        public void SetVisible(bool on) => gameObject.SetActive(on);

        private void Update()
        {
            if (_flip >= 1f) return;
            _flip = Mathf.Min(1f, _flip + Time.deltaTime * 4f);
            float sx = Mathf.Abs(Mathf.Cos(_flip * Mathf.PI));
            bool front = _flip >= 0.5f;
            _face.gameObject.SetActive(front);
            _back.gameObject.SetActive(!front);
            _rt.localScale = new Vector3(Mathf.Max(0.05f, sx), 1f, 1f);
            if (_flip >= 1f) _rt.localScale = Vector3.one;
        }
    }
}
