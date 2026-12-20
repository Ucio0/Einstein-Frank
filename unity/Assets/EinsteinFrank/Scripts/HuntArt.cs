// Procedural art for the hunt's night battlefield: noise textures, props and particles.
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace EinsteinFrank
{
    public static class HuntArt
    {
        // ---------- noise ----------
        static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 982451653);
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xffffff) / 16777215f;
            }
        }

        static int Wrap(int v, int p) => ((v % p) + p) % p;

        // Smooth value noise that repeats every `period` cells, so the textures tile without seams.
        static float Value(float x, float y, int period, int seed)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
            int xa = Wrap(x0, period), xb = Wrap(x0 + 1, period), ya = Wrap(y0, period), yb = Wrap(y0 + 1, period);
            return Mathf.Lerp(Mathf.Lerp(Hash(xa, ya, seed), Hash(xb, ya, seed), fx), Mathf.Lerp(Hash(xa, yb, seed), Hash(xb, yb, seed), fx), fy);
        }

        // Fractal noise over a 0..1 tile. Turbulence folds each octave around its middle, which gives crack-like ridges.
        public static float Fbm(float u, float v, int freq, int octaves, int seed, bool turbulence = false)
        {
            float sum = 0, amp = 0.5f, norm = 0;
            for (int i = 0; i < octaves; i++, amp *= 0.5f, freq *= 2)
            {
                float n = Value(u * freq, v * freq, freq, seed + i * 17);
                if (turbulence) n = Mathf.Abs(n * 2 - 1);
                sum += n * amp; norm += amp;
            }
            return sum / norm;
        }

        static float Smooth(float a, float b, float x) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, x));

        static Texture2D Bake(int n, System.Func<float, float, Color> f, bool tile)
        {
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++) px[y * n + x] = f((x + 0.5f) / n, (y + 0.5f) / n);
            var t = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = tile ? TextureWrapMode.Repeat : TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
            t.SetPixels(px);
            t.Apply();
            return t;
        }

        // ---------- textures ----------
        static Texture2D ground;
        // Grass, dry grass, dirt, mud and stone splatted together by noise, darkened along turbulence cracks.
        // Colors are light and neutral: the area's ground color tints them through the material.
        public static Texture2D Ground => ground ? ground : ground = Bake(512, (u, v) =>
        {
            float big = Fbm(u, v, 4, 4, 1), dry = Fbm(u, v, 8, 3, 2), rock = Fbm(u, v, 12, 2, 5);
            float cracks = Fbm(u, v, 16, 3, 3, true), grain = Fbm(u, v, 64, 2, 4);
            var c = Color.Lerp(new Color(0.55f, 0.66f, 0.45f), new Color(0.75f, 0.72f, 0.5f), Smooth(0.42f, 0.7f, dry));
            c = Color.Lerp(c, new Color(0.7f, 0.55f, 0.4f), Smooth(0.5f, 0.62f, big));
            c = Color.Lerp(c, new Color(0.36f, 0.3f, 0.25f), Smooth(0.66f, 0.8f, big) * 0.85f);
            c = Color.Lerp(c, new Color(0.72f, 0.72f, 0.7f), Smooth(0.7f, 0.8f, rock) * 0.7f);
            c *= (0.78f + 0.44f * grain) * Mathf.Lerp(0.6f, 1, Mathf.Clamp01(cracks * 4));
            c.a = 1;
            return c;
        }, true);

        // A per-face texture (cube faces map 0..1) whose edges and corners are chipped and paler: edge wear.
        static Texture2D Worn(Color body, Color worn, int seed, int stripes) => Bake(128, (u, v) =>
        {
            float edge = Mathf.Min(Mathf.Min(u, 1 - u), Mathf.Min(v, 1 - v));
            float wear = Smooth(0.02f, 0.14f, edge + (Fbm(u, v, 8, 3, seed) - 0.5f) * 0.18f);
            var c = Color.Lerp(worn, body, wear) * (0.75f + 0.4f * Fbm(u, v, 4, 4, seed + 9));
            if (stripes > 0 && Mathf.Repeat(v * stripes, 1) < 0.08f) c *= 0.55f; // planks or shingle rows
            c.a = 1;
            return c;
        }, false);

        static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();
        public static Material TexMat(string key, System.Func<Texture2D> make, Color tint)
        {
            if (mats.TryGetValue(key, out var m)) return m;
            m = new Material(Look.LitShader) { mainTexture = make(), color = tint };
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", m.mainTexture);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", tint);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.05f);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.05f);
            return mats[key] = m;
        }

        static Material Wall => TexMat("wall", () => Worn(new Color(0.42f, 0.36f, 0.3f), new Color(0.7f, 0.66f, 0.58f), 21, 7), Color.white);
        static Material Roof => TexMat("roof", () => Worn(new Color(0.36f, 0.18f, 0.15f), new Color(0.55f, 0.42f, 0.36f), 22, 9), Color.white);
        static Material Bark => TexMat("bark", () => Worn(new Color(0.17f, 0.13f, 0.1f), new Color(0.3f, 0.26f, 0.22f), 23, 0), Color.white);
        static Material Stone => TexMat("stone", () => Worn(new Color(0.4f, 0.41f, 0.43f), new Color(0.62f, 0.62f, 0.6f), 24, 0), Color.white);

        // ---------- placement ----------
        // Poisson disk sampling by dart throwing: up to `count` points inside `area`, each at least
        // minDist from the others and from everything already in `taken` (which they join).
        public static List<Vector2> Poisson(Rect area, float minDist, int count, List<Vector2> taken)
        {
            var pts = new List<Vector2>();
            for (int i = 0; i < count * 30 && pts.Count < count; i++)
            {
                var p = new Vector2(R.Range(area.xMin, area.xMax), R.Range(area.yMin, area.yMax));
                if (taken.All(q => (q - p).sqrMagnitude >= minDist * minDist)) { pts.Add(p); taken.Add(p); }
            }
            return pts;
        }

        // ---------- props (unit scale, front faces -Z toward the hunt camera) ----------
        public static Transform House(Transform parent)
        {
            var h = Look.Group("House", parent);
            Look.Prim(PrimitiveType.Cube, Wall, h, new Vector3(0, 1.1f, 0), new Vector3(3.2f, 2.2f, 2.4f), "walls");
            // A cube turned 45 degrees fills both gables; two slabs on top make the roof.
            Look.Prim(PrimitiveType.Cube, Wall, h, new Vector3(0, 2.2f, 0), new Vector3(2.2f, 2.2f, 2.3f), "gable").transform.localRotation = Quaternion.Euler(0, 0, 45);
            foreach (int sx in new[] { -1, 1 })
                Look.Prim(PrimitiveType.Cube, Roof, h, new Vector3(sx * 0.82f, 3.05f, 0), new Vector3(2.5f, 0.14f, 2.7f), "roof").transform.localRotation = Quaternion.Euler(0, 0, -sx * 45);
            Look.Prim(PrimitiveType.Cube, Stone, h, new Vector3(0.9f, 3.4f, 0.5f), new Vector3(0.4f, 1.1f, 0.4f), "chimney");
            Look.Prim(PrimitiveType.Cube, Look.Lit(GameData.Hex("#2a1c12")), h, new Vector3(0.7f, 0.55f, -1.22f), new Vector3(0.65f, 1.1f, 0.06f), "door");
            Look.Prim(PrimitiveType.Cube, Look.Lit(GameData.Hex("#f2c86a"), GameData.Hex("#f2a040")), h, new Vector3(-0.7f, 1.3f, -1.22f), new Vector3(0.55f, 0.5f, 0.06f), "window");
            // Warm window light spilling onto the ground and nearby fighters.
            var l = new GameObject("Window light").AddComponent<Light>();
            l.transform.SetParent(h, false);
            l.transform.localPosition = new Vector3(-0.7f, 1.2f, -2f);
            l.type = LightType.Point; l.color = GameData.Hex("#ffb060"); l.range = 6; l.intensity = 1.2f; l.shadows = LightShadows.None;
            return h;
        }

        // A dead tree grown by recursive branching: every branch splits into two or three shorter, thinner ones.
        public static Transform Tree(Transform parent)
        {
            var t = Look.Group("Tree", parent);
            Branch(t, R.Range(1.8f, 2.6f), 0.2f, 3);
            return t;
        }

        static void Branch(Transform at, float len, float rad, int depth)
        {
            Look.Prim(PrimitiveType.Cylinder, Bark, at, new Vector3(0, len / 2, 0), new Vector3(rad * 2, len / 2, rad * 2), "branch");
            if (depth == 0) return;
            int n = R.Chance(0.35f) ? 3 : 2;
            float spin = R.Range(0, 360);
            for (int i = 0; i < n; i++)
            {
                var c = Look.Group("fork", at);
                c.localPosition = new Vector3(0, len * R.Range(0.8f, 0.97f), 0);
                c.localRotation = Quaternion.Euler(R.Range(22, 48), spin + i * 360f / n + R.Range(-25, 25), 0);
                Branch(c, len * R.Range(0.62f, 0.78f), rad * 0.62f, depth - 1);
            }
        }

        public static Transform Rock(Transform parent)
        {
            var r = Look.Group("Rock", parent);
            float s = R.Range(0.3f, 0.7f);
            Look.Prim(PrimitiveType.Sphere, Stone, r, new Vector3(0, s * 0.25f, 0), new Vector3(s * R.Range(1, 1.6f), s * 0.7f, s), "rock");
            return r;
        }

        public static void CastShadows(Transform t)
        {
            foreach (var r in t.GetComponentsInChildren<MeshRenderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        }

        // ---------- particles ----------
        static Material particleMat;

        // A world-space particle system with soft round particles that fade in and out.
        public static ParticleSystem Particles(Transform parent, string name, Color c, ParticleSystem.MinMaxCurve size, float life, float speed, int max)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.startColor = c; main.startSize = size; main.startLifetime = life; main.startSpeed = speed;
            main.maxParticles = max; main.simulationSpace = ParticleSystemSimulationSpace.World;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                         new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.2f), new GradientAlphaKey(1, 0.7f), new GradientAlphaKey(0, 1) });
            col.color = fade;
            if (!particleMat)
            {
                particleMat = new Material(Look.UnlitShader) { mainTexture = Look.Soft.texture };
                if (particleMat.HasProperty("_BaseMap")) particleMat.SetTexture("_BaseMap", Look.Soft.texture);
            }
            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = particleMat;
            return ps;
        }

        // Particles drifting in every direction from a flat box (the ground area), emitted steadily.
        public static ParticleSystem Drift(Transform parent, string name, Color c, ParticleSystem.MinMaxCurve size, float life, float speed, float rate, Vector3 box, float height)
        {
            var ps = Particles(parent, name, c, size, life, speed, 400);
            ps.transform.localPosition = new Vector3(0, height, 0);
            var em = ps.emission; em.rateOverTime = rate;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = box; sh.randomDirectionAmount = 1;
            ps.Play();
            return ps;
        }
    }
}
