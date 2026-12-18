using UnityEngine;

namespace PoolVip.Game
{
    /// <summary>
    /// Camera with three modes:
    ///  * TopDown: broadcast-style overhead view fitted to the screen.
    ///  * Aim: low cinematic view behind the cue ball looking down the shot line.
    ///  * Follow: during a shot the camera rises and smoothly tracks the cue ball.
    /// Pinch / scroll zooms, two-finger twist or right-drag orbits in the 3D views.
    /// </summary>
    public sealed class PoolCameraRig : MonoBehaviour
    {
        public enum Mode { TopDown, Aim, Follow }

        public Camera Cam { get; private set; }
        public Mode CurrentMode { get; private set; } = Mode.TopDown;
        public bool Prefer3D;

        private Vector3 _ballPos;
        private Vector3 _aimDir = Vector3.right;
        private float _zoom = 1f;      // 0.6 .. 1.6 (multiplies distance)
        private float _orbit;           // extra yaw in degrees for the 3D view
        private float _pitch = 18f;
        private Vector3 _targetPos;
        private Quaternion _targetRot;
        private float _halfLength = 1.12f, _halfWidth = 0.56f;

        public static PoolCameraRig Build(Transform parent, float halfLength, float halfWidth)
        {
            var go = new GameObject("Main Camera");
            go.tag = "MainCamera";
            go.transform.SetParent(parent, false);
            var cam = go.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.015f, 0.014f, 0.013f);
            cam.nearClipPlane = 0.02f;
            cam.farClipPlane = 30f;
            cam.fieldOfView = 40f;
            cam.allowHDR = true;
            cam.allowMSAA = true;
            go.AddComponent<AudioListener>();
            var rig = go.AddComponent<PoolCameraRig>();
            rig.Cam = cam;
            rig._halfLength = halfLength;
            rig._halfWidth = halfWidth;
            rig.SetMode(Mode.TopDown, true);
            return rig;
        }

        public void SetTargets(Vector3 cueBall, Vector3 aimDir)
        {
            _ballPos = cueBall;
            if (aimDir.sqrMagnitude > 1e-6f) _aimDir = aimDir.normalized;
        }

        public void SetMode(Mode mode, bool snap = false)
        {
            CurrentMode = mode;
            ComputeTarget();
            if (snap)
            {
                transform.position = _targetPos;
                transform.rotation = _targetRot;
            }
        }

        public void ToggleView()
        {
            Prefer3D = !Prefer3D;
            _orbit = 0;
            if (CurrentMode != Mode.Follow) SetMode(Prefer3D ? Mode.Aim : Mode.TopDown);
        }

        public void Zoom(float delta) => _zoom = Mathf.Clamp(_zoom - delta, 0.55f, 1.6f);
        public void Orbit(float yawDelta, float pitchDelta)
        {
            _orbit += yawDelta;
            _pitch = Mathf.Clamp(_pitch + pitchDelta, 6f, 70f);
        }

        private void ComputeTarget()
        {
            switch (CurrentMode)
            {
                case Mode.TopDown:
                {
                    // Fit the whole table including rails to the screen.
                    float aspect = Cam != null ? Cam.aspect : 16f / 9f;
                    float halfW = _halfLength + 0.2f;
                    float halfH = _halfWidth + 0.2f;
                    float vFov = (Cam != null ? Cam.fieldOfView : 40f) * Mathf.Deg2Rad * 0.5f;
                    float distForH = halfH / Mathf.Tan(vFov);
                    float distForW = halfW / (Mathf.Tan(vFov) * aspect);
                    float dist = Mathf.Max(distForH, distForW) * Mathf.Lerp(1f, 0.75f, Mathf.InverseLerp(1f, 0.55f, _zoom));
                    _targetPos = new Vector3(0, dist, 0);
                    _targetRot = Quaternion.Euler(90f, 0f, 0f);
                    break;
                }
                case Mode.Aim:
                {
                    Vector3 dir = Quaternion.AngleAxis(_orbit, Vector3.up) * _aimDir;
                    float dist = 0.95f * _zoom;
                    Vector3 offset = -dir * Mathf.Cos(_pitch * Mathf.Deg2Rad) * dist + Vector3.up * Mathf.Sin(_pitch * Mathf.Deg2Rad) * dist;
                    _targetPos = _ballPos + offset;
                    Vector3 look = _ballPos + dir * 0.45f;
                    _targetRot = Quaternion.LookRotation(look - _targetPos, Vector3.up);
                    break;
                }
                case Mode.Follow:
                {
                    if (!Prefer3D)
                    {
                        CurrentMode = Mode.TopDown;
                        ComputeTarget();
                        CurrentMode = Mode.Follow;
                        return;
                    }
                    Vector3 center = Vector3.Lerp(Vector3.zero, _ballPos, 0.45f);
                    Vector3 back = -_aimDir;
                    _targetPos = center + back * 1.3f * _zoom + Vector3.up * 1.35f * _zoom;
                    _targetRot = Quaternion.LookRotation(center - _targetPos, Vector3.up);
                    break;
                }
            }
        }

        private void LateUpdate()
        {
            ComputeTarget();
            float k = 1f - Mathf.Exp(-(CurrentMode == Mode.Aim ? 10f : 4f) * Time.deltaTime);
            transform.position = Vector3.Lerp(transform.position, _targetPos, k);
            transform.rotation = Quaternion.Slerp(transform.rotation, _targetRot, k);
        }
    }
}
