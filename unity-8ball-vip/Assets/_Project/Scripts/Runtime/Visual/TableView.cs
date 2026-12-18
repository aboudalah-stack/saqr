using System.Collections.Generic;
using PoolVip.Core;
using UnityEngine;

namespace PoolVip.Game
{
    /// <summary>
    /// Builds the whole 3D table procedurally from the simulation geometry, so what you see is exactly what
    /// the physics uses: cloth with real pocket holes, cushions on the cushion lines, mahogany rails with
    /// pearl sights, gold pocket irons, leather pocket liners, apron, legs and the room floor.
    /// </summary>
    public sealed class TableView : MonoBehaviour
    {
        public const float CushionNoseHeight = 0.036f;
        public const float CushionDepth = 0.05f;
        public const float RailWidth = 0.115f;
        public const float RailTop = 0.044f;
        public const float ApronBottom = -0.17f;
        public const float FloorY = -0.76f;

        private PoolPhysics _physics;
        private Material _cloth, _cushion, _wood, _gold, _leather, _black, _pearl, _carpet, _marking;

        public readonly Vector3[] PocketWorld = new Vector3[6];
        public readonly float[] PocketHoleRadius = new float[6];

        public static TableView Build(PoolPhysics physics, Transform parent, Color clothColor)
        {
            var go = new GameObject("Table");
            go.transform.SetParent(parent, false);
            var view = go.AddComponent<TableView>();
            view._physics = physics;
            view.CreateMaterials(clothColor);
            view.BuildAll();
            return view;
        }

        private void CreateMaterials(Color clothColor)
        {
            var clothTex = TextureFactory.Cloth(clothColor);
            _cloth = MaterialLibrary.Standard(Color.white, 0.08f, 0f, clothTex, new Vector2(6, 3));
            _cushion = MaterialLibrary.Standard(new Color(0.92f, 0.92f, 0.92f), 0.06f, 0f, clothTex, new Vector2(20, 1));
            var woodTex = TextureFactory.Wood(new Color(0.13f, 0.045f, 0.025f), new Color(0.36f, 0.13f, 0.06f));
            _wood = MaterialLibrary.Standard(Color.white, 0.78f, 0f, woodTex, new Vector2(1.2f, 1.2f));
            _gold = MaterialLibrary.Standard(MaterialLibrary.Gold, 0.82f, 1f);
            _leather = MaterialLibrary.Standard(Color.white, 0.25f, 0f, TextureFactory.Leather(new Color(0.09f, 0.07f, 0.06f)), new Vector2(3, 3));
            _black = MaterialLibrary.Standard(new Color(0.01f, 0.01f, 0.01f), 0.1f, 0f);
            _pearl = MaterialLibrary.Standard(new Color(0.95f, 0.93f, 0.86f), 0.9f, 0.2f);
            _carpet = MaterialLibrary.Standard(Color.white, 0.05f, 0f, TextureFactory.Carpet(), new Vector2(10, 10));
            _marking = MaterialLibrary.Line(new Color(1f, 1f, 1f, 0.13f));
        }

        private void BuildAll()
        {
            var cfg = _physics.Config;
            var geo = _physics.Geometry;
            float a = (float)cfg.HalfLength;
            float b = (float)cfg.HalfWidth;

            // Pocket hole centres (visual), slightly outside the capture centres.
            for (int i = 0; i < 6; i++)
            {
                var p = geo.Pockets[i];
                Vec2 mouth = p.Mouth;
                Vec2 outward = p.IsCorner ? new Vec2(System.Math.Sign(mouth.X), System.Math.Sign(mouth.Y)).Normalized : new Vec2(0, System.Math.Sign(mouth.Y));
                Vec2 c = p.IsCorner ? mouth + outward * 0.047 : new Vec2(0, mouth.Y + System.Math.Sign(mouth.Y) * 0.046);
                PocketWorld[i] = CoordMap.ToWorld(c);
                PocketHoleRadius[i] = p.IsCorner ? 0.060f : 0.064f;
            }

            BuildCloth(a, b);
            BuildCushions();
            BuildPockets(a, b);
            BuildRails(a, b);
            BuildSights(a, b);
            BuildMarkings();
            BuildBody(a, b);
            BuildFloor();
        }

        // ------------------------------------------------------------------ cloth with pocket holes

