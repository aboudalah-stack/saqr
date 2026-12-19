using UnityEngine;

namespace SaqrRoyal.Game
{
    /// <summary>Makes the few textures the interface needs, so the project ships without image files.</summary>
    public static class Sprites
    {
        private static Texture2D New(int w, int h) =>
            new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };

        public static Sprite Circle(int size, bool ring = false, float ringWidth = 0.12f)
        {
            var t = New(size, size);
            var px = new Color32[size * size];
            float r = size * 0.5f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r)) / r;
                    float a = Mathf.Clamp01((1f - d) * size * 0.5f);
                    if (ring) a *= Mathf.Clamp01((d - (1f - ringWidth)) * size * 0.5f);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            t.SetPixels32(px);
            t.Apply();
            return Sprite.Create(t, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        /// <summary>Rounded rectangle, 9-sliced so it stretches to any size.</summary>
        public static Sprite RoundedRect(int size, int radius)
        {
            var t = New(size, size);
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float cx = Mathf.Clamp(x + 0.5f, radius, size - radius);
                    float cy = Mathf.Clamp(y + 0.5f, radius, size - radius);
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(radius - d + 0.5f) * 255));
                }
            t.SetPixels32(px);
            t.Apply();
            return Sprite.Create(t, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect,
                new Vector4(radius, radius, radius, radius));
        }

        /// <summary>A stadium shape (the poker table): half circles joined by straight sides.</summary>
        public static Sprite Oval(int w, int h)
        {
            var t = New(w, h);
            var px = new Color32[w * h];
            float r = h * 0.5f;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float cx = Mathf.Clamp(x + 0.5f, r, w - r);
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, r));
                    px[y * w + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(r - d + 0.5f) * 255));
                }
            t.SetPixels32(px);
            t.Apply();
            return Sprite.Create(t, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }

        public static Sprite Gradient(Color top, Color bottom, int height = 64)
        {
            var t = New(4, height);
            for (int y = 0; y < height; y++)
            {
                var c = Color.Lerp(bottom, top, (float)y / (height - 1));
                for (int x = 0; x < 4; x++) t.SetPixel(x, y, c);
            }
            t.Apply();
            return Sprite.Create(t, new Rect(0, 0, 4, height), new Vector2(0.5f, 0.5f));
        }

        /// <summary>Glow in the middle fading to dark edges (screen backgrounds and felt).</summary>
        public static Sprite Radial(int size, Color centre, Color edge)
        {
            var t = New(size, size);
            float r = size * 0.5f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Mathf.Clamp01(Vector2.Distance(new Vector2(x, y), new Vector2(r, r * 1.1f)) / (r * 1.3f));
                    t.SetPixel(x, y, Color.Lerp(centre, edge, d * d));
                }
            t.Apply();
            return Sprite.Create(t, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }
    }
}
