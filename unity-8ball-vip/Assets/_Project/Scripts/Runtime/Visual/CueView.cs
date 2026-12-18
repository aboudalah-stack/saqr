using UnityEngine;

namespace PoolVip.Game
{
    /// <summary>Procedural VIP cue: maple shaft, ebony forearm with gold rings, leather wrap. Animates the stroke.</summary>
    public sealed class CueView : MonoBehaviour
    {
        public const float Length = 1.45f;
        private const float Elevation = 6f; // degrees, keeps the butt above the rail
        private Transform _model;
        private float _strikeAnim = -1f;
        private Vector3 _ballCenter;
        private Vector3 _aimDir = Vector3.right;
        private float _pull;
        private Vector2 _tipOffset;
        public System.Action OnStrikeContact;

        private Material _shaft, _forearm, _butt, _rings, _wrap, _tip;

        /// <summary>Recolours the cue for the style chosen in the cue shop (the wood grain stays).</summary>
        public void SetStyle(PoolVip.Core.CueStyle style)
        {
            if (style == null || _shaft == null) return;
            if (_neutralWood == null)
            {
                _neutralWood = TextureFactory.Wood(new Color(0.62f, 0.62f, 0.62f), new Color(0.86f, 0.86f, 0.86f), 256);
                _neutralLeather = TextureFactory.Leather(new Color(0.75f, 0.75f, 0.75f), 128);
            }
            Tint(_shaft, style.Shaft, _neutralWood);
            Tint(_forearm, style.Forearm, _neutralWood);
            Tint(_butt, style.Butt, _neutralWood);
            Tint(_wrap, style.Wrap, _neutralLeather);
            Tint(_rings, style.Rings, null);
            Tint(_tip, style.Tip, null);
            _rings.SetFloat("_Metallic", style.Metal ? 1f : 0f);
        }

        private static Texture2D _neutralWood, _neutralLeather;

        private static void Tint(Material m, float[] rgb, Texture2D neutral)
        {
            if (m == null || rgb == null || rgb.Length < 3) return;
            var c = new Color(rgb[0], rgb[1], rgb[2]);
            if (neutral != null) { m.mainTexture = neutral; c *= 1.25f; } // light grey grain, so the tint shows its colour
            c.a = 1f;
            m.color = c;
        }

        public static CueView Build(Transform parent)
        {
            var go = new GameObject("Cue");
            go.transform.SetParent(parent, false);
            var view = go.AddComponent<CueView>();
            var model = new GameObject("Model").transform;
            model.SetParent(go.transform, false);
            view._model = model;

            var maple = view._shaft = MaterialLibrary.Standard(Color.white, 0.75f, 0f, TextureFactory.Wood(new Color(0.78f, 0.62f, 0.42f), new Color(0.93f, 0.82f, 0.62f), 256), new Vector2(1, 6));
            var ebony = view._forearm = MaterialLibrary.Standard(Color.white, 0.85f, 0f, TextureFactory.Wood(new Color(0.03f, 0.02f, 0.02f), new Color(0.12f, 0.07f, 0.05f), 256), new Vector2(1, 4));
            var gold = view._rings = MaterialLibrary.Standard(MaterialLibrary.Gold, 0.85f, 1f);
            var white = MaterialLibrary.Standard(new Color(0.96f, 0.95f, 0.9f), 0.7f, 0f);
            var tip = view._tip = MaterialLibrary.Standard(new Color(0.15f, 0.35f, 0.65f), 0.15f, 0f);
            var wrap = view._wrap = MaterialLibrary.Standard(Color.white, 0.3f, 0f, TextureFactory.Leather(new Color(0.06f, 0.06f, 0.06f), 128), new Vector2(1, 8));

            // Profile along local +Z from the tip (z = 0) to the butt (z = Length).
            AddPart(model, "Tip", tip, 0f, 0.012f, 0.0062f, 0.0064f, true);
            AddPart(model, "Ferrule", white, 0.012f, 0.035f, 0.0064f, 0.0066f, false);
            AddPart(model, "Shaft", maple, 0.035f, 0.74f, 0.0066f, 0.0105f, false);
            AddPart(model, "Joint", gold, 0.74f, 0.755f, 0.0108f, 0.0108f, false);
            AddPart(model, "Forearm", ebony, 0.755f, 1.08f, 0.0108f, 0.0128f, false);
            AddPart(model, "Ring1", gold, 1.08f, 1.088f, 0.0130f, 0.0130f, false);
            AddPart(model, "Wrap", wrap, 1.088f, 1.33f, 0.0130f, 0.0142f, false);
            AddPart(model, "Ring2", gold, 1.33f, 1.338f, 0.0144f, 0.0144f, false);
            view._butt = new Material(ebony);
            AddPart(model, "Butt", view._butt, 1.338f, 1.44f, 0.0144f, 0.0150f, false);
            AddPart(model, "Cap", gold, 1.44f, Length, 0.0150f, 0.0140f, false, true);
            return view;
        }

        private static void AddPart(Transform parent, string name, Material mat, float z0, float z1, float r0, float r1, bool capStart, bool capEnd = false)
        {
            var mb = new MeshBuilder();
            mb.AddCylinder(z0, z1, r0, r1, 24, capStart, capEnd);
            MeshBuilder.CreateObject(name, mb.ToMesh(name), mat, parent);
        }

        /// <summary>Positions the cue behind the ball. pull is 0..1 (power), offset is the tip position on the ball (-1..1).</summary>
        public void Aim(Vector3 ballCenter, Vector3 aimDir, float pull, Vector2 tipOffset)
        {
            _ballCenter = ballCenter;
            _aimDir = aimDir.normalized;
            _pull = pull;
            _tipOffset = tipOffset;
            if (_strikeAnim < 0) Apply(pull);
        }

        public void SetVisible(bool v) => gameObject.SetActive(v);

        /// <summary>Plays the forward stroke; OnStrikeContact fires when the tip reaches the ball.</summary>
        public void PlayStrike()
        {
            _strikeAnim = 0f;
        }

        private void Apply(float pull)
        {
            float R = CoordMap.BallRadius;
            Vector3 right = Vector3.Cross(Vector3.up, _aimDir).normalized; // Unity is left handed: up x forward = right
            Vector3 contact = _ballCenter - _aimDir * R + right * (_tipOffset.x * 0.5f * R) + Vector3.up * (_tipOffset.y * 0.5f * R);
            float gap = 0.008f + pull * 0.28f;
            Vector3 buttDir = Quaternion.AngleAxis(Elevation, right) * (-_aimDir); // tilts the butt upwards
            transform.position = contact + buttDir * gap;
            transform.rotation = Quaternion.LookRotation(buttDir, Vector3.up);
        }

        private void Update()
        {
            if (_strikeAnim < 0) return;
            _strikeAnim += Time.deltaTime;
            const float forward = 0.09f;
            float t = Mathf.Clamp01(_strikeAnim / forward);
            Apply(Mathf.Lerp(_pull, -0.03f, t * t));
            if (t >= 1f && _strikeAnim - Time.deltaTime < forward)
                OnStrikeContact?.Invoke();
            if (_strikeAnim > forward + 0.25f)
            {
                _strikeAnim = -1f;
                SetVisible(false);
            }
        }
    }
}