        private void BuildCloth(float a, float b)
        {
            float ex = a + CushionDepth;
            float ez = b + CushionDepth;
            const float step = 0.015f;
            int nx = Mathf.CeilToInt(2 * ex / step);
            int nz = Mathf.CeilToInt(2 * ez / step);
            var mb = new MeshBuilder();
            var idx = new int[(nx + 1) * (nz + 1)];

            for (int j = 0; j <= nz; j++)
            {
                for (int i = 0; i <= nx; i++)
                {
                    var p = new Vector3(-ex + 2 * ex * i / nx, 0f, -ez + 2 * ez * j / nz);
                    // Snap vertices that fall inside a pocket hole onto the hole edge, giving round holes.
                    for (int k = 0; k < 6; k++)
                    {
                        Vector3 d = p - PocketWorld[k];
                        d.y = 0;
                        if (d.magnitude < PocketHoleRadius[k])
                        {
                            if (d.sqrMagnitude < 1e-8f) d = Vector3.right;
                            p = PocketWorld[k] + d.normalized * PocketHoleRadius[k];
                            p.y = 0;
                        }
                    }
                    idx[j * (nx + 1) + i] = mb.AddVertex(p, Vector3.up, new Vector2(p.x / (2 * ex) + 0.5f, p.z / (2 * ez) + 0.5f));
                }
            }

            for (int j = 0; j < nz; j++)
            {
                for (int i = 0; i < nx; i++)
                {
                    int v00 = idx[j * (nx + 1) + i], v10 = idx[j * (nx + 1) + i + 1];
                    int v01 = idx[(j + 1) * (nx + 1) + i], v11 = idx[(j + 1) * (nx + 1) + i + 1];
                    TryTriangle(mb, v00, v10, v11, a, b);
                    TryTriangle(mb, v00, v11, v01, a, b);
                }
            }
            var cloth = MeshBuilder.CreateObject("Cloth", mb.ToMesh("Cloth"), _cloth, transform, false);
            cloth.GetComponent<MeshRenderer>().receiveShadows = true;
        }

        private void TryTriangle(MeshBuilder mb, int i0, int i1, int i2, float a, float b)
        {
            Vector3 p0 = mb.GetVertex(i0), p1 = mb.GetVertex(i1), p2 = mb.GetVertex(i2);
            Vector3 c = (p0 + p1 + p2) / 3f;
            for (int k = 0; k < 6; k++)
            {
                Vector3 d = c - PocketWorld[k];
                d.y = 0;
                if (d.magnitude < PocketHoleRadius[k] * 0.995f) return;
            }
            mb.AddTriangle(i0, i1, i2, Vector3.up);
        }

        // ------------------------------------------------------------------ cushions

        private void BuildCushions()
        {
            var section = new List<Vector2>
            {
                new Vector2(0f, CushionNoseHeight),
                new Vector2(0.008f, RailTop - 0.002f),
                new Vector2(CushionDepth + 0.002f, RailTop - 0.002f),
                new Vector2(CushionDepth + 0.002f, 0f),
                new Vector2(0.02f, 0f),
                new Vector2(0.004f, CushionNoseHeight - 0.012f),
            };
            var mb = new MeshBuilder();
            foreach (var seg in _physics.Geometry.Segments)
            {
                Vector3 start = CoordMap.ToWorld(seg.A);
                Vector3 end = CoordMap.ToWorld(seg.B);
                Vector3 outward = -CoordMap.ToWorld(seg.Normal);
                // Jaws are shorter pieces leading into the pockets.
                mb.AddPrism(start, end, outward, section, true, 8f);
            }
            MeshBuilder.CreateObject("Cushions", mb.ToMesh("Cushions"), _cushion, transform);
        }

        // ------------------------------------------------------------------ pockets

