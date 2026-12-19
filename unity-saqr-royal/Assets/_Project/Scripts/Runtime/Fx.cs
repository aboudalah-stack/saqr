using System;
using SaqrRoyal.Core;
using UnityEngine;
using UnityEngine.UI;

namespace SaqrRoyal.Game
{
    /// <summary>Small moving pieces: chips flying to the pot or to a winner, and speech bubbles over a seat.</summary>
    public sealed class Fx : MonoBehaviour
    {
        private Vector3 _from, _to;
        private float _t, _dur, _delay, _life;
        private bool _fly;
        private CanvasGroup _group;
        private Action _done;

        /// <summary>Flies a chip (or any element) from one screen point to another, then removes it.</summary>
        public static void FlyChip(Transform layer, Vector3 from, Vector3 to, double value, float delay = 0, float dur = 0.45f, Action done = null)
        {
            var chip = Ui.Chip(layer, new Vector2(0.5f, 0.5f), Vector2.zero, 56, value);
            chip.position = from;
            var f = chip.gameObject.AddComponent<Fx>();
            f._from = from; f._to = to; f._dur = dur; f._delay = delay; f._fly = true; f._done = done;
            chip.localScale = delay > 0 ? Vector3.zero : Vector3.one;
        }

        /// <summary>A bubble with a short message that floats up and fades.</summary>
        public static void Bubble(Transform layer, Vector3 at, string text, Color color)
        {
            var rt = Ui.Box("Bubble", layer, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(260, 80));
            rt.position = at;
            var bg = rt.gameObject.AddComponent<Image>();
            bg.sprite = Ui.Rounded; bg.type = Image.Type.Sliced; bg.color = color; bg.raycastTarget = false;
            Ui.Label(rt, text, 34, Color.white, TextAnchor.MiddleCenter, true);
            var f = rt.gameObject.AddComponent<Fx>();
            f._group = rt.gameObject.AddComponent<CanvasGroup>();
            f._group.blocksRaycasts = false;
            f._from = at; f._to = at + new Vector3(0, 60, 0) * rt.lossyScale.y; f._dur = 2.2f; f._life = 2.2f;
        }

        private void Update()
        {
            if (_delay > 0) { _delay -= Time.unscaledDeltaTime; if (_delay <= 0) transform.localScale = Vector3.one; return; }
            _t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(_t / _dur);
            if (_fly)
            {
                float e = 1 - (1 - k) * (1 - k);
                var p = Vector3.Lerp(_from, _to, e);
                p.y += Mathf.Sin(k * Mathf.PI) * 40f * transform.lossyScale.y;
                transform.position = p;
                if (k >= 1) { _done?.Invoke(); Destroy(gameObject); }
            }
            else
            {
                transform.position = Vector3.Lerp(_from, _to, Mathf.SmoothStep(0, 1, k));
                if (_group != null) _group.alpha = k < 0.7f ? 1 : 1 - (k - 0.7f) / 0.3f;
                if (_t >= _life) Destroy(gameObject);
            }
        }
    }
}
