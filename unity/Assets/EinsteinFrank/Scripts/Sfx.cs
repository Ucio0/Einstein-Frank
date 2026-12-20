// Synthesized audio: ambient music and sound effects, with a volume mixer.
// Ported from src/audio.js. Every clip is generated in code at startup, so the
// project has no audio files. Replace a clip in Clips with a real AudioClip to reskin.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace EinsteinFrank
{
    public class Sfx : MonoBehaviour
    {
        const int Rate = 44100;
        static Sfx inst;

        AudioSource sfxSrc, musicSrc, droneSrc;
        readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        AudioClip[] melody, bass;
        float musicTimer;
        int step;

        public static void Init(GameObject host)
        {
            if (inst && inst.gameObject == host) return;
            inst = host.AddComponent<Sfx>();
        }

        void Awake()
        {
            sfxSrc = gameObject.AddComponent<AudioSource>();
            musicSrc = gameObject.AddComponent<AudioSource>();
            droneSrc = gameObject.AddComponent<AudioSource>();
            foreach (var s in new[] { sfxSrc, musicSrc, droneSrc }) { s.playOnAwake = false; s.spatialBlend = 0; }
            BuildClips();
            droneSrc.clip = BuildDrone();
            droneSrc.loop = true;
            droneSrc.Play();
            Game.Settings.master = 0.4f; // every launch starts at 40% volume; the settings slider still changes it
            ApplyVolumes();
        }

        public static void ApplyVolumes()
        {
            if (!inst) return;
            var st = Game.Settings;
            AudioListener.volume = st.master;
            inst.musicSrc.volume = st.music * 0.5f;
            inst.droneSrc.volume = st.music * 0.5f;
            inst.sfxSrc.volume = st.sfx;
        }

        public static void Play(string name)
        {
            if (!inst || !inst.clips.TryGetValue(name, out var c)) return;
            inst.sfxSrc.PlayOneShot(c);
        }

        public static void PlayDelayed(string name, float delay)
        {
            if (!inst) return;
            inst.StartCoroutine(inst.Later(name, delay));
        }

        System.Collections.IEnumerator Later(string name, float delay)
        {
            yield return new WaitForSecondsRealtime(delay);
            Play(name);
        }

        // Slow, gloomy generative music: a drone plus a minor-key music-box melody.
        void Update()
        {
            musicTimer += Time.unscaledDeltaTime;
            if (musicTimer < 0.7f) return;
            musicTimer -= 0.7f;
            step++;
            if (UnityEngine.Random.value < 0.55f)
            {
                int i = UnityEngine.Random.Range(0, melody.Length);
                musicSrc.PlayOneShot(melody[i]);
                if (step % 4 == 0) musicSrc.PlayOneShot(bass[i]);
            }
        }

        // ---------- synthesis ----------
        enum Wave { Sine, Triangle, Square, Saw }

        class Buf
        {
            public float[] d;
            public Buf(float seconds) { d = new float[Mathf.CeilToInt(seconds * Rate)]; }
        }

        static float Osc(Wave w, double phase)
        {
            double p = phase - Math.Floor(phase);
            switch (w)
            {
                case Wave.Sine: return (float)Math.Sin(p * Math.PI * 2);
                case Wave.Triangle: return (float)(p < 0.5 ? 4 * p - 1 : 3 - 4 * p);
                case Wave.Square: return p < 0.5 ? 1f : -1f;
                default: return (float)(2 * p - 1);
            }
        }

        static float Env(float t, float dur, float vol, float attack)
        {
            const float lo = 0.0001f;
            if (t < 0 || t > dur) return 0;
            if (t < attack) return lo * Mathf.Pow(vol / lo, t / attack);
            return vol * Mathf.Pow(lo / vol, (t - attack) / Mathf.Max(0.0001f, dur - attack));
        }

        static void Tone(Buf b, float freq, float dur, Wave w = Wave.Sine, float vol = 0.3f, float slide = 0, float delay = 0, float attack = 0.005f)
        {
            int start = (int)(delay * Rate), n = (int)(dur * Rate);
            double phase = 0;
            float f1 = Mathf.Max(20, freq + slide);
            for (int i = 0; i < n && start + i < b.d.Length; i++)
            {
                float t = i / (float)Rate;
                float f = slide != 0 ? freq * Mathf.Pow(f1 / freq, t / dur) : freq;
                phase += f / Rate;
                b.d[start + i] += Osc(w, phase) * Env(t, dur, vol, attack);
            }
        }

        // Band/low-pass filtered white noise (RBJ biquad), like the WebAudio version.
        static void Noise(Buf b, float dur, float vol = 0.3f, float freq = 1200, float q = 1, bool lowpass = false, float delay = 0)
        {
            int start = (int)(delay * Rate), n = (int)(dur * Rate);
            double w0 = 2 * Math.PI * freq / Rate, cos = Math.Cos(w0), alpha = Math.Sin(w0) / (2 * q);
            double b0, b1, b2, a0 = 1 + alpha, a1 = -2 * cos, a2 = 1 - alpha;
            if (lowpass) { b0 = (1 - cos) / 2; b1 = 1 - cos; b2 = (1 - cos) / 2; }
            else { b0 = alpha; b1 = 0; b2 = -alpha; }
            double x1 = 0, x2 = 0, y1 = 0, y2 = 0;
            var rng = new System.Random(start + n);
            for (int i = 0; i < n && start + i < b.d.Length; i++)
            {
                double x = rng.NextDouble() * 2 - 1;
                double y = (b0 * x + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2) / a0;
                x2 = x1; x1 = x; y2 = y1; y1 = y;
                float t = i / (float)Rate;
                float g = vol * Mathf.Pow(0.0001f / vol, t / dur);
                b.d[start + i] += (float)y * g;
            }
        }

        AudioClip Clip(string name, Buf b)
        {
            var c = AudioClip.Create(name, b.d.Length, 1, Rate, false);
            c.SetData(b.d, 0);
            return c;
        }

        void Add(string name, float len, Action<Buf> build)
        {
            var b = new Buf(len);
            build(b);
            clips[name] = Clip(name, b);
        }

        void BuildClips()
        {
            Add("pickup", 0.15f, b => Tone(b, 300, 0.12f, Wave.Triangle, 0.25f, 200));
            Add("deposit", 0.25f, b => { Tone(b, 220, 0.1f, Wave.Square, 0.12f); Tone(b, 330, 0.15f, Wave.Square, 0.12f, 0, 0.08f); });
            Add("wrong", 0.3f, b => Tone(b, 140, 0.25f, Wave.Saw, 0.15f, -60));
            Add("drop", 0.2f, b => Noise(b, 0.15f, 0.2f, 300));
            Add("zap", 0.9f, b => { Noise(b, 0.6f, 0.5f, 2500, 0.5f); Tone(b, 80, 0.8f, Wave.Saw, 0.3f, 400); });
            Add("groan", 1f, b => { Tone(b, 110, 0.9f, Wave.Saw, 0.15f, -40, 0, 0.2f); Tone(b, 116, 0.9f, Wave.Saw, 0.1f, -50, 0, 0.2f); });
            Add("squeak", 0.2f, b => { Tone(b, 1800, 0.08f, Wave.Sine, 0.15f, 600); Tone(b, 2200, 0.08f, Wave.Sine, 0.12f, 500, 0.1f); });
            Add("coin", 0.3f, b => { Tone(b, 988, 0.08f, Wave.Square, 0.08f); Tone(b, 1319, 0.2f, Wave.Square, 0.08f, 0, 0.07f); });
            Add("buy", 0.3f, b => { Tone(b, 523, 0.1f, Wave.Triangle, 0.2f); Tone(b, 784, 0.2f, Wave.Triangle, 0.2f, 0, 0.08f); });
            Add("hit", 0.1f, b => Noise(b, 0.07f, 0.12f, 800));
            Add("gun", 0.15f, b => Noise(b, 0.12f, 0.18f, 2000, 0.3f));
            Add("spit", 0.12f, b => Noise(b, 0.1f, 0.1f, 600, 3));
            Add("death", 0.45f, b => Tone(b, 200, 0.4f, Wave.Triangle, 0.15f, -150));
            Add("boom", 0.55f, b => Noise(b, 0.5f, 0.4f, 200, 0.7f, true));
            Add("ability", 0.35f, b => { Tone(b, 200, 0.3f, Wave.Saw, 0.15f, 300); Noise(b, 0.3f, 0.15f, 900); });
            Add("bell", 2.6f, b => { Tone(b, 196, 2.5f, Wave.Sine, 0.3f); Tone(b, 196, 2.5f, Wave.Sine, 0.3f, 0, 0.02f); Tone(b, 392, 1.5f, Wave.Sine, 0.1f); });
            // Needle punching through skin, then the thread pulled tight (three variants so it does not sound robotic).
            for (int v = 0; v < 3; v++)
            {
                float k = v * 150;
                Add("stitch" + v, 0.25f, b => { Tone(b, 1500 + k, 0.03f, Wave.Triangle, 0.12f, -600); Noise(b, 0.05f, 0.18f, 4200, 2, false, 0.015f); Noise(b, 0.16f, 0.14f, 1700 + k, 4, false, 0.07f); });
            }
            // The altar swallows two parts and spits out a new one.
            Add("sacrifice", 1.6f, b => { Noise(b, 0.7f, 0.35f, 160, 0.7f, true); Tone(b, 65, 1.2f, Wave.Saw, 0.22f, -25, 0, 0.05f); Tone(b, 220, 1.1f, Wave.Sine, 0.12f, 440, 0.35f, 0.3f); Tone(b, 330, 1.0f, Wave.Sine, 0.08f, 660, 0.45f, 0.3f); });
            Add("click", 0.05f, b => Tone(b, 600, 0.04f, Wave.Square, 0.05f));
            // Happy rising arpeggio with a sparkle on top, for a veteran's body part getting better.
            Add("levelup", 1.1f, b =>
            {
                float[] notes = { 523.3f, 659.3f, 784f, 1046.5f };
                for (int i = 0; i < notes.Length; i++) { Tone(b, notes[i], 0.4f, Wave.Triangle, 0.18f, 0, i * 0.09f); Tone(b, notes[i] * 2, 0.25f, Wave.Sine, 0.05f, 0, i * 0.09f); }
                Tone(b, 1568f, 0.7f, Wave.Triangle, 0.14f, 0, 0.36f);
                Tone(b, 2093f, 0.6f, Wave.Sine, 0.08f, 0, 0.42f);
            });

            float[] scale = { 220, 261.6f, 293.7f, 329.6f, 349.2f, 415.3f, 440, 523.3f };
            melody = new AudioClip[scale.Length];
            bass = new AudioClip[scale.Length];
            for (int i = 0; i < scale.Length; i++)
            {
                var m = new Buf(1.65f); Tone(m, scale[i], 1.6f, Wave.Triangle, 0.12f); melody[i] = Clip("note" + i, m);
                var l = new Buf(2.55f); Tone(l, scale[i] / 2, 2.5f, Wave.Sine, 0.1f); bass[i] = Clip("bass" + i, l);
            }
        }

        // Three detuned saw drones through a slowly sweeping low-pass filter, as one seamless loop.
        AudioClip BuildDrone()
        {
            float lfoHz = 0.07f;
            float loop = 1f / lfoHz; // one full filter sweep
            int n = Mathf.CeilToInt(loop * Rate);
            var outBuf = new float[n];
            foreach (float f0 in new[] { 55f, 55.4f, 82.4f })
            {
                // Round each frequency so a whole number of cycles fits the loop (no click at the seam).
                double f = Math.Round(f0 * loop) / loop;
                double y1 = 0, y2 = 0, x1 = 0, x2 = 0;
                // Run two loops and keep the second so the filter state is warmed up.
                for (int pass = 0; pass < 2; pass++)
                    for (int i = 0; i < n; i++)
                    {
                        double t = i / (double)Rate;
                        double x = 2 * ((f * t) - Math.Floor(f * t)) - 1;
                        double cut = 300 + 150 * Math.Sin(2 * Math.PI * lfoHz * t);
                        double w0 = 2 * Math.PI * cut / Rate, c = Math.Cos(w0), a = Math.Sin(w0) / (2 * 0.707);
                        double b0 = (1 - c) / 2, b1 = 1 - c, b2 = (1 - c) / 2, a0 = 1 + a, a1 = -2 * c, a2 = 1 - a;
                        double y = (b0 * x + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2) / a0;
                        x2 = x1; x1 = x; y2 = y1; y1 = y;
                        if (pass == 1) outBuf[i] += (float)(y * 0.05);
                    }
            }
            var clip = AudioClip.Create("drone", n, 1, Rate, false);
            clip.SetData(outBuf, 0);
            return clip;
        }
    }
}
