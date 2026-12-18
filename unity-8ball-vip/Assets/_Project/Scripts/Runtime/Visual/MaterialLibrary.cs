using UnityEngine;

namespace PoolVip.Game
{
    /// <summary>
    /// Creates every material at runtime from one Standard-shader material stored in Resources. Keeping that
    /// asset in Resources guarantees the shader is included in mobile builds.
    /// </summary>
    public static class MaterialLibrary
    {
        private static Material _base;
        private static Material _line;

        public static readonly Color Gold = new Color(0.83f, 0.69f, 0.22f);
        public static readonly Color GoldLight = new Color(1f, 0.87f, 0.45f);
        public static readonly Color VipBlack = new Color(0.04f, 0.04f, 0.045f);

        private static Material Base
        {
            get
            {
                if (_base != null) return _base;
                _base = Resources.Load<Material>("PoolStandard");
                if (_base == null)
                {
                    var shader = Shader.Find("Standard");
                    _base = new Material(shader != null ? shader : Shader.Find("Diffuse"));
                }
                return _base;
            }
        }

        public static Material Standard(Color color, float smoothness, float metallic, Texture texture = null, Vector2? tiling = null)
        {
            var m = new Material(Base);
            m.color = color;
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smoothness);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
            if (texture != null)
            {
                m.mainTexture = texture;
                m.mainTextureScale = tiling ?? Vector2.one;
            }
            m.enableInstancing = true;
            return m;
        }

        /// <summary>Unlit, alpha blended material for aim lines and markers.</summary>
        public static Material Line(Color color)
        {
            if (_line == null)
            {
                var shader = Shader.Find("Sprites/Default");
                _line = new Material(shader);
            }
            var m = new Material(_line) { color = color };
            return m;
        }
    }
}
