using UnityEngine;

namespace SaqrRoyal.Game
{
    /// <summary>Short sounds made in code (no audio files): taps, cards, chips, win and lose.</summary>
    public static class Sfx
    {
        public static AudioClip Click, Card, Chip, Win, Lose, Tick, Turn;
        private static AudioSource _src;
        public static bool Muted
        {
            get => PlayerPrefs.GetInt("royal.mute", 0) == 1;
            set { PlayerPrefs.SetInt("royal.mute", value ? 1 : 0); PlayerPrefs.Save(); }
        }

        public static void Build(Transform root)
        {
            var go = new GameObject("Sounds");
            go.transform.SetParent(root, false);
            _src = go.AddComponent<AudioSource>();
            _src.playOnAwake = false;
            Click = Make("click", 0.05f, (t, i) => Mathf.Sin(2 * Mathf.PI * 1400 * t) * Env(t, 0.05f, 60));
            Tick = Make("tick", 0.04f, (t, i) => Mathf.Sin(2 * Mathf.PI * 2200 * t) * Env(t, 0.04f, 90) * 0.6f);
            Card = Make("card", 0.09f, (t, i) => Noise(i) * Env(t, 0.09f, 45) * 0.7f);
            Chip = Make("chip", 0.12f, (t, i) => (Mathf.Sin(2 * Mathf.PI * 3200 * t) * 0.5f + Mathf.Sin(2 * Mathf.PI * 4700 * t) * 0.3f + Noise(i) * 0.2f) * Env(t, 0.12f, 40));
            Turn = Make("turn", 0.30f, (t, i) => Mathf.Sin(2 * Mathf.PI * (t < 0.15f ? 880 : 1175) * t) * Env(t, 0.30f, 10) * 0.6f);
            Win = Make("win", 0.9f, (t, i) =>
            {
                float[] notes = { 523f, 659f, 784f, 1047f };
                int k = Mathf.Min(3, (int)(t / 0.15f));
                float lt = t - k * 0.15f;
                return Mathf.Sin(2 * Mathf.PI * notes[k] * t) * Mathf.Exp(-lt * 6) * 0.7f;
            });
            Lose = Make("lose", 0.6f, (t, i) => Mathf.Sin(2 * Mathf.PI * Mathf.Lerp(330, 180, t / 0.6f) * t) * Env(t, 0.6f, 4) * 0.5f);
        }

        public static void Play(AudioClip c, float vol = 1f)
        {
            if (_src == null || c == null || Muted) return;
            _src.PlayOneShot(c, vol);
        }

        private static float Env(float t, float len, float decay) => Mathf.Clamp01(t * 400) * Mathf.Exp(-t * decay) * Mathf.Clamp01((len - t) * 200);

        private static uint _seed = 12345;
        private static float Noise(int i) { _seed = _seed * 1664525u + 1013904223u; return ((_seed >> 9) / 8388608f) * 2f - 1f; }

        private static AudioClip Make(string name, float seconds, System.Func<float, int, float> f)
        {
            const int rate = 22050;
            int n = Mathf.CeilToInt(seconds * rate);
            var data = new float[n];
            for (int i = 0; i < n; i++) data[i] = Mathf.Clamp(f(i / (float)rate, i), -1f, 1f);
            var clip = AudioClip.Create(name, n, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
