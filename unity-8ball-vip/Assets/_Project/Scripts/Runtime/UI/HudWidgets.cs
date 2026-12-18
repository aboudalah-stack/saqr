using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PoolVip.Game
{
    /// <summary>Vertical power bar: drag down to pull the cue back, release to shoot.</summary>
    public sealed class PowerBar : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        public Image Fill;
        public RectTransform Area;
        public float Power { get; private set; }
        public bool Dragging { get; private set; }
        public event Action<float> PowerChanged;
        public event Action<float> Released;
        private float _startY;

        public void OnPointerDown(PointerEventData e)
        {
            Dragging = true;
            _startY = e.position.y;
            SetPower(0);
        }

        public void OnDrag(PointerEventData e)
        {
            if (!Dragging) return;
            float scale = Area.rect.height * Area.lossyScale.y;
            SetPower(Mathf.Clamp01((_startY - e.position.y) / Mathf.Max(1f, scale * 0.9f)));
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (!Dragging) return;
            Dragging = false;
            float p = Power;
            SetPower(0);
            Released?.Invoke(p);
        }

        public void SetPower(float p)
        {
            Power = p;
            if (Fill != null) Fill.fillAmount = p;
            PowerChanged?.Invoke(p);
        }
    }

    /// <summary>Fine aim strip: vertical drags rotate the aim by small amounts.</summary>
    public sealed class FineAimStrip : MonoBehaviour, IDragHandler, IBeginDragHandler
    {
        public event Action<float> Rotate; // degrees
        public RawImage Pattern;
        private float _offset;

        public void OnBeginDrag(PointerEventData e) { }

        public void OnDrag(PointerEventData e)
        {
            float deg = e.delta.y * 0.02f;
            Rotate?.Invoke(deg);
            _offset += e.delta.y * 0.002f;
            if (Pattern != null) Pattern.uvRect = new Rect(0, _offset, 1, 3);
        }
    }

    /// <summary>Spin selector: a big cue ball where the player drags the tip contact point.</summary>
    public sealed class SpinPad : MonoBehaviour, IPointerDownHandler, IDragHandler
    {
        public RectTransform Ball;
        public RectTransform Dot;
        public event Action<Vector2> SpinChanged;
        public Vector2 Spin { get; private set; }

        public void OnPointerDown(PointerEventData e) => Handle(e);
        public void OnDrag(PointerEventData e) => Handle(e);

        private void Handle(PointerEventData e)
        {
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(Ball, e.position, e.pressEventCamera, out Vector2 local)) return;
            float r = Ball.rect.width * 0.5f;
            Vector2 v = local / r;
            if (v.magnitude > 0.85f) v = v.normalized * 0.85f;
            SetSpin(v / 0.85f);
        }

        public void SetSpin(Vector2 v)
        {
            Spin = v;
            if (Dot != null) Dot.anchoredPosition = v * (Ball.rect.width * 0.5f * 0.85f);
            SpinChanged?.Invoke(v);
        }
    }

    /// <summary>Simple pulse animation used for the active player's frame and pocket markers.</summary>
    public sealed class Pulse : MonoBehaviour
    {
        public float Speed = 3f;
        public float Amount = 0.06f;
        private Vector3 _base;

        private void Awake() => _base = transform.localScale;
        private void Update() => transform.localScale = _base * (1f + Mathf.Sin(Time.unscaledTime * Speed) * Amount);
    }
}
