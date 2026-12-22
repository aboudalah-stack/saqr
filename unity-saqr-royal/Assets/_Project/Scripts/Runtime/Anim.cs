using UnityEngine;

namespace SaqrRoyal.Game
{
    /// <summary>Gently grows and shrinks, for the "win" badges on winning boxes.</summary>
    public sealed class Pulse : MonoBehaviour
    {
        public float Amount = 0.08f, Speed = 5f;
        private void OnDisable() => transform.localScale = Vector3.one;
        private void Update()
        {
            float s = 1f + Mathf.Sin(Time.unscaledTime * Speed) * Amount;
            transform.localScale = new Vector3(s, s, 1);
        }
    }

    /// <summary>Pops in, stays, then fades out and hides itself (round start banner, BIG WIN).</summary>
    public sealed class PopShow : MonoBehaviour
    {
        private float _t, _stay;
        private CanvasGroup _g;

        public static void Show(GameObject go, float stay)
        {
            var p = go.GetComponent<PopShow>() ?? go.AddComponent<PopShow>();
            p._g = go.GetComponent<CanvasGroup>() ?? go.AddComponent<CanvasGroup>();
            p._g.blocksRaycasts = false;
            p._t = 0; p._stay = stay;
            go.transform.SetAsLastSibling();
            go.SetActive(true);
        }

        private void Update()
        {
            _t += Time.unscaledDeltaTime;
            float s = _t < 0.25f ? Mathf.Lerp(0.3f, 1.08f, _t / 0.25f) : _t < 0.35f ? Mathf.Lerp(1.08f, 1f, (_t - 0.25f) / 0.1f) : 1f;
            transform.localScale = new Vector3(s, s, 1);
            float end = 0.35f + _stay;
            _g.alpha = _t < end ? 1f : Mathf.Clamp01(1f - (_t - end) / 0.3f);
            if (_t > end + 0.3f) gameObject.SetActive(false);
        }
    }
}
