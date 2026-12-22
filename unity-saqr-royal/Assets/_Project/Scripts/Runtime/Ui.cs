using System;
using SaqrRoyal.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SaqrRoyal.Game
{
    /// <summary>
    /// The whole interface is built in code (no prefabs needed): deep purple night background, gold frames and
    /// buttons, green felt tables. Colours, names and optional pictures come from Theme.cs.
    /// </summary>
    public static class Ui
    {
        public static Color Night => Theme.Night;
        public static Color NightDeep => Theme.NightDeep;
        public static Color Purple => Theme.Purple;
        public static Color PurpleLight => Theme.PurpleLight;
        public static Color Gold => Theme.Gold;
        public static Color GoldDark => Theme.GoldDark;
        public static Color Panel => Theme.Panel;
        public static Color Text => Theme.Text;
        public static Color TextDim => Theme.TextDim;
        public static Color Green => Theme.Green;
        public static Color Red => Theme.Red;
        public static Color Blue => Theme.Blue;
        public static Color Felt => Theme.Felt;

        private static Font _font;
        private static Sprite _rounded, _circle, _ring, _oval, _gold, _purple, _bg;

        /// <summary>Phone font with Arabic letters (Android: Noto Naskh Arabic; iPhone: Geeza / Arial).</summary>
        public static Font Font
        {
            get
            {
                if (_font != null) return _font;
                _font = Font.CreateDynamicFontFromOSFont(new[] { "Roboto", "Noto Naskh Arabic", "Noto Sans Arabic", "Arial", "Geeza Pro", "Tahoma" }, 32);
                if (_font == null) _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                return _font;
            }
        }

        public static Sprite Rounded => _rounded ? _rounded : (_rounded = Sprites.RoundedRect(64, 22));
        public static Sprite Circle => _circle ? _circle : (_circle = Sprites.Circle(128));
        public static Sprite Ring => _ring ? _ring : (_ring = Sprites.Circle(128, true, 0.12f));
        public static Sprite Oval => _oval ? _oval : (_oval = Sprites.Oval(512, 256));
        public static Sprite GoldGradient => _gold ? _gold : (_gold = Sprites.Gradient(new Color(1f, 0.90f, 0.50f), GoldDark));
        public static Sprite PurpleGradient => _purple ? _purple : (_purple = Sprites.Gradient(PurpleLight, Purple));
        public static Sprite Background => _bg ? _bg : (_bg = Sprites.Radial(256, Theme.BackgroundGlow, NightDeep));

        /// <summary>Puts a Theme picture on an image when one exists. Returns true when it did.</summary>
        public static bool UseArt(Image img, string name)
        {
            var art = Theme.Art(name);
            if (art == null) return false;
            img.sprite = art; img.type = UnityEngine.UI.Image.Type.Simple; img.color = Color.white;
            return true;
        }

        public static Canvas CreateCanvas(string name, int order)
        {
            var go = new GameObject(name);
            var c = go.AddComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = order;
            var s = go.AddComponent<CanvasScaler>();
            s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            s.referenceResolution = new Vector2(1920, 1080);
            s.matchWidthOrHeight = 1f;
            go.AddComponent<GraphicRaycaster>();
            return c;
        }

        public static void EnsureEventSystem()
        {
            if (UnityEngine.Object.FindObjectOfType<EventSystem>() != null) return;
            var go = new GameObject("EventSystem");
            go.AddComponent<EventSystem>();
            go.AddComponent<StandaloneInputModule>();
        }

        // ---------------------------------------------------------------- layout

        public static RectTransform Fill(string name, Transform parent)
        {
            var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            Stretch(rt);
            return rt;
        }

        /// <summary>A box of a fixed size placed at an anchor (0..1) with an offset in canvas pixels.</summary>
        public static RectTransform Box(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, Vector2? pivot = null)
        {
            var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot ?? new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        public static void Stretch(RectTransform rt, float inset = 0)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(inset, inset);
            rt.offsetMax = new Vector2(-inset, -inset);
        }

        public static void Clear(Transform t)
        {
            for (int i = t.childCount - 1; i >= 0; i--) UnityEngine.Object.Destroy(t.GetChild(i).gameObject);
        }

        // ---------------------------------------------------------------- pieces

        public static Image Image(Transform parent, Color color, Sprite sprite = null, bool raycast = false, string name = "Image")
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.color = color;
            img.sprite = sprite;
            if (sprite != null && sprite.border.sqrMagnitude > 0) img.type = UnityEngine.UI.Image.Type.Sliced;
            img.raycastTarget = raycast;
            Stretch((RectTransform)go.transform);
            return img;
        }

        /// <summary>Dark panel with a gold frame.</summary>
        public static RectTransform Frame(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, Color? fill = null)
        {
            var rt = Box(name, parent, anchor, pos, size);
            var f = rt.gameObject.AddComponent<Image>();
            f.sprite = Rounded; f.type = UnityEngine.UI.Image.Type.Sliced; f.color = Gold;
            var inner = Image(rt, fill ?? Panel, Rounded, false, "Inner");
            Stretch((RectTransform)inner.transform, 4);
            return rt;
        }

        /// <summary>Text that fixes Arabic letter joining and order for Unity's text renderer.</summary>
        public static Text Label(Transform parent, string text, int size, Color color, TextAnchor align = TextAnchor.MiddleCenter, bool bold = false)
        {
            var go = new GameObject("Label", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<Text>();
            t.font = Font;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.text = ArabicText.Fix(text ?? "");
            Stretch((RectTransform)go.transform);
            var sh = go.AddComponent<Shadow>();
            sh.effectColor = new Color(0, 0, 0, 0.6f);
            sh.effectDistance = new Vector2(2, -2);
            return t;
        }

        public static void Set(Text t, string text) { if (t != null) t.text = ArabicText.Fix(text ?? ""); }

        public enum Style { Gold, Purple, Green, Red, Blue, Dark }

        public static Button Button(Transform parent, string text, Vector2 anchor, Vector2 pos, Vector2 size, Action onClick, Style style = Style.Gold, int fontSize = 38)
        {
            var rt = Box("Btn " + text, parent, anchor, pos, size);
            var frame = rt.gameObject.AddComponent<Image>();
            frame.sprite = Rounded; frame.type = UnityEngine.UI.Image.Type.Sliced;
            frame.color = style == Style.Gold ? new Color(1f, 0.93f, 0.6f) : Gold;
            var fill = Image(rt, Color.white, null, false, "Fill");
            Stretch((RectTransform)fill.transform, 3);
            switch (style)
            {
                case Style.Gold: fill.sprite = GoldGradient; break;
                case Style.Purple: fill.sprite = PurpleGradient; break;
                default:
                    fill.sprite = Rounded; fill.type = UnityEngine.UI.Image.Type.Sliced;
                    fill.color = style == Style.Green ? Green : style == Style.Red ? Red : style == Style.Blue ? Blue : Panel;
                    break;
            }
            var label = Label(rt, text, fontSize, style == Style.Gold ? new Color(0.22f, 0.10f, 0.02f) : Text, TextAnchor.MiddleCenter, true);
            if (style == Style.Gold) UnityEngine.Object.Destroy(label.GetComponent<Shadow>());
            var b = rt.gameObject.AddComponent<Button>();
            b.targetGraphic = frame;
            var c = b.colors;
            c.pressedColor = new Color(0.75f, 0.75f, 0.75f);
            c.disabledColor = new Color(0.45f, 0.45f, 0.45f, 0.7f);
            b.colors = c;
            if (onClick != null) b.onClick.AddListener(() => { Sfx.Play(Sfx.Click); onClick(); });
            return b;
        }

        public static Text ButtonLabel(Button b) => b.GetComponentInChildren<Text>();

        /// <summary>Invisible tap area over any element.</summary>
        public static Button Tap(RectTransform rt, Action onClick)
        {
            var img = rt.GetComponent<Image>();
            if (img == null) { img = rt.gameObject.AddComponent<Image>(); img.color = new Color(0, 0, 0, 0); }
            img.raycastTarget = true;
            var b = rt.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            b.onClick.AddListener(() => { Sfx.Play(Sfx.Click); onClick(); });
            return b;
        }

        /// <summary>A round coin icon (gold disc with an "S").</summary>
        public static RectTransform Coin(Transform parent, Vector2 anchor, Vector2 pos, float size)
        {
            var rt = Box("Coin", parent, anchor, pos, new Vector2(size, size));
            var outer = rt.gameObject.AddComponent<Image>();
            outer.sprite = Circle; outer.color = GoldDark;
            var inner = Image(rt, Gold, Circle);
            Stretch((RectTransform)inner.transform, size * 0.1f);
            Label(rt, "S", (int)(size * 0.55f), GoldDark, TextAnchor.MiddleCenter, true);
            return rt;
        }

        /// <summary>A poker chip in one of the chip colours.</summary>
        public static RectTransform Chip(Transform parent, Vector2 anchor, Vector2 pos, float size, double value)
        {
            var rt = Box("Chip", parent, anchor, pos, new Vector2(size, size));
            var outer = rt.gameObject.AddComponent<Image>();
            outer.sprite = Circle; outer.color = ChipColor(value);
            var edge = Theme.Art("chip_edge");
            if (edge != null) Image(rt, Color.white, edge, false, "Edge");
            else
            {
                var ring = Image(rt, new Color(1, 1, 1, 0.85f), Ring);
                Stretch((RectTransform)ring.transform, size * 0.12f);
            }
            Label(rt, Coins.Short(value), (int)(size * 0.30f), Color.white, TextAnchor.MiddleCenter, true);
            return rt;
        }

        public static Color ChipColor(double v)
        {
            if (v >= 100000000) return new Color(0.10f, 0.10f, 0.12f);
            if (v >= 10000000) return new Color(0.85f, 0.65f, 0.10f);
            if (v >= 1000000) return new Color(0.10f, 0.65f, 0.70f);
            if (v >= 500000) return new Color(0.62f, 0.20f, 0.78f);
            if (v >= 100000) return new Color(0.15f, 0.38f, 0.85f);
            if (v >= 50000) return new Color(0.12f, 0.58f, 0.30f);
            if (v >= 10000) return new Color(0.90f, 0.50f, 0.08f);
            return new Color(0.82f, 0.10f, 0.32f);
        }

        /// <summary>Round avatar with the first letter of the name.</summary>
        public static RectTransform Avatar(Transform parent, Vector2 anchor, Vector2 pos, float size, string name, Color ring)
        {
            var rt = Box("Avatar", parent, anchor, pos, new Vector2(size, size));
            var outer = rt.gameObject.AddComponent<Image>();
            outer.sprite = Circle; outer.color = ring;
            var inner = Image(rt, Purple, Circle);
            Stretch((RectTransform)inner.transform, size * 0.06f);
            string first = string.IsNullOrEmpty(name) ? "?" : name.Substring(0, 1);
            Label(rt, first, (int)(size * 0.45f), Text, TextAnchor.MiddleCenter, true);
            return rt;
        }

        /// <summary>A horizontal slider with a gold handle.</summary>
        public static Slider Slider(Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, Action<float> onChange)
        {
            var rt = Box("Slider", parent, anchor, pos, size);
            var bg = Image(rt, new Color(0, 0, 0, 0.55f), Rounded, true, "Background");
            var bgrt = (RectTransform)bg.transform;
            bgrt.anchorMin = new Vector2(0, 0.3f); bgrt.anchorMax = new Vector2(1, 0.7f); bgrt.offsetMin = bgrt.offsetMax = Vector2.zero;
            var area = Box("Fill Area", rt, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            area.anchorMin = new Vector2(0, 0.3f); area.anchorMax = new Vector2(1, 0.7f); area.offsetMin = new Vector2(10, 0); area.offsetMax = new Vector2(-10, 0);
            var fill = Image(area, Gold, Rounded, false, "Fill");
            var hArea = Box("Handle Area", rt, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            hArea.anchorMin = Vector2.zero; hArea.anchorMax = Vector2.one; hArea.offsetMin = new Vector2(size.y * 0.5f, 0); hArea.offsetMax = new Vector2(-size.y * 0.5f, 0);
            var handle = Box("Handle", hArea, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size.y, 0));
            handle.anchorMin = new Vector2(0, 0); handle.anchorMax = new Vector2(0, 1);
            var hImg = handle.gameObject.AddComponent<Image>();
            hImg.sprite = Circle; hImg.color = Color.white;
            var s = rt.gameObject.AddComponent<Slider>();
            s.fillRect = (RectTransform)fill.transform;
            s.handleRect = handle;
            s.targetGraphic = hImg;
            s.direction = UnityEngine.UI.Slider.Direction.LeftToRight;
            if (onChange != null) s.onValueChanged.AddListener(v => onChange(v));
            return s;
        }

        /// <summary>A dark panel that covers the screen and swallows taps behind it.</summary>
        public static RectTransform Modal(Transform parent, string name, Vector2 size)
        {
            var cover = Fill(name, parent);
            var dim = cover.gameObject.AddComponent<Image>();
            dim.color = new Color(0, 0, 0, 0.6f);
            Frame(cover, "Panel", new Vector2(0.5f, 0.5f), Vector2.zero, size);
            return cover;
        }
    }
}
