using PoolVip.Core;
using UnityEngine;

namespace PoolVip.Game
{
    /// <summary>Aiming aids: cue line, ghost ball, object ball path and cue ball tangent line.</summary>
    public sealed class AimGuideView : MonoBehaviour
    {
        private LineRenderer _cueLine, _objectLine, _cueAfterLine, _ghost;
        private const float Y = 0.003f;
        public float GuideLength = 0.35f;

        public static AimGuideView Build(Transform parent)
        {
            var go = new GameObject("AimGuide");
            go.transform.SetParent(parent, false);
            var v = go.AddComponent<AimGuideView>();
            v._cueLine = NewLine(go.transform, "CueLine", new Color(1f, 1f, 1f, 0.85f), 0.0035f);
            v._objectLine = NewLine(go.transform, "ObjectLine", new Color(1f, 1f, 1f, 0.75f), 0.003f);
            v._cueAfterLine = NewLine(go.transform, "CueAfter", new Color(1f, 1f, 1f, 0.45f), 0.0025f);
            v._ghost = NewLine(go.transform, "Ghost", new Color(1f, 1f, 1f, 0.9f), 0.0025f);
            v._ghost.loop = true;
            v._ghost.positionCount = 40;
            return v;
        }

        private static LineRenderer NewLine(Transform parent, string name, Color c, float width)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.sharedMaterial = MaterialLibrary.Line(Color.white);
            lr.startColor = c;
            lr.endColor = c;
            lr.widthMultiplier = width;
            lr.positionCount = 2;
            lr.useWorldSpace = true;
            lr.numCapVertices = 2;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.alignment = LineAlignment.View;
            return lr;
        }

        public void SetVisible(bool v) => gameObject.SetActive(v);

        public void Show(AimPrediction p, bool legal)
        {
            float R = CoordMap.BallRadius;
            Vector3 start = CoordMap.ToWorld(p.CueStart, Y);
            Vector3 ghost = CoordMap.ToWorld(p.GhostBall, Y);
            Vector3 dir = (ghost - start);
            if (dir.sqrMagnitude > 1e-8f) dir.Normalize();
            _cueLine.SetPosition(0, start + dir * R);
            _cueLine.SetPosition(1, ghost - dir * R);

            Color ghostColor = legal ? new Color(1f, 1f, 1f, 0.9f) : new Color(1f, 0.25f, 0.2f, 0.95f);
            _ghost.startColor = ghostColor;
            _ghost.endColor = ghostColor;
            for (int i = 0; i < _ghost.positionCount; i++)
            {
                float a = i / (float)_ghost.positionCount * Mathf.PI * 2f;
                _ghost.SetPosition(i, ghost + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * R);
            }

            bool hitBall = p.HitBall > 0;
            _objectLine.enabled = hitBall && legal;
            if (hitBall)
            {
                Vector3 obj = ghost + CoordMap.ToWorld(p.ObjectDirection, 0) * (2 * R);
                Vector3 od = CoordMap.ToWorld(p.ObjectDirection, 0);
                // Fuller hits send the object ball further: scale the guide like popular mobile games.
                float len = GuideLength * Mathf.Cos((float)p.CutAngle);
                _objectLine.SetPosition(0, obj + od * R);
                _objectLine.SetPosition(1, obj + od * (R + len));
            }

            Vector3 cd = CoordMap.ToWorld(p.CueDirection, 0);
            float clen = hitBall ? GuideLength * Mathf.Sin((float)p.CutAngle) : GuideLength * 0.6f;
            _cueAfterLine.enabled = legal && cd.sqrMagnitude > 0.01f && clen > 0.01f;
            _cueAfterLine.SetPosition(0, ghost + cd * R);
            _cueAfterLine.SetPosition(1, ghost + cd * (R + clen));
        }
    }
}
