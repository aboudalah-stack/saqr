using UnityEngine;
using UnityEngine.UI;

namespace SaqrRoyal.Game
{
    /// <summary>Gold numbers like JoPoker: bold italic, light-to-deep gold from top to bottom, dark brown edge.</summary>
    [DisallowMultipleComponent]
    public sealed class GoldText : BaseMeshEffect
    {
        public Color Top = new Color(1f, 0.97f, 0.62f);
        public Color Bottom = new Color(0.96f, 0.60f, 0.08f);

        public static Text Apply(Text t, bool gradient = true)
        {
            t.fontStyle = FontStyle.BoldAndItalic;
            t.color = Color.white;
            foreach (var sh in t.GetComponents<Shadow>()) Object.Destroy(sh);
            var o = t.gameObject.AddComponent<Outline>();
            o.effectColor = new Color(0.36f, 0.17f, 0.02f, 1f);
            o.effectDistance = new Vector2(2.5f, -2.5f);
            var d = t.gameObject.AddComponent<Shadow>();
            d.effectColor = new Color(0, 0, 0, 0.45f);
            d.effectDistance = new Vector2(1, -4);
            if (gradient) t.gameObject.AddComponent<GoldText>();
            else t.color = new Color(1f, 0.85f, 0.3f);
            return t;
        }

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive() || vh.currentVertCount == 0) return;
            var v = new UIVertex();
            // each glyph is a quad: vertices 0,1 are its top, 2,3 its bottom
            for (int i = 0; i < vh.currentVertCount; i++)
            {
                vh.PopulateUIVertex(ref v, i);
                int k = i % 4;
                var c = (k == 0 || k == 1) ? Top : Bottom;
                v.color = new Color32((byte)(c.r * v.color.r), (byte)(c.g * v.color.g), (byte)(c.b * v.color.b), v.color.a);
                vh.SetUIVertex(v, i);
            }
        }
    }
}
