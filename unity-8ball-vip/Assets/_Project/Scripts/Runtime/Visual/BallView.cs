using PoolVip.Core;
using UnityEngine;

namespace PoolVip.Game
{
    /// <summary>One rendered ball. Position comes from the simulation, rotation is integrated from spin.</summary>
    public sealed class BallView : MonoBehaviour
    {
        public int Number;
        private bool _dropping;
        private float _dropTime;
        private Vector3 _dropStart;
        private Vector3 _dropTarget;
        private MeshRenderer _renderer;
        private Transform _shadow;

        public bool Hidden => !_renderer.enabled;

        public static BallView Create(int number, Mesh mesh, Transform parent, Mesh shadowMesh, Material shadowMat)
        {
            var go = new GameObject("Ball" + number);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            var tex = TextureFactory.Ball(number);
            // Phenolic resin balls: very glossy dielectric.
            r.sharedMaterial = MaterialLibrary.Standard(Color.white, 0.93f, 0f, tex);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            var view = go.AddComponent<BallView>();
            view.Number = number;
            view._renderer = r;
            // Random starting orientation so numbers are not all facing the same way.
            go.transform.rotation = Quaternion.Euler(Random.Range(0f, 360f), Random.Range(0f, 360f), Random.Range(0f, 360f));

            // Soft contact shadow under the ball (keeps balls grounded even with low shadow quality).
            var shadow = new GameObject("ContactShadow");
            shadow.transform.SetParent(parent, false);
            shadow.AddComponent<MeshFilter>().sharedMesh = shadowMesh;
            var sr = shadow.AddComponent<MeshRenderer>();
            sr.sharedMaterial = shadowMat;
            sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            sr.receiveShadows = false;
            view._shadow = shadow.transform;
            return view;
        }

        public void SetVisible(bool visible)
        {
            _renderer.enabled = visible;
            _shadow.gameObject.SetActive(visible && !_dropping);
        }

        /// <summary>Places the ball on the cloth (resets any pocket drop).</summary>
        public void Place(Vec2 p)
        {
            _dropping = false;
            transform.position = CoordMap.BallCenter(p);
            SetVisible(true);
            UpdateShadow();
        }

        public void SetTablePosition(float x, float y)
        {
            if (_dropping) return;
            transform.position = CoordMap.ToWorld(x, y, CoordMap.BallRadius);
            UpdateShadow();
        }

        /// <summary>Integrates the visual rotation from the angular velocity over dt seconds.</summary>
        public void Spin(float wx, float wy, float wz, float dt)
        {
            if (_dropping) return;
            Vector3 axis = CoordMap.SpinAxis(wx, wy, wz);
            float speed = axis.magnitude;
            if (speed < 1e-4f) return;
            transform.rotation = Quaternion.AngleAxis(speed * dt * Mathf.Rad2Deg, axis / speed) * transform.rotation;
        }

        /// <summary>Starts the fall into a pocket.</summary>
        public void DropInto(Vector3 pocketCenter)
        {
            if (_dropping) return;
            _dropping = true;
            _dropTime = 0;
            _dropStart = transform.position;
            _dropTarget = pocketCenter + Vector3.down * 0.11f;
            _shadow.gameObject.SetActive(false);
        }

        private void UpdateShadow()
        {
            _shadow.position = new Vector3(transform.position.x, 0.0007f, transform.position.z);
        }

        private void Update()
        {
            if (!_dropping || !_renderer.enabled) return;
            _dropTime += Time.deltaTime;
            float t = Mathf.Clamp01(_dropTime / 0.35f);
            Vector3 flat = Vector3.Lerp(_dropStart, new Vector3(_dropTarget.x, _dropStart.y, _dropTarget.z), Mathf.SmoothStep(0, 1, t));
            flat.y = Mathf.Lerp(_dropStart.y, _dropTarget.y, t * t);
            transform.position = flat;
            transform.Rotate(Vector3.right, 400f * Time.deltaTime, Space.World);
            if (_dropTime > 0.6f) _renderer.enabled = false;
        }
    }
}
