// Upgrade icons, painted in code like the rest of the game (the project ships no image files).
// Each icon is a few anti-aliased shapes on a round badge colored by the upgrade's category.
// Coordinates are on a 64x64 grid with y pointing down.
using System;
using System.Collections.Generic;

namespace EinsteinFrank
{
    public static class Icons
    {
        public const int N = 64;
        public delegate float Sdf(float x, float y); // signed distance in pixels, negative inside

        public struct Col
        {
            public float r, g, b, a;
            public static Col Hex(string h, float a = 1)
            {
                h = h.TrimStart('#');
                return new Col { r = Convert.ToInt32(h.Substring(0, 2), 16) / 255f, g = Convert.ToInt32(h.Substring(2, 2), 16) / 255f, b = Convert.ToInt32(h.Substring(4, 2), 16) / 255f, a = a };
            }
        }

        // RGBA, row 0 at the top.
        public class Canvas
        {
            public readonly float[] px = new float[N * N * 4];

            public void Paint(Sdf d, Col c, float grow = 0)
            {
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                    {
                        float cov = Clamp01(0.5f - (d(x + 0.5f, y + 0.5f) - grow)) * c.a;
                        if (cov <= 0) continue;
                        int i = (y * N + x) * 4;
                        float a0 = px[i + 3], a = cov + a0 * (1 - cov);
                        px[i] = (c.r * cov + px[i] * a0 * (1 - cov)) / a;
                        px[i + 1] = (c.g * cov + px[i + 1] * a0 * (1 - cov)) / a;
                        px[i + 2] = (c.b * cov + px[i + 2] * a0 * (1 - cov)) / a;
                        px[i + 3] = a;
                    }
            }

            // One object: the union of its shapes, with a dark outline around the whole thing.
            public void Fill(string hex, params Sdf[] parts) => Fill(Col.Hex(hex), parts);
            public void Fill(Col c, params Sdf[] parts)
            {
                Sdf u = Union(parts);
                Paint(u, Outline, 1.8f);
                Paint(u, c);
            }

            // Detail without an outline (stitches, holes, shine).
            public void Mark(string hex, params Sdf[] parts) => Paint(Union(parts), Col.Hex(hex));
        }

        static readonly Col Outline = Col.Hex("#120f0c", 0.95f);

        static float Clamp01(float v) => v < 0 ? 0 : v > 1 ? 1 : v;
        static float Len(float x, float y) => (float)Math.Sqrt(x * x + y * y);

        static Sdf Union(Sdf[] parts) => (x, y) => { float d = float.MaxValue; foreach (var p in parts) d = Math.Min(d, p(x, y)); return d; };

        // ---------- shapes ----------
        public static Sdf Circle(float cx, float cy, float r) => (x, y) => Len(x - cx, y - cy) - r;
        public static Sdf Ellipse(float cx, float cy, float rx, float ry) => (x, y) => (Len((x - cx) / rx, (y - cy) / ry) - 1) * Math.Min(rx, ry);
        public static Sdf Ring(float cx, float cy, float r, float w) => (x, y) => Math.Abs(Len(x - cx, y - cy) - r) - w / 2;

        // A line with round ends, w pixels thick.
        public static Sdf Seg(float x0, float y0, float x1, float y1, float w) => (x, y) =>
        {
            float dx = x1 - x0, dy = y1 - y0, l2 = dx * dx + dy * dy;
            float t = l2 > 0 ? Clamp01(((x - x0) * dx + (y - y0) * dy) / l2) : 0;
            return Len(x - x0 - dx * t, y - y0 - dy * t) - w / 2;
        };

        // Axis-aligned box from its center and half sizes, with rounded corners.
        public static Sdf Box(float cx, float cy, float hw, float hh, float round = 0) => (x, y) =>
        {
            float qx = Math.Abs(x - cx) - hw + round, qy = Math.Abs(y - cy) - hh + round;
            return Len(Math.Max(qx, 0), Math.Max(qy, 0)) + Math.Min(Math.Max(qx, qy), 0) - round;
        };

