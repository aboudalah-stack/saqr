using System;
using System.Collections.Generic;
using PoolVip.Core;
using UnityEngine;
using UnityEngine.UI;

namespace PoolVip.Game
{
    /// <summary>In-game interface: player panels, turn timer, power bar, spin, view toggle, messages, pocket call, results.</summary>
    public sealed class HudView : MonoBehaviour
    {
        public PowerBar Power;
        public FineAimStrip FineAim;
        public SpinPad Spin;

        public event Action ToggleViewPressed;
        public event Action MenuPressed;
        public event Action RematchPressed;
        public event Action<int> PocketPressed;

        private Canvas _canvas;
        private readonly PlayerPanel[] _players = new PlayerPanel[2];
        private Text _message;
        private float _messageUntil;
        private CanvasGroup _messageGroup;
        private RectTransform _spinPanel;
        private Image _spinButtonDot;
        private RectTransform _resultPanel;
        private Text _resultTitle, _resultSub;
        private Text _hint;
        private readonly Button[] _pocketButtons = new Button[6];
        private RectTransform _controls;

        private sealed class PlayerPanel
        {
            public RectTransform Root;
            public Text Name;
            public Text Info;
            public Image TimerFill;
            public Image Glow;
            public Image Avatar;
            public Text AvatarLetter;
            public readonly List<Image> BallIcons = new List<Image>();
        }

        public static HudView Build()
        {
            UIFactory.EnsureEventSystem();
            var canvas = UIFactory.CreateCanvas("HUD", 10);
            var hud = canvas.gameObject.AddComponent<HudView>();
            hud._canvas = canvas;
            hud.BuildLayout();
            return hud;
        }

        private void BuildLayout()
        {
            Transform root = _canvas.transform;

            // --- Player panels -------------------------------------------------------------
            _players[0] = BuildPlayerPanel(root, new Vector2(0, 1), new Vector2(0, 1), new Vector2(150, -18), false);
            _players[1] = BuildPlayerPanel(root, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-150, -18), true);

            var title = UIFactory.Anchored("Title", root, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -20), new Vector2(420, 90));
            var t = UIFactory.Label(title, "8 BALL POOL\nVIP", 34, UIFactory.GoldBright, TextAnchor.MiddleCenter, FontStyle.Bold);
            t.lineSpacing = 0.9f;

            _controls = UIFactory.Rect("Controls", root, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            // --- Power bar (left) ---------------------------------------------------------
            var powerRoot = UIFactory.GoldPanel(_controls, "PowerBar", new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(30, -40), new Vector2(110, 700));
            var track = UIFactory.Image(powerRoot, "Track", new Color(0.12f, 0.12f, 0.13f, 1f), UIFactory.Rounded);
            var trt = (RectTransform)track.transform;
            trt.offsetMin = new Vector2(28, 28);
            trt.offsetMax = new Vector2(-28, -28);
            var fill = UIFactory.Image(trt, "Fill", Color.white, UIFactory.GoldGradient);
            fill.type = UnityEngine.UI.Image.Type.Filled;
            fill.fillMethod = UnityEngine.UI.Image.FillMethod.Vertical;
            fill.fillOrigin = (int)UnityEngine.UI.Image.OriginVertical.Top;
            fill.fillAmount = 0;
            // Tick marks
            for (int i = 1; i < 10; i++)
            {
                var tick = UIFactory.Anchored("Tick", trt, new Vector2(0.5f, i / 10f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(40, 2));
                tick.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, 0.35f);
            }
            var powerLabel = UIFactory.Anchored("PowerLabel", powerRoot, new Vector2(0.5f, 0), new Vector2(0.5f, 1), new Vector2(0, -6), new Vector2(160, 40));
            UIFactory.Label(powerLabel, "POWER", 26, UIFactory.Gold, TextAnchor.MiddleCenter, FontStyle.Bold);
            Power = powerRoot.gameObject.AddComponent<PowerBar>();
            Power.Fill = fill;
            Power.Area = trt;

            // --- Fine aim strip (right) ----------------------------------------------------
            var fineRoot = UIFactory.GoldPanel(_controls, "FineAim", new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-30, -40), new Vector2(100, 620));
            var patternGo = new GameObject("Pattern", typeof(RectTransform));
            patternGo.transform.SetParent(fineRoot, false);
            var pattern = patternGo.AddComponent<RawImage>();
            pattern.texture = StripeTexture();
            pattern.uvRect = new Rect(0, 0, 1, 3);
            pattern.raycastTarget = false;
            var prt = (RectTransform)patternGo.transform;
            UIFactory.Stretch(prt);
            prt.offsetMin = new Vector2(12, 12);
            prt.offsetMax = new Vector2(-12, -12);
            FineAim = fineRoot.gameObject.AddComponent<FineAimStrip>();
            FineAim.Pattern = pattern;