        private void BuildPockets(float a, float b)
        {
            var liner = new MeshBuilder();
            var irons = new MeshBuilder();
            var bottoms = new MeshBuilder();
            for (int i = 0; i < 6; i++)
            {
                Vector3 c = PocketWorld[i];
                float r = PocketHoleRadius[i];
                liner.AddRing(c, r, r + 0.004f, -0.16f, 0.0f, 32);
                bottoms.AddBox(c + new Vector3(0, -0.14f, 0), new Vector3(2 * r + 0.01f, 0.01f, 2 * r + 0.01f));

                // Gold pocket iron around the back of the pocket only (not over the playing area).
                Vector3 toCenter = (-c).normalized;
                toCenter.y = 0;
                irons.AddRing(c, r + 0.002f, r + 0.034f, -0.02f, RailTop + 0.004f, 40, false,
                    dir => Vector3.Dot(dir, toCenter.normalized) < 0.25f);
            }
            MeshBuilder.CreateObject("PocketLiners", liner.ToMesh("PocketLiners"), _leather, transform, false);
            MeshBuilder.CreateObject("PocketBottoms", bottoms.ToMesh("PocketBottoms"), _black, transform, false);
            MeshBuilder.CreateObject("PocketIrons", irons.ToMesh("PocketIrons"), _gold, transform);
        }

        // ------------------------------------------------------------------ rails and sights

        private void BuildRails(float a, float b)
        {
            var mb = new MeshBuilder();
            float inner = CushionDepth;
            float outer = CushionDepth + RailWidth;
            float h = RailTop - ApronBottom;
            float cy = (RailTop + ApronBottom) * 0.5f;
            float sideGap = 0.072f;

            for (int s = -1; s <= 1; s += 2)
            {
                float z = s * (b + (inner + outer) * 0.5f);
                float len = (a + outer) - sideGap;
                mb.AddBox(new Vector3(-(sideGap + len * 0.5f), cy, z), new Vector3(len, h, RailWidth), 3f);
                mb.AddBox(new Vector3(sideGap + len * 0.5f, cy, z), new Vector3(len, h, RailWidth), 3f);
                // Wood behind the side pocket.
                float backStart = b + 0.112f;
                float backDepth = (b + outer) - backStart;
                mb.AddBox(new Vector3(0, cy, s * (backStart + backDepth * 0.5f)), new Vector3(2 * sideGap, h, backDepth), 3f);

                float x = s * (a + (inner + outer) * 0.5f);
                mb.AddBox(new Vector3(x, cy, 0), new Vector3(RailWidth, h, 2 * (b + inner)), 3f);
            }
            MeshBuilder.CreateObject("Rails", mb.ToMesh("Rails"), _wood, transform);

            // Gold trim along the outside top edge.
            var trim = new MeshBuilder();
            float t = 0.008f;
            for (int s = -1; s <= 1; s += 2)
            {
                trim.AddBox(new Vector3(0, RailTop - 0.004f, s * (b + outer + t * 0.5f)), new Vector3(2 * (a + outer + t), 0.012f, t));
                trim.AddBox(new Vector3(s * (a + outer + t * 0.5f), RailTop - 0.004f, 0), new Vector3(t, 0.012f, 2 * (b + outer)));
            }
            MeshBuilder.CreateObject("GoldTrim", trim.ToMesh("GoldTrim"), _gold, transform);
        }

        private void BuildSights(float a, float b)
        {
            var mb = new MeshBuilder();
            float mid = CushionDepth + RailWidth * 0.5f;
            float L = 2 * a, W = 2 * b;
            for (int k = 1; k <= 7; k++)
            {
                if (k == 4) continue;
                float x = -a + L * k / 8f;
                AddDiamond(mb, new Vector3(x, RailTop + 0.0005f, b + mid));
                AddDiamond(mb, new Vector3(x, RailTop + 0.0005f, -(b + mid)));
            }
            for (int k = 1; k <= 3; k++)
            {
                float z = -b + W * k / 4f;
                AddDiamond(mb, new Vector3(a + mid, RailTop + 0.0005f, z));
                AddDiamond(mb, new Vector3(-(a + mid), RailTop + 0.0005f, z));
            }
            MeshBuilder.CreateObject("Sights", mb.ToMesh("Sights"), _pearl, transform, false);
        }

        private static void AddDiamond(MeshBuilder mb, Vector3 c)
        {
            float s = 0.011f;
            int i0 = mb.AddVertex(c + new Vector3(s, 0, 0), Vector3.up, new Vector2(1, 0.5f));
            int i1 = mb.AddVertex(c + new Vector3(0, 0, s * 0.6f), Vector3.up, new Vector2(0.5f, 1));
            int i2 = mb.AddVertex(c + new Vector3(-s, 0, 0), Vector3.up, new Vector2(0, 0.5f));
            int i3 = mb.AddVertex(c + new Vector3(0, 0, -s * 0.6f), Vector3.up, new Vector2(0.5f, 0));
            mb.AddTriangle(i0, i1, i2, Vector3.up);
            mb.AddTriangle(i0, i2, i3, Vector3.up);
        }