        // Convex polygon from x,y pairs in either winding.
        public static Sdf Poly(params float[] p)
        {
            int n = p.Length / 2;
            float area = 0;
            for (int i = 0; i < n; i++) { int j = (i + 1) % n; area += p[i * 2] * p[j * 2 + 1] - p[j * 2] * p[i * 2 + 1]; }
            float s = area > 0 ? 1 : -1;
            return (x, y) =>
            {
                float d = float.MinValue;
                for (int i = 0; i < n; i++)
                {
                    int j = (i + 1) % n;
                    float ex = p[j * 2] - p[i * 2], ey = p[j * 2 + 1] - p[i * 2 + 1], l = Len(ex, ey);
                    // outward normal for this winding
                    float nx = s * ey / l, ny = -s * ex / l;
                    d = Math.Max(d, (x - p[i * 2]) * nx + (y - p[i * 2 + 1]) * ny);
                }
                return d;
            };
        }

        // ---------- shared pieces ----------
        const string Bone = "#e8e0c8", Dirt = "#5a4030", Skin = "#8fa37a", Pink = "#f0a0b0", Gold = "#ffd34d", Spark = "#8fd8ff", Rat = "#8a8290";

        static Sdf[] BoneShape(float x0, float y0, float x1, float y1, float w)
        {
            float dx = x1 - x0, dy = y1 - y0, l = Len(dx, dy), px = -dy / l * w * 0.6f, py = dx / l * w * 0.6f, k = w * 0.75f;
            return new[] { Seg(x0, y0, x1, y1, w), Circle(x0 + px, y0 + py, k), Circle(x0 - px, y0 - py, k), Circle(x1 + px, y1 + py, k), Circle(x1 - px, y1 - py, k) };
        }

        static void Bolt(Canvas c, float cx, float cy, float s, string hex = Spark) =>
            c.Fill(hex, Poly(cx + 2 * s, cy - 12 * s, cx + 8 * s, cy - 12 * s, cx + 1 * s, cy + 1 * s, cx - 6 * s, cy + 2 * s),
                Poly(cx - 4 * s, cy - 1 * s, cx + 6 * s, cy - 2 * s, cx - 4 * s, cy + 14 * s));

        static void Manikin(Canvas c, float cx, float s, string hex)
        {
            c.Fill("#8a6a3a", Seg(cx, 30 + 14 * s, cx, 54, 3 * s), Seg(cx - 8 * s, 54, cx + 8 * s, 54, 3 * s));
            c.Fill(hex, Poly(cx - 10 * s, 42 - 22 * s, cx + 10 * s, 42 - 22 * s, cx + 6 * s, 42, cx - 6 * s, 42), Circle(cx, 42 - 29 * s, 6 * s));
        }

        static void Twinkle(Canvas c, float x, float y, float r, string hex = "#ffe27a") =>
            c.Mark(hex, Seg(x, y - r, x, y + r, r * 0.35f), Seg(x - r, y, x + r, y, r * 0.35f));

        static void Rays(Canvas c, string hex, float cx, float cy, float r0, float r1, int n, float w)
        {
            var parts = new Sdf[n];
            for (int i = 0; i < n; i++)
            {
                double a = i * Math.PI * 2 / n;
                parts[i] = Seg(cx + (float)Math.Cos(a) * r0, cy + (float)Math.Sin(a) * r0, cx + (float)Math.Cos(a) * r1, cy + (float)Math.Sin(a) * r1, w);
            }
            c.Fill(hex, parts);
        }

