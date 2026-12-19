using System.Collections.Generic;
using UnityEngine;

namespace SaqrRoyal.Game
{
    /// <summary>
    /// EVERYTHING YOU MAY WANT TO RE-SKIN IS HERE: names, colours and pictures.
    ///
    /// Pictures: drop a PNG or JPG into Assets/Resources/Theme/ with one of the names below (no extension in the
    /// code) and the game uses it instead of the drawn-in-code look. Leave a file out and the code look stays.
    ///   background     full-screen background (1920x1080)
    ///   logo           the logo on the sign-in screen and the lobby
    ///   tile_poker     the Texas tile in the lobby (680x520)
    ///   tile_pirate    the Pirate vs Lady tile in the lobby (680x520)
    ///   poker_table    the Texas table (1560x760, transparent around the oval)
    ///   pirate_table   the Pirate vs Lady background (1920x1080)
    ///   card_back      the back of the cards (100x140)
    ///   icon_gift, icon_wheel, icon_ranking, icon_profile, icon_settings   the round lobby buttons (96x96)
    /// </summary>
    public static class Theme
    {
        // ---------------------------------------------------------------- names
        public static string AppName = "صقر رويال";
        public static string PokerName = "بوكر تكساس";
        public static string PokerSub = "طاولات الجدد والمتوسط والمحترف";
        public static string PirateName = "القرصان والليدي";
        public static string PirateSub = "جولة كل 30 ثانية مع كل اللاعبين";
        public static string LadyName = "الليدي";
        public static string PirateSide = "القرصان";

        /// <summary>
        /// The 20 quick messages at the Texas table. Their order must stay the same: the Saqr server sends only
        /// the number (e0..e19), and the Saqr app shows the same number as an emoji (laugh, love, cool, angry...).
        /// </summary>
        public static string[] Emotes =
        {
            "ههههه", "حبّيتها", "على رواق", "معصّب", "زعلان", "عم فكّر", "تمام", "برافو", "نار", "نعسان",
            "مصاري", "يا رب", "يا ويلي", "مبروك", "شاطر", "اتفقنا", "بحبكن", "قوي", "ملل", "بوسة",
        };

        // ---------------------------------------------------------------- colours
        public static Color Night = new Color(0.09f, 0.05f, 0.20f);
        public static Color NightDeep = new Color(0.04f, 0.02f, 0.10f);
        public static Color BackgroundGlow = new Color(0.24f, 0.10f, 0.42f);
        public static Color Purple = new Color(0.30f, 0.13f, 0.55f);
        public static Color PurpleLight = new Color(0.52f, 0.30f, 0.85f);
        public static Color Gold = new Color(0.98f, 0.78f, 0.28f);
        public static Color GoldDark = new Color(0.62f, 0.40f, 0.08f);
        public static Color Panel = new Color(0.06f, 0.03f, 0.14f, 0.90f);
        public static Color Text = new Color(0.98f, 0.95f, 0.88f);
        public static Color TextDim = new Color(0.78f, 0.72f, 0.88f);
        public static Color Green = new Color(0.16f, 0.70f, 0.34f);
        public static Color Red = new Color(0.86f, 0.18f, 0.20f);
        public static Color Blue = new Color(0.18f, 0.38f, 0.85f);
        public static Color Felt = new Color(0.05f, 0.42f, 0.30f);
        public static Color TableRim = new Color(0.35f, 0.18f, 0.08f);
        public static Color PokerTile = new Color(0.12f, 0.30f, 0.78f);
        public static Color PirateTile = new Color(0.70f, 0.12f, 0.16f);
        public static Color LadyColor = new Color(0.85f, 0.25f, 0.45f);
        public static Color PirateColor = new Color(0.25f, 0.45f, 0.90f);
        public static Color TieColor = new Color(0.15f, 0.65f, 0.35f);
        public static Color CardBack = new Color(0.30f, 0.13f, 0.55f);

        // ---------------------------------------------------------------- pictures
        private static readonly Dictionary<string, Sprite> _art = new Dictionary<string, Sprite>();

        /// <summary>The picture Assets/Resources/Theme/{name}, or null when there is none.</summary>
        public static Sprite Art(string name)
        {
            if (_art.TryGetValue(name, out var s)) return s;
            var tex = Resources.Load<Texture2D>("Theme/" + name);
            s = tex != null ? Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100) : null;
            _art[name] = s;
            return s;
        }
    }
}