        /// <summary>Faint head string and foot spot, as printed on tournament cloth.</summary>
        private void BuildMarkings()
        {
            var geo = _physics.Geometry;
            var mb = new MeshBuilder();
            float x = (float)geo.HeadStringX;
            float b = (float)_physics.Config.HalfWidth;
            float w = 0.0015f;
            mb.AddQuad(new Vector3(x - w, 0.0006f, -b), new Vector3(x + w, 0.0006f, -b), new Vector3(x + w, 0.0006f, b),
                new Vector3(x - w, 0.0006f, b), Vector3.up, Vector2.one);
            Vector3 spot = CoordMap.ToWorld(geo.FootSpot, 0.0006f);
            float s = 0.006f;
            mb.AddQuad(spot + new Vector3(-s, 0, -s), spot + new Vector3(s, 0, -s), spot + new Vector3(s, 0, s), spot + new Vector3(-s, 0, s), Vector3.up, Vector2.one);
            MeshBuilder.CreateObject("Markings", mb.ToMesh("Markings"), _marking, transform, false);
        }

        // ------------------------------------------------------------------ body, legs, floor

        private void BuildBody(float a, float b)
        {
            float outer = CushionDepth + RailWidth;
            var wood = new MeshBuilder();
            // Slate bed block under the cloth (hidden mostly, gives depth through the pocket holes edges).
            wood.AddBox(new Vector3(0, -0.06f, 0), new Vector3(2 * (a + CushionDepth) - 0.25f, 0.1f, 2 * (b + CushionDepth) - 0.25f));
            // Apron skirt slightly inset below the rails.
            wood.AddBox(new Vector3(0, ApronBottom - 0.05f, 0), new Vector3(2 * (a + outer) - 0.03f, 0.1f, 2 * (b + outer) - 0.03f), 3f);
            // Legs: four turned-look pillars made of stacked boxes.
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    Vector3 basePos = new Vector3(sx * (a - 0.12f), 0, sz * (b - 0.02f));
                    wood.AddBox(basePos + new Vector3(0, (FloorY + ApronBottom - 0.1f) * 0.5f, 0), new Vector3(0.14f, -(FloorY - ApronBottom + 0.1f), 0.14f), 3f);
                    wood.AddBox(basePos + new Vector3(0, FloorY + 0.04f, 0), new Vector3(0.2f, 0.08f, 0.2f), 3f);
                }
            // Centre beam between the legs.
            wood.AddBox(new Vector3(0, FloorY + 0.2f, 0), new Vector3(2 * (a - 0.12f), 0.08f, 0.08f), 3f);
            MeshBuilder.CreateObject("Body", wood.ToMesh("Body"), _wood, transform);

            var gold = new MeshBuilder();
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    Vector3 basePos = new Vector3(sx * (a - 0.12f), 0, sz * (b - 0.02f));
                    gold.AddBox(basePos + new Vector3(0, ApronBottom - 0.12f, 0), new Vector3(0.155f, 0.02f, 0.155f));
                    gold.AddBox(basePos + new Vector3(0, FloorY + 0.09f, 0), new Vector3(0.21f, 0.015f, 0.21f));
                }
            // Gold name plate on the long side facing the default camera.
            gold.AddBox(new Vector3(0, ApronBottom - 0.04f, -(b + outer) + 0.012f), new Vector3(0.22f, 0.04f, 0.004f));
            MeshBuilder.CreateObject("GoldDetails", gold.ToMesh("GoldDetails"), _gold, transform);
        }

        private void BuildFloor()
        {
            var mb = new MeshBuilder();
            float s = 9f;
            mb.AddQuad(new Vector3(-s, FloorY, -s), new Vector3(s, FloorY, -s), new Vector3(s, FloorY, s), new Vector3(-s, FloorY, s), Vector3.up, Vector2.one);
            MeshBuilder.CreateObject("Floor", mb.ToMesh("Floor"), _carpet, transform, false);
        }
    }
}
