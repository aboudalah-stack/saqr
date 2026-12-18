using PoolVip.Core;
using UnityEngine;

namespace PoolVip.Game
{
    /// <summary>Creates the 16 ball views and keeps them in sync with a table state or a shot playback.</summary>
    public sealed class BallSet : MonoBehaviour
    {
        public BallView[] Balls = new BallView[TableState.BallCount];
        private TableView _table;
        private bool[] _pocketedShown = new bool[TableState.BallCount];

        public static BallSet Build(Transform parent, TableView table, float radius)
        {
            var go = new GameObject("Balls");
            go.transform.SetParent(parent, false);
            var set = go.AddComponent<BallSet>();
            set._table = table;

            var mb = new MeshBuilder();
            mb.AddSphere(radius, 48, 32);
            var mesh = mb.ToMesh("Ball");

            var smb = new MeshBuilder();
            float s = radius * 1.6f;
            smb.AddQuad(new Vector3(-s, 0, -s), new Vector3(s, 0, -s), new Vector3(s, 0, s), new Vector3(-s, 0, s), Vector3.up, Vector2.one);
            var shadowMesh = smb.ToMesh("BallShadow");
            var shadowTex = new Texture2D(64, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < 64; y++)
                for (int x = 0; x < 64; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(32, 32)) / 32f;
                    float a = Mathf.Clamp01(1f - d);
                    shadowTex.SetPixel(x, y, new Color(0, 0, 0, a * a * 0.55f));
                }
            shadowTex.Apply();
            var shadowMat = MaterialLibrary.Line(Color.white);
            shadowMat.mainTexture = shadowTex;

            for (int i = 0; i < TableState.BallCount; i++)
                set.Balls[i] = BallView.Create(i, mesh, go.transform, shadowMesh, shadowMat);
            return set;
        }

        /// <summary>Snaps every ball to a static table state.</summary>
        public void ShowState(TableState state)
        {
            for (int i = 0; i < TableState.BallCount; i++)
            {
                var b = state.Balls[i];
                _pocketedShown[i] = b.Pocketed;
                if (b.Pocketed) Balls[i].SetVisible(false);
                else Balls[i].Place(b.Position);
            }
        }

        /// <summary>Applies an interpolated playback frame.</summary>
        public void ShowFrame(BallFrame[] a, BallFrame[] b, float t, float dt)
        {
            for (int i = 0; i < TableState.BallCount; i++)
            {
                var fa = a[i];
                var fb = b[i];
                if (fb.Pocketed && !_pocketedShown[i])
                {
                    _pocketedShown[i] = true;
                    int pocket = NearestPocket(new Vector3(fb.X, 0, fb.Y));
                    Balls[i].SetTablePosition(Mathf.Lerp(fa.X, fb.X, t), Mathf.Lerp(fa.Y, fb.Y, t));
                    Balls[i].DropInto(_table.PocketWorld[pocket]);
                    continue;
                }
                if (fa.Pocketed) continue;
                Balls[i].SetTablePosition(Mathf.Lerp(fa.X, fb.X, t), Mathf.Lerp(fa.Y, fb.Y, t));
                Balls[i].Spin(Mathf.Lerp(fa.WX, fb.WX, t), Mathf.Lerp(fa.WY, fb.WY, t), Mathf.Lerp(fa.WZ, fb.WZ, t), dt);
            }
        }

        private int NearestPocket(Vector3 p)
        {
            int best = 0;
            float bestD = float.MaxValue;
            for (int i = 0; i < 6; i++)
            {
                float d = (p - _table.PocketWorld[i]).sqrMagnitude;
                if (d < bestD) { bestD = d; best = i; }
            }
            return best;
        }
    }
}
