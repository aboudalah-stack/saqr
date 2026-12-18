using System;

namespace PoolVip.Core
{
    /// <summary>A cue's look. Colours are RGB 0..1. Unlocked by Saqr VIP level and player level.</summary>
    public sealed class CueStyle
    {
        public string Id, Name;
        public float[] Shaft, Forearm, Butt, Rings, Wrap, Tip;
        public bool Metal;      // gold or chrome rings shine
        public int VipNeeded;
        public int LevelNeeded;

        public bool Unlocked(int vip, int level) => vip >= VipNeeded && level >= LevelNeeded;
    }

    /// <summary>The cue shop. Cues are cosmetic: online the Saqr server simulates every shot, so no cue changes the physics.</summary>
    public static class CueCatalog
    {
        private static float[] C(float r, float g, float b) => new[] { r, g, b };

        public static readonly CueStyle[] All =
        {
            new CueStyle { Id = "classic", Name = "Classic Maple", Shaft = C(0.85f, 0.72f, 0.52f), Forearm = C(0.07f, 0.04f, 0.03f), Butt = C(0.07f, 0.04f, 0.03f), Rings = C(0.83f, 0.69f, 0.22f), Wrap = C(0.06f, 0.06f, 0.06f), Tip = C(0.15f, 0.35f, 0.65f), Metal = true },
            new CueStyle { Id = "walnut", Name = "Walnut", LevelNeeded = 3, Shaft = C(0.82f, 0.68f, 0.48f), Forearm = C(0.30f, 0.17f, 0.09f), Butt = C(0.22f, 0.12f, 0.06f), Rings = C(0.9f, 0.9f, 0.88f), Wrap = C(0.35f, 0.2f, 0.1f), Tip = C(0.15f, 0.35f, 0.65f), Metal = true },
            new CueStyle { Id = "ruby", Name = "Ruby", VipNeeded = 1, Shaft = C(0.86f, 0.74f, 0.55f), Forearm = C(0.45f, 0.02f, 0.06f), Butt = C(0.25f, 0.01f, 0.03f), Rings = C(0.83f, 0.69f, 0.22f), Wrap = C(0.1f, 0.02f, 0.03f), Tip = C(0.15f, 0.35f, 0.65f), Metal = true },
            new CueStyle { Id = "sapphire", Name = "Sapphire", VipNeeded = 2, Shaft = C(0.86f, 0.74f, 0.55f), Forearm = C(0.03f, 0.12f, 0.45f), Butt = C(0.02f, 0.06f, 0.25f), Rings = C(0.85f, 0.86f, 0.9f), Wrap = C(0.02f, 0.04f, 0.12f), Tip = C(0.15f, 0.35f, 0.65f), Metal = true },
            new CueStyle { Id = "emerald", Name = "Emerald", VipNeeded = 3, LevelNeeded = 5, Shaft = C(0.86f, 0.74f, 0.55f), Forearm = C(0.02f, 0.35f, 0.18f), Butt = C(0.01f, 0.18f, 0.09f), Rings = C(0.83f, 0.69f, 0.22f), Wrap = C(0.02f, 0.1f, 0.05f), Tip = C(0.15f, 0.35f, 0.65f), Metal = true },
            new CueStyle { Id = "black-gold", Name = "Black Gold VIP", VipNeeded = 5, Shaft = C(0.12f, 0.1f, 0.09f), Forearm = C(0.02f, 0.02f, 0.02f), Butt = C(0.83f, 0.69f, 0.22f), Rings = C(1f, 0.85f, 0.4f), Wrap = C(0.02f, 0.02f, 0.02f), Tip = C(0.1f, 0.1f, 0.1f), Metal = true },
            new CueStyle { Id = "royal", Name = "Royal Falcon", VipNeeded = 8, LevelNeeded = 10, Shaft = C(0.93f, 0.86f, 0.7f), Forearm = C(0.83f, 0.69f, 0.22f), Butt = C(0.36f, 0.05f, 0.4f), Rings = C(1f, 0.9f, 0.5f), Wrap = C(0.2f, 0.03f, 0.22f), Tip = C(0.15f, 0.35f, 0.65f), Metal = true },
            new CueStyle { Id = "diamond", Name = "Diamond Legend", VipNeeded = 12, Shaft = C(0.95f, 0.95f, 0.97f), Forearm = C(0.75f, 0.8f, 0.9f), Butt = C(0.05f, 0.05f, 0.08f), Rings = C(0.92f, 0.95f, 1f), Wrap = C(0.08f, 0.08f, 0.12f), Tip = C(0.05f, 0.05f, 0.05f), Metal = true },
        };

        public static CueStyle Find(string id)
        {
            foreach (var c in All) if (c.Id == id) return c;
            return All[0];
        }

        public static string Requirement(CueStyle c)
        {
            if (c.VipNeeded > 0 && c.LevelNeeded > 0) return "VIP " + c.VipNeeded + " + Level " + c.LevelNeeded;
            if (c.VipNeeded > 0) return "VIP " + c.VipNeeded;
            if (c.LevelNeeded > 0) return "Level " + c.LevelNeeded;
            return "Free";
        }
    }
}
