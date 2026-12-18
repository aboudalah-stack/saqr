using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace PoolVip.Game
{
    /// <summary>
    /// Turns raw touches (or mouse) on the 3D table into gestures. Touches that start on UI are ignored.
    ///  * One finger: press / drag / release with the screen position and the matching point on the cloth.
    ///  * Two fingers: pinch to zoom, twist to orbit the camera.
    ///  * Mouse: left button = finger, wheel = zoom, right button drag = orbit.
    /// </summary>
    public sealed class TableInput : MonoBehaviour
    {
        public Camera Cam;
        public event Action<Vector2, Vector3> Pressed;     // screen, cloth point
        public event Action<Vector2, Vector2, Vector3> Dragged; // screen, screen delta, cloth point
        public event Action<Vector2, Vector3> Released;
        public event Action<float> Zoomed;
        public event Action<float, float> Orbited;

        private bool _fingerDown;
        private int _fingerId = -1;
        private Vector2 _lastPos;
        private float _lastPinch;
        private float _lastTwist;
        private bool _twoFinger;

        private void Update()
        {
            if (Cam == null) return;
            if (Input.touchSupported && Input.touchCount > 0) HandleTouches();
            else HandleMouse();
        }

        private void HandleTouches()
        {
            if (Input.touchCount >= 2)
            {
                Touch a = Input.GetTouch(0), b = Input.GetTouch(1);
                float dist = Vector2.Distance(a.position, b.position);
                float twist = Mathf.Atan2(b.position.y - a.position.y, b.position.x - a.position.x) * Mathf.Rad2Deg;
                if (!_twoFinger)
                {
                    _twoFinger = true;
                    _lastPinch = dist;
                    _lastTwist = twist;
                    if (_fingerDown) { _fingerDown = false; Released?.Invoke(_lastPos, ClothPoint(_lastPos)); }
                    return;
                }
                Zoomed?.Invoke((dist - _lastPinch) / Screen.dpi * 0.5f);
                Orbited?.Invoke(Mathf.DeltaAngle(_lastTwist, twist), 0f);
                _lastPinch = dist;
                _lastTwist = twist;
                return;
            }
            _twoFinger = false;

            Touch t = Input.GetTouch(0);
            switch (t.phase)
            {
                case TouchPhase.Began:
                    if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject(t.fingerId)) return;
                    _fingerDown = true;
                    _fingerId = t.fingerId;
                    _lastPos = t.position;
                    Pressed?.Invoke(t.position, ClothPoint(t.position));
                    break;
                case TouchPhase.Moved:
                case TouchPhase.Stationary:
                    if (!_fingerDown || t.fingerId != _fingerId) return;
                    if (t.position != _lastPos)
                    {
                        Dragged?.Invoke(t.position, t.position - _lastPos, ClothPoint(t.position));
                        _lastPos = t.position;
                    }
                    break;
                case TouchPhase.Ended:
                case TouchPhase.Canceled:
                    if (!_fingerDown || t.fingerId != _fingerId) return;
                    _fingerDown = false;
                    Released?.Invoke(t.position, ClothPoint(t.position));
                    break;
            }
        }

        private void HandleMouse()
        {
            Vector2 pos = Input.mousePosition;
            if (Input.GetMouseButtonDown(0))
            {
                if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;
                _fingerDown = true;
                _lastPos = pos;
                Pressed?.Invoke(pos, ClothPoint(pos));
            }
            else if (Input.GetMouseButton(0) && _fingerDown)
            {
                if (pos != _lastPos)
                {
                    Dragged?.Invoke(pos, pos - _lastPos, ClothPoint(pos));
                    _lastPos = pos;
                }
            }
            else if (Input.GetMouseButtonUp(0) && _fingerDown)
            {
                _fingerDown = false;
                Released?.Invoke(pos, ClothPoint(pos));
            }

            float wheel = Input.mouseScrollDelta.y;
            if (Mathf.Abs(wheel) > 0.01f) Zoomed?.Invoke(wheel * 0.08f);
            if (Input.GetMouseButton(1))
                Orbited?.Invoke(Input.GetAxis("Mouse X") * 4f, -Input.GetAxis("Mouse Y") * 3f);
        }

        /// <summary>Intersects the screen ray with the plane through the ball centres.</summary>
        public Vector3 ClothPoint(Vector2 screen)
        {
            Ray ray = Cam.ScreenPointToRay(screen);
            var plane = new Plane(Vector3.up, new Vector3(0, CoordMap.BallRadius, 0));
            return plane.Raycast(ray, out float enter) ? ray.GetPoint(enter) : Vector3.zero;
        }
    }
}