        // ---------- the icons ----------
        static readonly Dictionary<string, Action<Canvas>> Draw = new Dictionary<string, Action<Canvas>>
        {
            // Graveyard
            ["carry"] = c =>
            {
                c.Fill(Bone, BoneShape(36, 18, 46, 8, 3.5f));
                c.Fill("#a07a4a", Ellipse(32, 40, 17, 15), Box(32, 23, 6, 5), Ellipse(32, 17, 8, 4));
                c.Mark("#d8c08a", Box(32, 25, 8, 1.6f));
            },
            ["speed"] = c =>
            {
                c.Mark("#d8e8ff", Seg(8, 26, 17, 26, 2.5f), Seg(6, 34, 16, 34, 2.5f), Seg(8, 42, 17, 42, 2.5f));
                c.Fill("#6a4a2a", Box(29, 30, 7, 13, 2), Box(35, 43, 13, 5, 3));
                c.Mark("#1e1a14", Box(35, 47.5f, 13, 1.5f));
                c.Mark("#c9a27a", Seg(25, 24, 33, 24, 1.5f), Seg(25, 30, 33, 30, 1.5f));
            },
            ["spawn"] = c =>
            {
                c.Fill(Dirt, Ellipse(32, 51, 24, 7));
                c.Fill("#9a9aa8", Box(30, 36, 11, 13), Circle(30, 24, 11));
                c.Mark("#5a5a66", Seg(30, 20, 30, 36, 2.5f), Seg(25, 25, 35, 25, 2.5f));
                c.Fill("#5fe36a", Seg(48, 49, 48, 40, 2), Ellipse(51, 39, 3.5f, 2));
            },
            ["attune"] = c =>
            {
                Manikin(c, 30, 1, "#d8c8a0");
                Twinkle(c, 49, 14, 6);
                Twinkle(c, 12, 30, 4);
            },
            ["benches"] = c =>
            {
                Manikin(c, 22, 0.8f, "#a89878");
                Manikin(c, 38, 0.9f, "#d8c8a0");
                c.Fill("#9dff5c", Seg(52, 8, 52, 20, 3.5f), Seg(46, 14, 58, 14, 3.5f));
            },
            ["lens"] = c =>
            {
                c.Fill("#6a4a2a", Seg(38, 38, 52, 52, 7));
                c.Paint(Circle(27, 27, 11), Col.Hex("#8fd8ff", 0.45f));
                c.Fill("#c8c8d0", Ring(27, 27, 12, 4));
                c.Mark("#ffffff", Seg(21, 23, 24, 19, 2));
            },
            ["stitch"] = c =>
            {
                c.Fill("#7a2020", Seg(12, 48, 46, 20, 5));
                foreach (float t in new[] { 0.2f, 0.5f, 0.8f })
                {
                    float x = 12 + 34 * t, y = 48 - 28 * t;
                    c.Mark("#e6e2d0", Seg(x - 4.5f, y - 5.5f, x + 4.5f, y + 5.5f, 2));
                }
                c.Fill("#d0d0d8", Seg(38, 52, 56, 34, 2.5f));
                c.Mark("#120f0c", Seg(53, 37, 54, 36, 1));
            },
            ["rats"] = c =>
            {
                c.Fill(Pink, Seg(16, 42, 7, 32, 2.2f), Seg(7, 32, 11, 22, 2));
                c.Fill(Rat, Ellipse(29, 39, 15, 10), Circle(44, 34, 8), Circle(43, 25, 4.5f));
                c.Mark(Pink, Circle(43, 25, 2.5f), Circle(52, 36, 2));
                c.Mark("#120f0c", Circle(46.5f, 32, 1.8f));
            },
            ["cheese"] = c =>
            {
                c.Fill(Gold, Poly(10, 46, 54, 46, 54, 20));
                c.Mark("#c9a020", Circle(41, 39, 3.5f), Circle(48, 30, 2.5f), Circle(28, 42, 2.5f));
            },
            ["cursed"] = c =>
            {
                c.Fill(Dirt, Ellipse(32, 50, 24, 9));
                void Flame(float x, float y, string hex) => c.Fill(hex, Circle(x, y, 5.5f), Poly(x - 5.2f, y - 1, x + 5.2f, y - 1, x, y - 14));
                Flame(19, 40, "#ff7a1a"); Flame(32, 35, "#7fe8ff"); Flame(45, 40, "#8cff3a");
            },
            // Mad Science
            ["mutation"] = c =>
            {
                c.Fill("#c8e8f0", Box(32, 16, 4.5f, 7), Poly(27.5f, 22, 36.5f, 22, 49, 52, 15, 52), Box(32, 9, 7, 2, 1));
                c.Mark("#8cff3a", Poly(21.5f, 37, 42.5f, 37, 48, 50.5f, 16, 50.5f));
                c.Mark("#e0ffe0", Circle(28, 44, 2.2f), Circle(36, 40, 1.6f), Circle(33, 30, 1.3f));
            },
            ["hp"] = c =>
            {
                c.Fill("#d14a4a", Circle(23, 25, 11), Circle(41, 25, 11), Poly(13.5f, 30, 50.5f, 30, 32, 52));
                c.Mark("#5a1414", Seg(32, 20, 32, 46, 2));
                c.Mark("#e6e2d0", Seg(27, 24, 37, 28, 2), Seg(27, 32, 37, 36, 2), Seg(28, 40, 36, 43, 2));
            },
            ["atk"] = c =>
            {
                var b = BoneShape(16, 48, 40, 24, 6);
                c.Fill(Bone, b[0], b[1], b[2], Poly(36, 20, 44, 28, 54, 10));
                c.Mark("#ffffff", Seg(41, 22, 49, 14, 1.3f));
            },
            // Abilities
            ["ab_burst"] = c =>
            {
                Rays(c, "#9dff5c", 32, 32, 12, 26, 8, 4);
                c.Fill("#9dff5c", Circle(32, 32, 11));
                c.Mark("#e0ffc0", Circle(32, 32, 5));
            },
            ["ab_grip"] = c =>
            {
                c.Fill(Dirt, Box(32, 53, 26, 5, 2));
                c.Fill(Skin, Box(32, 41, 8, 8, 3), Seg(26, 36, 23, 18, 4), Seg(30, 34, 29, 13, 4), Seg(34, 34, 35, 13, 4), Seg(38, 36, 41, 18, 4), Seg(39, 44, 48, 35, 4));
                c.Mark("#1e1a14", Circle(23, 17, 1.5f), Circle(29, 12, 1.5f), Circle(35, 12, 1.5f), Circle(41, 17, 1.5f));
            },
            ["ab_miasma"] = c =>
            {
                c.Fill("#8a6bbf", Circle(21, 36, 10), Circle(32, 28, 12), Circle(44, 35, 10), Box(32, 40, 20, 6, 5));
                c.Mark("#5a3f88", Circle(27, 32, 2.5f), Circle(37, 32, 2.5f), Box(32, 39, 4, 1.2f));
                c.Fill("#8a6bbf", Circle(20, 52, 2.5f), Circle(32, 55, 2), Circle(44, 52, 2.5f));
            },
            ["ab_frenzy"] = c =>
            {
                Bolt(c, 32, 31, 1.6f, "#ff5c5c");
                c.Mark("#ffe27a", Seg(10, 14, 16, 20, 2.5f), Seg(54, 14, 48, 20, 2.5f), Seg(8, 40, 15, 40, 2.5f), Seg(56, 40, 49, 40, 2.5f));
            },
            // Sparks (prestige)
            ["profit"] = c =>
            {
                c.Fill(Gold, Circle(32, 32, 17));
                c.Mark("#c9a020", Ring(32, 32, 13, 1.6f));
                Bolt(c, 32, 31, 0.9f);
            },
            ["hands"] = c =>
            {
                c.Fill(Skin, Box(30, 42, 9, 9, 4), Seg(23, 37, 20, 22, 4), Seg(28, 35, 27, 18, 4), Seg(33, 35, 34, 18, 4), Seg(37, 37, 40, 23, 4), Seg(38, 46, 46, 38, 4));
                c.Fill("#c9a27a", Box(30, 54, 7, 3));
                Bolt(c, 50, 18, 0.7f);
                Twinkle(c, 12, 14, 4, Spark);
            },
            ["ratking"] = c =>
            {
                c.Fill(Rat, Circle(32, 40, 13), Circle(20, 30, 6), Circle(44, 30, 6));
                c.Mark(Pink, Circle(20, 30, 3.2f), Circle(44, 30, 3.2f), Circle(32, 47, 2.6f));
                c.Mark("#120f0c", Circle(27, 39, 2), Circle(37, 39, 2));
                c.Fill(Gold, Box(32, 21, 11, 3), Poly(21, 19, 27, 19, 21, 8), Poly(29, 19, 35, 19, 32, 5), Poly(37, 19, 43, 19, 43, 8));
                c.Mark("#d14a4a", Circle(32, 21, 1.8f));
            },
            ["static"] = c =>
            {
                c.Fill(Dirt, Ellipse(32, 50, 24, 9));
                Bolt(c, 32, 26, 1.5f);
                Twinkle(c, 12, 18, 4, Spark);
                Twinkle(c, 52, 34, 3, Spark);
            },
            ["bones"] = c =>
            {
                c.Fill(Bone, BoneShape(16, 16, 48, 48, 5));
                c.Fill(Bone, BoneShape(48, 16, 16, 48, 5));
            },
            ["learner"] = c =>
            {
                c.Fill("#c7748c", Ellipse(28, 36, 17, 13));
                c.Mark("#8a4058", Seg(28, 24, 28, 48, 1.6f), Seg(18, 32, 24, 36, 1.6f), Seg(34, 30, 40, 34, 1.6f), Seg(20, 42, 25, 41, 1.6f), Seg(33, 42, 39, 41, 1.6f));
                c.Fill("#9dff5c", Seg(51, 48, 51, 24, 4), Poly(44, 27, 58, 27, 51, 15));
            },
            ["nest"] = c =>
            {
                c.Fill(Gold, Ellipse(32, 31, 11, 14));
                c.Mark("#ffffff", Ellipse(28, 25, 2.5f, 4));
                c.Fill("#7a5a32", Ellipse(32, 47, 22, 7));
                c.Mark("#4a3420", Seg(14, 45, 30, 50, 1.4f), Seg(26, 51, 46, 44, 1.4f), Seg(36, 50, 50, 47, 1.4f));
            },
        };

