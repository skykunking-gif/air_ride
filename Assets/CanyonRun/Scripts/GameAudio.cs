using UnityEngine;

namespace CanyonRun
{
    // 合成音（アセット不要）。音量はミキサーの代わりに静的ゲイン層で管理
    public class GameAudio : MonoBehaviour
    {
        public static float SfxGain = 0.8f;
        public static float MusicGain = 0.6f;   // 環境音（風）
        public static GameAudio Instance { get; private set; }

        const int Rate = 44100;
        AudioSource engine, burner, wind, oneShot, warn;
        AudioClip blip, miss, beep, crash, sting, click, whoosh;
        float engineVol, burnerVol, windVol = 0.5f;

        void Awake()
        {
            Instance = this;
            var rnd = new System.Random(3);

            engine = Loop("Engine", Synth(2.0f, (t, r) => Brown(r, 0.02f) * 0.6f + Saw(t, 55f) * 0.25f + Mathf.Sin(t * 2f * Mathf.PI * 110f) * 0.15f, rnd, loop: true));
            burner = Loop("Burner", Synth(2.0f, (t, r) => Brown(r, 0.18f) * 0.9f, rnd, loop: true));
            wind = Loop("Wind", Synth(6.0f, (t, r) => Brown(r, 0.01f) * (0.6f + 0.4f * Mathf.Sin(t * Mathf.PI * 2f / 6f)), rnd, loop: true));

            oneShot = gameObject.AddComponent<AudioSource>();
            oneShot.playOnAwake = false; oneShot.spatialBlend = 0f;
            warn = gameObject.AddComponent<AudioSource>();
            warn.playOnAwake = false; warn.spatialBlend = 0f;

            blip = Synth(0.09f, (t, r) => Mathf.Sin(2f * Mathf.PI * Sweep(t, 0.09f, 880f, 1320f)) * Mathf.Exp(-t * 25f), rnd);
            miss = Synth(0.28f, (t, r) => Square(t, Mathf.Lerp(240f, 140f, t / 0.28f)) * 0.5f * Mathf.Exp(-t * 6f), rnd);
            beep = Synth(0.08f, (t, r) => Square(t, 1040f) * 0.35f, rnd);
            crash = Synth(1.8f, (t, r) => (Brown(r, 0.12f) * 1.4f + Mathf.Sin(2f * Mathf.PI * 48f * t) * 0.8f) * Mathf.Exp(-t * 2.4f), rnd);
            sting = Synth(0.6f, (t, r) =>
            {
                float s = 0f;
                float[] f = { 523.25f, 659.25f, 783.99f };
                for (int i = 0; i < 3; i++)
                {
                    float st = i * 0.11f;
                    if (t >= st) s += Mathf.Sin(2f * Mathf.PI * f[i] * (t - st)) * Mathf.Exp(-(t - st) * 4f) * 0.4f;
                }
                return s;
            }, rnd);
            click = Synth(0.02f, (t, r) => ((float)r.NextDouble() * 2f - 1f) * 0.4f, rnd);
            whoosh = Synth(0.5f, (t, r) => Brown(r, 0.1f) * Mathf.Sin(Mathf.PI * t / 0.5f) * 1.2f, rnd);
        }

        AudioSource Loop(string name, AudioClip clip)
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.clip = clip; s.loop = true; s.playOnAwake = false; s.spatialBlend = 0f; s.volume = 0f;
            s.Play();
            return s;
        }

        // speed01 0..1, boost01 0..1
        public void SetEngine(bool on, float speed01, float boost01)
        {
            engineVol = on ? Mathf.Lerp(0.25f, 0.45f, speed01) : 0f;
            burnerVol = on ? boost01 * 0.5f : 0f;
            engine.pitch = Mathf.Lerp(0.8f, 1.35f, speed01);
            burner.pitch = Mathf.Lerp(0.9f, 1.15f, boost01);
        }

        public void SetWind(float v) => windVol = v;

        void Update()
        {
            float k = 1f - Mathf.Exp(-8f * Time.unscaledDeltaTime);
            float paused = Time.timeScale == 0f ? 0.5f : 1f; // ポーズ中は -6dB
            engine.volume = Mathf.Lerp(engine.volume, engineVol * SfxGain * paused, k);
            burner.volume = Mathf.Lerp(burner.volume, burnerVol * SfxGain * paused, k);
            wind.volume = Mathf.Lerp(wind.volume, windVol * MusicGain * paused, k);
        }

        public void PlayBlip() { oneShot.pitch = Random.Range(0.92f, 1.08f); oneShot.PlayOneShot(blip, SfxGain); }
        public void PlayMiss() { oneShot.pitch = 1f; oneShot.PlayOneShot(miss, SfxGain); }
        public void PlayBeep() { warn.pitch = 1f; warn.PlayOneShot(beep, SfxGain * 0.8f); }
        public void PlayCrash() { oneShot.pitch = 1f; oneShot.PlayOneShot(crash, SfxGain); }
        public void PlaySting() { oneShot.pitch = 1f; oneShot.PlayOneShot(sting, SfxGain); }
        public void PlayClick() { oneShot.pitch = 1f; oneShot.PlayOneShot(click, SfxGain); }
        public void PlayWhoosh() { oneShot.pitch = Random.Range(0.9f, 1.1f); oneShot.PlayOneShot(whoosh, SfxGain * 0.7f); }

        // ---------- 合成 ----------
        float brownState;
        float Brown(System.Random r, float amount)
        {
            float white = (float)r.NextDouble() * 2f - 1f;
            brownState = Mathf.Clamp(brownState + white * amount, -1f, 1f) * 0.995f;
            return brownState;
        }

        static float Saw(float t, float f) => 2f * (t * f - Mathf.Floor(t * f + 0.5f));
        static float Square(float t, float f) => Mathf.Sin(2f * Mathf.PI * f * t) >= 0f ? 1f : -1f;
        static float Sweep(float t, float dur, float f0, float f1) => f0 * t + (f1 - f0) * t * t / (2f * dur);

        AudioClip Synth(float seconds, System.Func<float, System.Random, float> fn, System.Random rnd, bool loop = false)
        {
            int n = Mathf.CeilToInt(seconds * Rate);
            var data = new float[n];
            brownState = 0f;
            for (int i = 0; i < n; i++) data[i] = fn(i / (float)Rate, rnd);

            if (loop)
            {
                // 先頭と末尾をクロスフェードして継ぎ目を消す
                int fade = Rate / 4;
                for (int i = 0; i < fade; i++)
                {
                    float a = i / (float)fade;
                    data[i] = data[i] * a + data[n - fade + i] * (1f - a);
                }
                System.Array.Resize(ref data, n - fade);
                n = data.Length;
            }
            else
            {
                int edge = Mathf.Min(Rate / 200, n / 2); // 5ms のフェード
                for (int i = 0; i < edge; i++)
                {
                    float a = i / (float)edge;
                    data[i] *= a; data[n - 1 - i] *= a;
                }
            }

            float peak = 0.001f;
            for (int i = 0; i < n; i++) peak = Mathf.Max(peak, Mathf.Abs(data[i]));
            float g = 0.9f / peak;
            for (int i = 0; i < n; i++) data[i] *= g;

            var clip = AudioClip.Create("synth", n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
