using UnityEngine;

namespace PoolVip.Game
{
    /// <summary>Procedural textures so the project needs no imported art to look finished.</summary>
    public static class TextureFactory
    {
        // ------------------------------------------------------------------ noise helpers

        private static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                int h = x * 374761393 + y * 668265263 + seed * 1442695041;
                h = (h ^ (h >> 13)) * 1274126177;
                h ^= h >> 16;
                return (h & 0x7fffffff) / (float)int.MaxValue;
            }
        }

        /// <summary>Tileable value noise (period in cells).</summary>
        private static float TileNoise(float x, float y, int period, int seed)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3 - 2 * fx);
            fy = fy * fy * (3 - 2 * fy);
            int ax = ((x0 % period) + period) % period, ay = ((y0 % period) + period) % period;
            int bx = (ax + 1) % period, by = (ay + 1) % period;
            float a = Hash(ax, ay, seed), b = Hash(bx, ay, seed), c = Hash(ax, by, seed), d = Hash(bx, by, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        private static float Fbm(float u, float v, int basePeriod, int octaves, int seed)
        {
            float sum = 0, amp = 0.5f, norm = 0;
            int period = basePeriod;
            for (int o = 0; o < octaves; o++)
            {
                sum += TileNoise(u * period, v * period, period, seed + o * 31) * amp;
                norm += amp;
                amp *= 0.5f;
                period *= 2;
            }
            return sum / norm;
        }

        private static Texture2D NewTexture(int w, int h, string name, bool repeat = true)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, true)
            {
                name = name,
                wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 8
            };
            return t;
        }

        // ------------------------------------------------------------------ table textures

        /// <summary>Worsted cloth: fine weave and soft colour variation.</summary>
        public static Texture2D Cloth(Color baseColor, int size = 512)
        {
            var t = NewTexture(size, size, "Cloth");
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size, v = (float)y / size;
                    float n = Fbm(u, v, 8, 4, 11);
                    float fiber = TileNoise(u * 256, v * 64, 256, 3) * 0.5f + TileNoise(u * 64, v * 256, 64, 5) * 0.5f;
                    float weave = ((x + y) % 2 == 0) ? 1.02f : 0.98f;
                    float k = (0.90f + n * 0.14f + (fiber - 0.5f) * 0.07f) * weave;
                    px[y * size + x] = (Color32)(baseColor * k);
                }
            }
            t.SetPixels32(px);
            t.Apply(true);
            return t;
        }

        /// <summary>Mahogany-style wood grain running along U.</summary>
        public static Texture2D Wood(Color dark, Color light, int size = 512)
        {
            var t = NewTexture(size, size, "Wood");
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size, v = (float)y / size;
                    float warp = Fbm(u, v, 4, 4, 21) * 6f;
                    float rings = Mathf.Sin((v * 18f + warp) * Mathf.PI * 2f) * 0.5f + 0.5f;
                    rings = Mathf.Pow(rings, 3f);
                    float pores = TileNoise(u * 128, v * 512, 128, 9);
                    float k = Mathf.Clamp01(rings * 0.6f + Fbm(u, v, 16, 3, 41) * 0.3f + pores * 0.1f);
                    px[y * size + x] = (Color32)Color.Lerp(dark, light, k);
                }
            }
            t.SetPixels32(px);
            t.Apply(true);
            return t;
        }

        public static Texture2D Leather(Color baseColor, int size = 256)
        {
            var t = NewTexture(size, size, "Leather");
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size, v = (float)y / size;
                    float n = Fbm(u, v, 16, 3, 77);
                    float cells = TileNoise(u * 48, v * 48, 48, 13);
                    px[y * size + x] = (Color32)(baseColor * (0.8f + n * 0.25f + cells * 0.1f));
                }
            t.SetPixels32(px);
            t.Apply(true);
            return t;
        }

        /// <summary>Dark patterned lounge carpet with a faint gold motif.</summary>
        public static Texture2D Carpet(int size = 512)
        {
            var t = NewTexture(size, size, "Carpet");
            var px = new Color32[size * size];
            Color baseC = new Color(0.07f, 0.03f, 0.035f);
            Color motif = new Color(0.25f, 0.18f, 0.06f);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size, v = (float)y / size;
                    float n = Fbm(u, v, 8, 4, 5);
                    float du = Mathf.Abs(Mathf.Repeat(u * 4, 1) - 0.5f), dv = Mathf.Abs(Mathf.Repeat(v * 4, 1) - 0.5f);
                    float diamond = Mathf.Abs(du + dv - 0.35f) < 0.02f ? 1f : 0f;
                    px[y * size + x] = (Color32)(Color.Lerp(baseC, motif, diamond * 0.8f) * (0.85f + n * 0.3f));
                }
            t.SetPixels32(px);
            t.Apply(true);
            return t;
        }

        // ------------------------------------------------------------------ balls

        public static readonly Color[] BallColors =
        {
            new Color(0.97f, 0.95f, 0.88f), // 0 cue (ivory white)
            new Color(0.98f, 0.76f, 0.05f), // 1 yellow
            new Color(0.05f, 0.22f, 0.70f), // 2 blue
            new Color(0.85f, 0.08f, 0.07f), // 3 red
            new Color(0.38f, 0.10f, 0.55f), // 4 purple
            new Color(0.98f, 0.42f, 0.04f), // 5 orange
            new Color(0.03f, 0.50f, 0.22f), // 6 green
            new Color(0.50f, 0.10f, 0.08f), // 7 maroon
            new Color(0.03f, 0.03f, 0.03f), // 8 black
        };

        public static Color ColorOf(int number) => number <= 8 ? BallColors[number] : BallColors[number - 8];

        // 5x7 digit glyphs, top row first.
        private static readonly string[] Digits =
        {
            "01110100011001110101110011000101110", // 0
            "00100011000010000100001000010001110", // 1
            "01110100010000100010001000100011111", // 2
            "11111000100010000010000011000101110", // 3
            "00010001100101010010111110001000010", // 4
            "11111100001111000001000011000101110", // 5
            "00110010001000011110100011000101110", // 6
            "11111000010001000100010000100001000", // 7
            "01110100011000101110100011000101110", // 8
            "01110100011000101111000010001001100", // 9
        };

        private static bool GlyphPixel(int digit, float gx, float gy)
        {
            // gx, gy in 0..1 inside the glyph box, gy = 0 at the top.
            if (gx < 0 || gx >= 1 || gy < 0 || gy >= 1) return false;
            int cx = Mathf.FloorToInt(gx * 5), cy = Mathf.FloorToInt(gy * 7);
            return Digits[digit][cy * 5 + cx] == '1';
        }

        /// <summary>Equirectangular ball texture (matches MeshBuilder.AddSphere UVs).</summary>
        public static Texture2D Ball(int number, int width = 384)
        {
            int height = width / 2;
            var t = NewTexture(width, height, "Ball" + number, false);
            t.wrapModeU = TextureWrapMode.Repeat;
            var px = new Color32[width * height];
            Color white = BallColors[0];
            Color color = ColorOf(number);
            bool stripe = number >= 9;
            const float circleRadius = 0.40f; // radians
            string label = number.ToString();
            const int ss = 2; // supersampling for crisp edges

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    Color acc = Color.black;
                    for (int sy = 0; sy < ss; sy++)
                        for (int sx = 0; sx < ss; sx++)
                        {
                            float u = (x + (sx + 0.5f) / ss) / width;
                            float v = (y + (sy + 0.5f) / ss) / height;
                            acc += SampleBall(number, u, v, white, color, stripe, circleRadius, label);
                        }
                    acc /= ss * ss;
                    px[y * width + x] = (Color32)acc;
                }
            }
            t.SetPixels32(px);
            t.Apply(true);
            return t;
        }

        private static Color SampleBall(int number, float u, float v, Color white, Color color, bool stripe, float circleRadius, string label)
        {
            float lon = u * Mathf.PI * 2f;
            float lat = Mathf.Lerp(-Mathf.PI / 2, Mathf.PI / 2, v);
            var p = new Vector3(Mathf.Cos(lat) * Mathf.Cos(lon), Mathf.Sin(lat), Mathf.Cos(lat) * Mathf.Sin(lon));

            if (number == 0) return white;

            Color surface = stripe ? (Mathf.Abs(p.y) < 0.52f ? color : white) : color;

            // Number circles on opposite sides (+X and -X).
            for (int side = 0; side < 2; side++)
            {
                Vector3 c = side == 0 ? Vector3.right : Vector3.left;
                Vector3 east = side == 0 ? Vector3.forward : Vector3.back;
                float cos = Vector3.Dot(p, c);
                if (cos <= 0) continue;
                float ang = Mathf.Acos(Mathf.Clamp(cos, -1f, 1f));
                if (ang > circleRadius) continue;

                surface = white;
                float lx = Vector3.Dot(p, east) / cos;   // gnomonic coordinates, right
                float ly = Vector3.Dot(p, Vector3.up) / cos; // up
                float glyphH = 0.36f;
                float glyphW = glyphH * 5f / 7f;
                float gap = glyphW * 0.25f;
                float totalW = label.Length * glyphW + (label.Length - 1) * gap;
                float left = -totalW / 2f;
                for (int i = 0; i < label.Length; i++)
                {
                    float gx = (lx - (left + i * (glyphW + gap))) / glyphW;
                    float gy = (glyphH / 2f - ly) / glyphH;
                    if (GlyphPixel(label[i] - '0', gx, gy)) return new Color(0.05f, 0.05f, 0.05f);
                }
                return surface;
            }
            return surface;
        }

        // ------------------------------------------------------------------ UI sprites

        public static Sprite Circle(int size, bool ring = false, float ringWidth = 0.12f)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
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

        /// <summary>Rounded rectangle sprite with 9-slice borders.</summary>
        public static Sprite RoundedRect(int size = 64, int radius = 18)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float cx = Mathf.Clamp(x + 0.5f, radius, size - radius);
                    float cy = Mathf.Clamp(y + 0.5f, radius, size - radius);
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
                    float a = Mathf.Clamp01(radius - d + 0.5f);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            t.SetPixels32(px);
            t.Apply();
            return Sprite.Create(t, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect,
                new Vector4(radius, radius, radius, radius));
        }

        /// <summary>Vertical gradient used for gold buttons and the power bar.</summary>
        public static Sprite Gradient(Color top, Color bottom, int height = 64)
        {
            var t = new Texture2D(4, height, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < height; y++)
            {
                Color c = Color.Lerp(bottom, top, (float)y / (height - 1));
                for (int x = 0; x < 4; x++) t.SetPixel(x, y, c);
            }
            t.Apply();
            return Sprite.Create(t, new Rect(0, 0, 4, height), new Vector2(0.5f, 0.5f));
        }
    }
}