            // --- Spin button + panel ---------------------------------------------------------
            var spinButton = UIFactory.Anchored("SpinButton", _controls, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-160, 30), new Vector2(150, 150));
            var sbImg = spinButton.gameObject.AddComponent<Image>();
            sbImg.sprite = UIFactory.CircleSprite;
            sbImg.color = UIFactory.Gold;
            var sbBall = UIFactory.Image(spinButton, "Ball", new Color(0.97f, 0.96f, 0.9f), UIFactory.CircleSprite);
            ((RectTransform)sbBall.transform).offsetMin = new Vector2(8, 8);
            ((RectTransform)sbBall.transform).offsetMax = new Vector2(-8, -8);
            var sbDot = UIFactory.Anchored("Dot", sbBall.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(26, 26));
            _spinButtonDot = sbDot.gameObject.AddComponent<Image>();
            _spinButtonDot.sprite = UIFactory.CircleSprite;
            _spinButtonDot.color = new Color(0.85f, 0.1f, 0.1f);
            var sbButton = spinButton.gameObject.AddComponent<Button>();
            sbButton.targetGraphic = sbImg;
            sbButton.onClick.AddListener(() => _spinPanel.gameObject.SetActive(!_spinPanel.gameObject.activeSelf));

            _spinPanel = UIFactory.Rect("SpinPanel", root, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var dim = _spinPanel.gameObject.AddComponent<Image>();
            dim.color = new Color(0, 0, 0, 0.55f);
            var dimButton = _spinPanel.gameObject.AddComponent<Button>();
            dimButton.transition = Selectable.Transition.None;
            dimButton.onClick.AddListener(() => _spinPanel.gameObject.SetActive(false));
            var bigFrame = UIFactory.Anchored("SpinBall", _spinPanel, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(520, 520));
            var bigFrameImg = bigFrame.gameObject.AddComponent<Image>();
            bigFrameImg.sprite = UIFactory.CircleSprite;
            bigFrameImg.color = UIFactory.Gold;
            var bigBall = UIFactory.Image(bigFrame, "Ball", new Color(0.97f, 0.96f, 0.9f), UIFactory.CircleSprite, true);
            var bbrt = (RectTransform)bigBall.transform;
            bbrt.offsetMin = new Vector2(14, 14);
            bbrt.offsetMax = new Vector2(-14, -14);
            var cross1 = UIFactory.Anchored("CrossH", bbrt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(470, 2));
            cross1.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, 0.2f);
            var cross2 = UIFactory.Anchored("CrossV", bbrt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(2, 470));
            cross2.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, 0.2f);
            var bigDot = UIFactory.Anchored("Dot", bbrt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(64, 64));
            var bigDotImg = bigDot.gameObject.AddComponent<Image>();
            bigDotImg.sprite = UIFactory.CircleSprite;
            bigDotImg.color = new Color(0.85f, 0.1f, 0.1f);
            bigDotImg.raycastTarget = false;
            Spin = bigBall.gameObject.AddComponent<SpinPad>();
            Spin.Ball = bbrt;
            Spin.Dot = bigDot;
            Spin.SpinChanged += v => ((RectTransform)_spinButtonDot.transform).anchoredPosition = v * 50f;
            var spinTitle = UIFactory.Anchored("SpinTitle", _spinPanel, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0), new Vector2(0, 280), new Vector2(800, 60));
            UIFactory.Label(spinTitle, "Drag to set spin  -  tap outside to close", 32, UIFactory.GoldBright);
            UIFactory.Button(_spinPanel, "RESET", new Vector2(0.5f, 0.5f), new Vector2(0, -320), new Vector2(240, 80), () => Spin.SetSpin(Vector2.zero), false, 32);
            _spinPanel.gameObject.SetActive(false);

            // --- View toggle and menu --------------------------------------------------------
            UIFactory.Button(_controls, "2D / 3D", new Vector2(1, 0), new Vector2(-370, 105), new Vector2(200, 90), () => ToggleViewPressed?.Invoke(), false, 34);
            UIFactory.Button(root, "MENU", new Vector2(0, 0), new Vector2(130, 70), new Vector2(200, 80), () => MenuPressed?.Invoke(), false, 30);

            // --- Hint / message ------------------------------------------------------------------
            var hint = UIFactory.Anchored("Hint", root, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 40), new Vector2(1100, 60));
            _hint = UIFactory.Label(hint, "", 30, new Color(1, 1, 1, 0.85f));

            var msg = UIFactory.GoldPanel(root, "Message", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 230), new Vector2(900, 110), false);
            _message = UIFactory.Label(msg, "", 44, UIFactory.GoldBright, TextAnchor.MiddleCenter, FontStyle.Bold);
            _messageGroup = msg.gameObject.AddComponent<CanvasGroup>();
            _messageGroup.alpha = 0;
            _messageGroup.blocksRaycasts = false;

            // --- Pocket call buttons -----------------------------------------------------------
            for (int i = 0; i < 6; i++)
            {
                int index = i;
                var prt2 = UIFactory.Anchored("Pocket" + i, root, Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(120, 120));
                var img = prt2.gameObject.AddComponent<Image>();
                img.sprite = UIFactory.RingSprite;
                img.color = UIFactory.GoldBright;
                var b = prt2.gameObject.AddComponent<Button>();
                b.targetGraphic = img;
                b.onClick.AddListener(() => PocketPressed?.Invoke(index));
                prt2.gameObject.AddComponent<Pulse>();
                prt2.gameObject.SetActive(false);
                _pocketButtons[i] = b;
            }

            // --- Result panel ----------------------------------------------------------------------
            _resultPanel = UIFactory.Rect("Result", root, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            _resultPanel.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, 0.7f);
            var card = UIFactory.GoldPanel(_resultPanel, "Card", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900, 560));
            var rt1 = UIFactory.Anchored("Title", card, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -50), new Vector2(820, 120));
            _resultTitle = UIFactory.Label(rt1, "", 72, UIFactory.GoldBright, TextAnchor.MiddleCenter, FontStyle.Bold);
            var rt2 = UIFactory.Anchored("Sub", card, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -190), new Vector2(820, 100));
            _resultSub = UIFactory.Label(rt2, "", 36, UIFactory.TextLight);
            UIFactory.Button(card, "PLAY AGAIN", new Vector2(0.5f, 0), new Vector2(-200, 110), new Vector2(340, 110), () => RematchPressed?.Invoke(), true, 38);
            UIFactory.Button(card, "MENU", new Vector2(0.5f, 0), new Vector2(200, 110), new Vector2(340, 110), () => MenuPressed?.Invoke(), false, 38);
            _resultPanel.gameObject.SetActive(false);
        }

        private PlayerPanel BuildPlayerPanel(Transform root, Vector2 anchor, Vector2 pivot, Vector2 pos, bool mirrored)
        {
            var p = new PlayerPanel();
            p.Root = UIFactory.GoldPanel(root, "Player", anchor, pivot, pos, new Vector2(560, 150), false);
            p.Glow = UIFactory.Image(p.Root, "ActiveGlow", new Color(1f, 0.85f, 0.4f, 0.0f), UIFactory.Rounded);
            var g = (RectTransform)p.Glow.transform;
            g.offsetMin = new Vector2(-8, -8);
            g.offsetMax = new Vector2(8, 8);
            g.SetAsFirstSibling();

            float side = mirrored ? -1 : 1;
            var avatar = UIFactory.Anchored("Avatar", p.Root, new Vector2(mirrored ? 1 : 0, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(side * 75, 0), new Vector2(110, 110));
            var ring = avatar.gameObject.AddComponent<Image>();
            ring.sprite = UIFactory.CircleSprite;
            ring.color = UIFactory.Gold;
            p.Avatar = UIFactory.Image(avatar, "Face", new Color(0.15f, 0.12f, 0.08f), UIFactory.CircleSprite);
            ((RectTransform)p.Avatar.transform).offsetMin = new Vector2(5, 5);
            ((RectTransform)p.Avatar.transform).offsetMax = new Vector2(-5, -5);
            p.AvatarLetter = UIFactory.Label(avatar, "", 56, UIFactory.GoldBright, TextAnchor.MiddleCenter, FontStyle.Bold);

            var name = UIFactory.Anchored("Name", p.Root, new Vector2(mirrored ? 1 : 0, 1), new Vector2(mirrored ? 1 : 0, 1), new Vector2(side * 145, -12), new Vector2(380, 50));
            p.Name = UIFactory.Label(name, "", 36, UIFactory.TextLight, mirrored ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft, FontStyle.Bold);
            var info = UIFactory.Anchored("Info", p.Root, new Vector2(mirrored ? 1 : 0, 1), new Vector2(mirrored ? 1 : 0, 1), new Vector2(side * 145, -58), new Vector2(380, 40));
            p.Info = UIFactory.Label(info, "", 26, UIFactory.Gold, mirrored ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft);

            for (int i = 0; i < 7; i++)
            {
                var icon = UIFactory.Anchored("BallIcon", p.Root, new Vector2(mirrored ? 1 : 0, 0), new Vector2(0.5f, 0), new Vector2(side * (165 + i * 46), 14), new Vector2(38, 38));
                var img = icon.gameObject.AddComponent<Image>();
                img.sprite = UIFactory.CircleSprite;
                img.color = new Color(1, 1, 1, 0.12f);
                p.BallIcons.Add(img);
            }

            var timerBg = UIFactory.Anchored("TimerBg", p.Root, new Vector2(0.5f, 0), new Vector2(0.5f, 1), new Vector2(0, -6), new Vector2(540, 12));
            timerBg.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, 0.6f);
            var tf = UIFactory.Image(timerBg, "Fill", Color.white, UIFactory.GoldGradient);
            tf.type = UnityEngine.UI.Image.Type.Filled;
            tf.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
            tf.fillAmount = 0;
            p.TimerFill = tf;
            return p;
        }

        private static Texture2D StripeTexture()
        {
            var t = new Texture2D(8, 32, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
            for (int y = 0; y < 32; y++)
                for (int x = 0; x < 8; x++)
                {
                    float v = (y % 8) < 2 ? 0.85f : 0.15f;
                    t.SetPixel(x, y, new Color(UIFactory.Gold.r * v, UIFactory.Gold.g * v, UIFactory.Gold.b * v, 1));
                }
            t.Apply();
            return t;
        }

        // ------------------------------------------------------------------ public API

        public void SetPlayer(int index, string name, string info, char letter)
        {
            _players[index].Name.text = name;
            _players[index].Info.text = info;
            _players[index].AvatarLetter.text = letter.ToString();
        }

        public void SetActivePlayer(int index)
        {
            for (int i = 0; i < 2; i++)
            {
                _players[i].Glow.color = new Color(1f, 0.85f, 0.4f, i == index ? 0.55f : 0f);
                _players[i].TimerFill.fillAmount = i == index ? _players[i].TimerFill.fillAmount : 0f;
            }
        }

        public void SetTimer(int index, float fraction)
        {
            _players[index].TimerFill.fillAmount = fraction;
            _players[index].TimerFill.color = fraction < 0.25f ? new Color(1f, 0.35f, 0.25f) : Color.white;
        }

        /// <summary>Shows the balls each player still needs (coloured) and the ones already potted (faded).</summary>
        public void SetGroups(MatchState match)
        {
            for (int p = 0; p < 2; p++)
            {
                var g = match.Groups[p];
                for (int i = 0; i < 7; i++)
                {
                    var icon = _players[p].BallIcons[i];
                    if (g == BallGroup.None)
                    {
                        icon.color = new Color(1, 1, 1, 0.12f);
                        continue;
                    }
                    int number = g == BallGroup.Solids ? i + 1 : i + 9;
                    bool onTable = !match.Table.Balls[number].Pocketed;
                    Color c = TextureFactory.ColorOf(number);
                    icon.color = onTable ? c : new Color(c.r, c.g, c.b, 0.15f);
                }
                string groupText = g == BallGroup.None ? "Open table" : (g == BallGroup.Solids ? "Solids" : "Stripes");
                if (g != BallGroup.None && match.IsOnEight(p)) groupText = "On the 8 ball";
                _players[p].Info.text = groupText;
            }
        }

        public void ShowMessage(string text, float seconds = 2.2f)
        {
            _message.text = text;
            _messageUntil = Time.unscaledTime + seconds;
        }

        public void SetHint(string text) => _hint.text = text;

        public void SetControlsVisible(bool visible)
        {
            _controls.gameObject.SetActive(visible);
            if (!visible) _spinPanel.gameObject.SetActive(false);
        }

        public void ShowPocketButtons(bool show, Camera cam, Vector3[] pocketWorld, int selected)
        {
            for (int i = 0; i < 6; i++)
            {
                var go = _pocketButtons[i].gameObject;
                go.SetActive(show);
                if (!show) continue;
                Vector3 sp = cam.WorldToScreenPoint(pocketWorld[i]);
                var rt = (RectTransform)go.transform;
                RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)_canvas.transform, sp, null, out Vector2 local);
                var canvasRect = ((RectTransform)_canvas.transform).rect;
                rt.anchoredPosition = local + new Vector2(canvasRect.width * 0.5f, canvasRect.height * 0.5f);
                _pocketButtons[i].targetGraphic.color = i == selected ? new Color(0.3f, 1f, 0.4f) : UIFactory.GoldBright;
            }
        }

        public void ShowResult(string title, string sub)
        {
            _resultTitle.text = title;
            _resultSub.text = sub;
            _resultPanel.gameObject.SetActive(true);
        }

        public void HideResult() => _resultPanel.gameObject.SetActive(false);

        public void SetVisible(bool v) => _canvas.gameObject.SetActive(v);

        private void Update()
        {
            float target = Time.unscaledTime < _messageUntil ? 1f : 0f;
            _messageGroup.alpha = Mathf.MoveTowards(_messageGroup.alpha, target, Time.unscaledDeltaTime * 4f);
        }
    }
}
