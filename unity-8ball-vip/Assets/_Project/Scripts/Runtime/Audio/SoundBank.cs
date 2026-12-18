using PoolVip.Core;
using UnityEngine;

namespace PoolVip.Game
{
    /// <summary>
    /// Game sounds made in code (no audio files): ball clicks, cushion thuds, pocket drops, the cue strike,
    /// UI taps and short win / lose jingles. Volume follows the impact speed.
    /// </summary>
    public sealed class SoundBank : MonoBehaviour
    {
        public static SoundBank Instance { get; private set; }
        private const string PrefMuted = "pool.muted";
        private const int Rate = 44100;

        private AudioSource[] _voices;
        private int _next;
        private AudioClip _click, _clickSoft, _cushion, _pocket, _strike, _ui, _win, _lose, _coins;
        private float _lastBallBall;

        public bool Muted { get; private set; }

        public static SoundBank Build(Transform parent)
        {
            var go = new GameObject("Sounds");
            go.transform.SetParent(parent, false);
            var bank = go.AddComponent<SoundBank>();
            bank.Init();
            Instance = bank;
            return bank;
        }

        private void Init()
        {
            _voices = new AudioSource[12];
            for (int i = 0; i < _voices.Length; i++)
            {
                _voices[i] = gameObject.AddComponent<AudioSource>();
                _voices[i].playOnAwake = false;
                _voices[i].spatialBlend = 0f;
            }
            Muted = PlayerPrefs.GetInt(PrefMuted, 0) == 1;
            AudioListener.volume = Muted ? 0f : 1f;

            var rng = new System.Random(11);
            _click = Make("BallClick", 0.05f, (t, n) => Bell(t, 3900f, 70f) * 0.8f + Bell(t, 6200f, 120f) * 0.4f + Noise(rng) * Mathf.Exp(-t * 900f) * 0.6f);
            _clickSoft = Make("BallClickSoft", 0.05f, (t, n) => Bell(t, 3300f, 90f) * 0.6f + Noise(rng) * Mathf.Exp(-t * 1200f) * 0.3f);
            _cushion = Make("Cushion", 0.14f, (t, n) => Bell(t, 140f, 30f) * 0.9f + Bell(t, 320f, 45f) * 0.4f + Noise(rng) * Mathf.Exp(-t * 300f) * 0.25f);
            _pocket = Make("Pocket", 0.45f, (t, n) =>
            {
                // a knock into the pocket, then the ball rolling down the return
                float knock = Bell(t, 220f, 25f) * 0.8f + Noise(rng) * Mathf.Exp(-t * 200f) * 0.4f;
                float roll = t > 0.08f ? (Mathf.Sin(2 * Mathf.PI * 90f * t) * 0.3f + Noise(rng) * 0.15f) * Mathf.Exp(-(t - 0.08f) * 7f) * Mathf.Clamp01((t - 0.08f) * 30f) : 0f;
                return knock + roll;
            });
            _strike = Make("Strike", 0.09f, (t, n) => Bell(t, 1900f, 80f) * 0.6f + Bell(t, 900f, 60f) * 0.5f + Noise(rng) * Mathf.Exp(-t * 700f) * 0.5f);
            _ui = Make("Tap", 0.06f, (t, n) => Mathf.Sin(2 * Mathf.PI * 1250f * t) * Mathf.Exp(-t * 70f) * 0.5f);
            _coins = Make("Coins", 0.6f, (t, n) =>
            {
                float s = 0f;
                for (int k = 0; k < 5; k++)
                {
                    float t0 = k * 0.09f;
                    if (t >= t0) s += Bell(t - t0, 2600f + k * 380f, 18f) * 0.35f;
                }
                return s;
            });
            _win = Jingle("Win", new[] { 523.25f, 659.25f, 783.99f, 1046.5f }, 0.13f);
            _lose = Jingle("Lose", new[] { 392f, 349.23f, 311.13f, 261.63f }, 0.18f);
        }

        private static float Noise(System.Random r) => (float)(r.NextDouble() * 2 - 1);
        private static float Bell(float t, float freq, float decay) => Mathf.Sin(2 * Mathf.PI * freq * t) * Mathf.Exp(-t * decay);

        private static AudioClip Make(string name, float seconds, System.Func<float, int, float> wave)
        {
            int n = Mathf.CeilToInt(seconds * Rate);
            var data = new float[n];
            float peak = 0.0001f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float attack = Mathf.Clamp01(i / 40f);
                data[i] = wave(t, i) * attack;
                peak = Mathf.Max(peak, Mathf.Abs(data[i]));
            }
            float g = 0.9f / peak;
            for (int i = 0; i < n; i++) data[i] *= g;
            var clip = AudioClip.Create(name, n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip Jingle(string name, float[] notes, float step)
        {
            float total = step * notes.Length + 0.5f;
            return Make(name, total, (t, i) =>
            {
                float s = 0f;
                for (int k = 0; k < notes.Length; k++)
                {
                    float t0 = k * step;
                    if (t < t0) continue;
                    float u = t - t0;
                    float decay = k == notes.Length - 1 ? 3.5f : 9f;
                    s += (Mathf.Sin(2 * Mathf.PI * notes[k] * u) + 0.3f * Mathf.Sin(4 * Mathf.PI * notes[k] * u)) * Mathf.Exp(-u * decay);
                }
                return s * 0.5f;
            });
        }

        private void Play(AudioClip clip, float volume, float pitch = 1f)
        {
            if (Muted || clip == null || volume <= 0.01f) return;
            var v = _voices[_next];
            _next = (_next + 1) % _voices.Length;
            v.pitch = pitch;
            v.PlayOneShot(clip, Mathf.Clamp01(volume));
        }

        /// <summary>Plays the sound of a physics event (speed in m/s).</summary>
        public void PlayEvent(ShotEvent e)
        {
            float speed = (float)e.Speed;
            switch (e.Type)
            {
                case ShotEventType.BallBall:
                    if (Time.time - _lastBallBall < 0.012f && speed < 0.5f) return; // avoid a buzz from resting contacts
                    _lastBallBall = Time.time;
                    float vol = Mathf.Clamp01(speed / 3.5f);
                    Play(vol > 0.25f ? _click : _clickSoft, 0.15f + vol * 0.85f, 0.94f + Random.value * 0.12f);
                    break;
                case ShotEventType.BallCushion:
                    Play(_cushion, Mathf.Clamp01(speed / 3f) * 0.8f, 0.9f + Random.value * 0.2f);
                    break;
                case ShotEventType.Pocketed:
                    Play(_pocket, 0.9f, 0.95f + Random.value * 0.1f);
                    break;
            }
        }

        public void PlayStrike(float power) => Play(_strike, 0.25f + power * 0.75f, 0.9f + power * 0.2f);
        public void PlayTap() => Play(_ui, 0.5f);
        public void PlayCoins() => Play(_coins, 0.8f);
        public void PlayWin() => Play(_win, 0.8f);
        public void PlayLose() => Play(_lose, 0.7f);

        public void SetMuted(bool muted)
        {
            Muted = muted;
            AudioListener.volume = muted ? 0f : 1f;
            PlayerPrefs.SetInt(PrefMuted, muted ? 1 : 0);
            PlayerPrefs.Save();
        }
    }
}