        static readonly Dictionary<string, string> BadgeHex = new Dictionary<string, string>
        {
            ["Graveyard"] = "#33482a", ["Mad Science"] = "#46305a", ["Abilities"] = "#5a2a2a", [""] = "#1f4258",
        };

        // Paints one icon: the category badge, then the icon's shapes. Unknown ids get a plain badge.
        public static Canvas Paint(string id, string category)
        {
            var c = new Canvas();
            var bg = Col.Hex(BadgeHex.TryGetValue(category ?? "", out var h) ? h : BadgeHex[""]);
            c.Paint(Circle(32, 32, 30.5f), bg);
            var rim = bg; rim.r = Math.Min(1, rim.r * 1.8f); rim.g = Math.Min(1, rim.g * 1.8f); rim.b = Math.Min(1, rim.b * 1.8f);
            c.Paint(Ring(32, 32, 29.5f, 2), rim);
            if (Draw.TryGetValue(id, out var draw)) draw(c);
            return c;
        }

        public static IEnumerable<string> Ids => Draw.Keys;

#if UNITY_5_3_OR_NEWER
        static readonly Dictionary<string, UnityEngine.Texture2D> cache = new Dictionary<string, UnityEngine.Texture2D>();

        public static UnityEngine.Texture2D Get(UpgradeInfo u)
        {
            if (cache.TryGetValue(u.Id, out var t) && t) return t;
            var c = Paint(u.Id, u.Cat);
            var px = new UnityEngine.Color[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    int i = (y * N + x) * 4;
                    px[(N - 1 - y) * N + x] = new UnityEngine.Color(c.px[i], c.px[i + 1], c.px[i + 2], c.px[i + 3]); // textures start at the bottom row
                }
            t = new UnityEngine.Texture2D(N, N, UnityEngine.TextureFormat.RGBA32, false) { filterMode = UnityEngine.FilterMode.Bilinear, wrapMode = UnityEngine.TextureWrapMode.Clamp };
            t.SetPixels(px);
            t.Apply();
            return cache[u.Id] = t;
        }
#endif
    }
}
