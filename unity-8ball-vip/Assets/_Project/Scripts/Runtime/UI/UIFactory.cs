using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PoolVip.Game
{
    /// <summary>Builds the black and gold VIP interface in code (no prefabs needed).</summary>
    public static class UIFactory
    {
        public static readonly Color Gold = new Color(0.86f, 0.70f, 0.25f);
        public static readonly Color GoldBright = new Color(1f, 0.86f, 0.42f);
        public static readonly Color GoldDark = new Color(0.55f, 0.40f, 0.10f);
        public static readonly Color Panel = new Color(0.03f, 0.03f, 0.035f, 0.88f);
        public static readonly Color PanelSolid = new Color(0.05f, 0.05f, 0.06f, 1f);
        public static readonly Color TextLight = new Color(0.96f, 0.93f, 0.85f);

        private static Font _font;
        private static Sprite _rounded, _circle, _ring, _goldGradient;

        public static Font Font
        {
            get
            {
                if (_font != null) return _font;
                _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                if (_font == null) _font = Font.CreateDynamicFontFromOSFont(new[] { "Roboto", "Arial", "Helvetica" }, 32);
                return _font;
            }
        }

        public static Sprite Rounded => _rounded != null ? _rounded : (_rounded = TextureFactory.RoundedRect(64, 18));
        public static Sprite CircleSprite => _circle != null ? _circle : (_circle = TextureFactory.Circle(128));
        public static Sprite RingSprite => _ring != null ? _ring : (_ring = TextureFactory.Circle(128, true, 0.1f));
        public static Sprite GoldGradient => _goldGradient != null ? _goldGradient : (_goldGradient = TextureFactory.Gradient(GoldBright, GoldDark));

        public static Canvas CreateCanvas(string name, int sortOrder)
        {
            var go = new GameObject(name);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortOrder;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 1f;
            go.AddComponent<GraphicRaycaster>();
            return canvas;
        }

        public static void EnsureEventSystem()
        {
            if (Object.FindObjectOfType<EventSystem>() != null) return;
            var go = new GameObject("EventSystem");
            go.AddComponent<EventSystem>();
            go.AddComponent<StandaloneInputModule>();
        }

        public static RectTransform Rect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
            return rt;
        }

        /// <summary>Rect anchored at a point with a fixed size.</summary>
        public static RectTransform Anchored(string name, Transform parent, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
            return rt;
        }

        public static Image Image(Transform parent, string name, Color color, Sprite sprite = null, bool raycast = false)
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

        /// <summary>Black panel with a thin gold frame.</summary>
        public static RectTransform GoldPanel(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, bool raycast = true)
        {
            var rt = Anchored(name, parent, anchor, pivot, pos, size);
            var frame = rt.gameObject.AddComponent<Image>();
            frame.sprite = Rounded;
            frame.type = UnityEngine.UI.Image.Type.Sliced;
            frame.color = Gold;
            frame.raycastTarget = raycast;
            var inner = Image(rt, "Inner", Panel, Rounded);
            var irt = (RectTransform)inner.transform;
            irt.offsetMin = new Vector2(3, 3);
            irt.offsetMax = new Vector2(-3, -3);
            return rt;
        }

        public static Text Label(Transform parent, string text, int size, Color color, TextAnchor align = TextAnchor.MiddleCenter, FontStyle style = FontStyle.Normal)
        {
            var go = new GameObject("Label", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<Text>();
            t.font = Font;
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.fontStyle = style;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            Stretch((RectTransform)go.transform);
            var shadow = go.AddComponent<Shadow>();
            shadow.effectColor = new Color(0, 0, 0, 0.7f);
            shadow.effectDistance = new Vector2(2, -2);
            return t;
        }

        /// <summary>Gold gradient button with dark text, or dark button with gold text.</summary>
        public static Button Button(Transform parent, string text, Vector2 anchor, Vector2 pos, Vector2 size, System.Action onClick, bool primary = true, int fontSize = 40)
        {
            var rt = Anchored("Button_" + text, parent, anchor, new Vector2(0.5f, 0.5f), pos, size);
            var frame = rt.gameObject.AddComponent<Image>();
            frame.sprite = Rounded;
            frame.type = UnityEngine.UI.Image.Type.Sliced;
            frame.color = primary ? GoldBright : Gold;
            var fill = Image(rt, "Fill", primary ? Color.white : PanelSolid, primary ? GoldGradient : Rounded);
            if (primary) { fill.sprite = GoldGradient; fill.type = UnityEngine.UI.Image.Type.Simple; }
            var frt = (RectTransform)fill.transform;
            frt.offsetMin = new Vector2(3, 3);
            frt.offsetMax = new Vector2(-3, -3);
            var label = Label(rt, text, fontSize, primary ? new Color(0.12f, 0.08f, 0.02f) : GoldBright, TextAnchor.MiddleCenter, FontStyle.Bold);
            if (primary) Object.Destroy(label.GetComponent<Shadow>());
            var b = rt.gameObject.AddComponent<Button>();
            b.targetGraphic = frame;
            var colors = b.colors;
            colors.pressedColor = new Color(0.8f, 0.8f, 0.8f);
            colors.disabledColor = new Color(0.4f, 0.4f, 0.4f, 0.6f);
            b.colors = colors;
            if (onClick != null) b.onClick.AddListener(() => onClick());
            return b;
        }

        public static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }
    }
}
