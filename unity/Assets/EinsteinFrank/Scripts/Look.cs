// Procedural look: materials, low-poly body parts, zombies, rats, labels and 2D sprites.
// Ported from src/bodymesh.js. Everything is built from Unity primitives at runtime,
// so you can later swap any of these builders for real models and prefabs.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace EinsteinFrank
{
    public static class Look
    {
        public static float SizeScale(int s) => 0.7f + 0.15f * s;

        // ---------- shaders and materials ----------
        static bool? urp;
        static bool Urp => urp ??= GraphicsSettings.currentRenderPipeline != null;

        static Shader litShader, unlitShader, unlitOpaqueShader;
        public static Shader LitShader => litShader ? litShader : litShader = FindFirst(Urp ? new[] { "Universal Render Pipeline/Lit", "Universal Render Pipeline/Simple Lit" } : new[] { "Standard", "Legacy Shaders/Diffuse" });
        // Unlit, alpha-blended, no fog: used for ghosts, sprites, lines and the moon.
        public static Shader UnlitShader => unlitShader ? unlitShader : unlitShader = FindFirst(new[] { "Sprites/Default", "Universal Render Pipeline/2D/Sprite-Unlit-Default", "Unlit/Color" });
        // Unlit and opaque, for meshes and lines that need a flat color.
        public static Shader UnlitOpaqueShader => unlitOpaqueShader ? unlitOpaqueShader : unlitOpaqueShader = FindFirst(Urp ? new[] { "Universal Render Pipeline/Unlit", "Unlit/Color" } : new[] { "Unlit/Color", "Sprites/Default" });

        static Shader FindFirst(string[] names)
        {
            foreach (var n in names) { var s = Shader.Find(n); if (s) return s; }
            Debug.LogWarning("Einstein Frank: none of these shaders were found: " + string.Join(", ", names));
            return Shader.Find("Hidden/InternalErrorShader");
        }

        static readonly Dictionary<string, Material> matCache = new Dictionary<string, Material>();

        public static Material Lit(Color c, Color? emissive = null, float smooth = 0.1f, float metal = 0)
        {
            string key = $"L{c}{emissive}{smooth}{metal}";
            if (matCache.TryGetValue(key, out var m)) return m;
            m = new Material(LitShader) { color = c };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smooth);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal);
            if (emissive.HasValue)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emissive.Value * 0.8f);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            matCache[key] = m;
            return m;
        }

        // Opaque colors use a plain unlit shader; see-through ones use the sprite shader, which blends alpha.
        public static Material Unlit(Color c)
        {
            string key = $"U{c}";
            if (matCache.TryGetValue(key, out var m)) return m;
            m = new Material(c.a < 0.999f ? UnlitShader : UnlitOpaqueShader) { color = c };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            matCache[key] = m;
            return m;
        }

        static Material GhostMat => Unlit(new Color(0.62f, 0.97f, 1f, 0.18f));

        // ---------- primitives ----------
        // CreatePrimitive needs these collider types in a build; referencing them stops the build from stripping them.
        static readonly System.Type[] KeepForCreatePrimitive = { typeof(BoxCollider), typeof(SphereCollider), typeof(CapsuleCollider), typeof(MeshCollider) };

        static readonly Dictionary<PrimitiveType, Mesh> meshes = new Dictionary<PrimitiveType, Mesh>();
        public static Mesh PrimMesh(PrimitiveType t)
        {
            if (meshes.TryGetValue(t, out var m)) return m;
            var go = GameObject.CreatePrimitive(t);
            m = go.GetComponent<MeshFilter>().sharedMesh;
            Object.Destroy(go);
            meshes[t] = m;
            return m;
        }

        public static GameObject Prim(PrimitiveType t, Material mat, Transform parent, Vector3 pos, Vector3 scale, string name = null)
        {
            var go = new GameObject(name ?? t.ToString());
            go.AddComponent<MeshFilter>().sharedMesh = PrimMesh(t);
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            return go;
        }

        // Three.js style cylinder (height h, radius r) from Unity's 2-unit tall cylinder.
        static Vector3 Cyl(float r, float h) => new Vector3(r * 2, h / 2, r * 2);

        public static Transform Group(string name, Transform parent = null)
        {
            var t = new GameObject(name).transform;
            if (parent) t.SetParent(parent, false);
            return t;
        }

        public static void Clear(Transform t)
        {
            for (int i = t.childCount - 1; i >= 0; i--) Object.Destroy(t.GetChild(i).gameObject);
        }

        // ---------- procedural meshes ----------
        static readonly Dictionary<string, Mesh> meshCache = new Dictionary<string, Mesh>();

        // Turns shared vertices into a flat-shaded mesh. Each shared vertex gets the same random nudge,
        // so lumpy surfaces stay closed. Double-sided meshes also get every triangle reversed (for rags).
        static Mesh Finish(string key, List<Vector3> v, List<int> tris, float jitter, int seed, bool doubleSided)
        {
            if (jitter > 0)
            {
                var rnd = new System.Random(seed);
                var offs = new Dictionary<Vector3Int, Vector3>();
                for (int i = 0; i < v.Count; i++)
                {
                    var k = new Vector3Int(Mathf.RoundToInt(v[i].x * 10000), Mathf.RoundToInt(v[i].y * 10000), Mathf.RoundToInt(v[i].z * 10000));
                    if (!offs.TryGetValue(k, out var o))
                    {
                        o = new Vector3((float)rnd.NextDouble() - 0.5f, (float)rnd.NextDouble() - 0.5f, (float)rnd.NextDouble() - 0.5f) * jitter;
                        offs[k] = o;
                    }
                    v[i] += o;
                }
            }
            int n = tris.Count * (doubleSided ? 2 : 1);
            var fv = new Vector3[n];
            var ft = new int[n];
            for (int i = 0; i < tris.Count; i++) { fv[i] = v[tris[i]]; ft[i] = i; }
            if (doubleSided)
                for (int i = 0; i < tris.Count; i += 3)
                {
                    int b = tris.Count + i;
                    fv[b] = v[tris[i]]; fv[b + 1] = v[tris[i + 2]]; fv[b + 2] = v[tris[i + 1]];
                    ft[b] = b; ft[b + 1] = b + 1; ft[b + 2] = b + 2;
                }
            var m = new Mesh { name = key, vertices = fv, triangles = ft };
            m.RecalculateNormals();
            m.RecalculateBounds();
            meshCache[key] = m;
            return m;
        }

        // A surface of revolution around Y: one ring per (radius, height) pair, n sides. Covers cylinders, cones and spheres.
        static Mesh Lathe(string key, float[] radii, float[] ys, int n, bool caps, float jitter = 0, int seed = 1, bool doubleSided = false)
        {
            if (meshCache.TryGetValue(key, out var cachedMesh)) return cachedMesh;
            var v = new List<Vector3>(); var t = new List<int>();
            for (int i = 0; i < radii.Length; i++)
                for (int j = 0; j < n; j++)
                {
                    float a = j * Mathf.PI * 2 / n;
                    v.Add(new Vector3(Mathf.Cos(a) * radii[i], ys[i], Mathf.Sin(a) * radii[i]));
                }
            for (int i = 0; i < radii.Length - 1; i++)
                for (int j = 0; j < n; j++)
                {
                    int a = i * n + j, b = (i + 1) * n + j, c = (i + 1) * n + (j + 1) % n, d = i * n + (j + 1) % n;
                    t.AddRange(new[] { a, b, c, a, c, d });
                }
            if (caps)
            {
                int bot = v.Count; v.Add(new Vector3(0, ys[0], 0));
                int top = v.Count; v.Add(new Vector3(0, ys[ys.Length - 1], 0));
                int last = (radii.Length - 1) * n;
                for (int j = 0; j < n; j++)
                {
                    t.AddRange(new[] { bot, j, (j + 1) % n });
                    t.AddRange(new[] { top, last + (j + 1) % n, last + j });
                }
            }
            return Finish(key, v, t, jitter, seed, doubleSided);
        }

        // Cylinder like three.js: bottom radius rBot, top radius rTop, height h, centered on the origin.
        static Mesh CylMesh(float rTop, float rBot, float h, int n, int hSeg = 1, bool open = false, float jitter = 0, int seed = 1)
        {
            string key = $"cyl{rTop}-{rBot}-{h:F3}-{n}-{hSeg}-{open}-{jitter}-{seed}";
            if (meshCache.TryGetValue(key, out var cachedMesh)) return cachedMesh;
            var r = new float[hSeg + 1]; var y = new float[hSeg + 1];
            for (int i = 0; i <= hSeg; i++) { float f = (float)i / hSeg; r[i] = Mathf.Lerp(rBot, rTop, f); y[i] = -h / 2 + h * f; }
            return Lathe(key, r, y, n, !open, jitter, seed, open);
        }

        static Mesh SphereMesh(float rad, int w, int h, float jitter = 0, int seed = 1)
        {
            string key = $"sph{rad}-{w}-{h}-{jitter}-{seed}";
            if (meshCache.TryGetValue(key, out var cachedMesh)) return cachedMesh;
            var r = new float[h + 1]; var y = new float[h + 1];
            for (int i = 0; i <= h; i++) { float th = Mathf.PI * i / h; r[i] = rad * Mathf.Sin(th); y[i] = -rad * Mathf.Cos(th); }
            return Lathe(key, r, y, w, false, jitter, seed);
        }

        // Partial torus in the XY plane (like three.js TorusGeometry), used for ribs.
        static Mesh ArcMesh(float radius, float tube, float arc, int seg = 14, int sides = 5)
        {
            string key = $"arc{radius}-{tube}-{arc}";
            if (meshCache.TryGetValue(key, out var cachedMesh)) return cachedMesh;
            var v = new List<Vector3>(); var t = new List<int>();
            for (int i = 0; i <= seg; i++)
            {
                float u = arc * i / seg;
                var c = new Vector3(Mathf.Cos(u), Mathf.Sin(u), 0);
                for (int j = 0; j < sides; j++)
                {
                    float a = j * Mathf.PI * 2 / sides;
                    v.Add(c * (radius + tube * Mathf.Cos(a)) + Vector3.forward * tube * Mathf.Sin(a));
                }
            }
            for (int i = 0; i < seg; i++)
                for (int j = 0; j < sides; j++)
                {
                    int a = i * sides + j, b = (i + 1) * sides + j, c = (i + 1) * sides + (j + 1) % sides, d = i * sides + (j + 1) % sides;
                    t.AddRange(new[] { a, b, c, a, c, d });
                }
            return Finish(key, v, t, 0, 1, true);
        }

        static Transform MeshObj(Mesh mesh, Material mat, Transform parent, Vector3 pos, Vector3? scale = null, Quaternion? rot = null, string name = "mesh")
        {
            var go = new GameObject(name);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale ?? Vector3.one;
            go.transform.localRotation = rot ?? Quaternion.identity;
            return go.transform;
        }

        static Transform Ball(float r, Material m, Transform parent, Vector3 p, Vector3? scale = null, int ws = 10)
            => MeshObj(SphereMesh(r, ws, Mathf.RoundToInt(ws * 0.75f)), m, parent, p, scale, null, "ball");

        // A tapered limb segment from a (radius r1) to b (radius r2).
        static Transform Seg(Vector3 a, Vector3 b, float r1, float r2, Material m, Transform parent, int radial = 7)
            => MeshObj(CylMesh(r2, r1, Vector3.Distance(a, b), radial), m, parent, (a + b) / 2, null, Quaternion.FromToRotation(Vector3.up, (b - a).normalized), "seg");

        static Transform Rag(float rTop, float rBot, float h, Material m, Transform parent, Vector3 pos, int seed)
            => MeshObj(CylMesh(rTop, rBot, h, 7, 2, true, 0.06f, seed), m, parent, pos, null, null, "rag");

        // A sewn seam around a limb at `at`: a dark band with pale stitches crossing it along `axis`.
        static void Seam(Transform parent, Vector3 at, Vector3 axis, float r, int stitches = 5)
        {
            var rot = Quaternion.FromToRotation(Vector3.up, axis.normalized);
            MeshObj(CylMesh(r * 1.08f, r * 1.08f, 0.016f, 8), Lit(GameData.Hex("#2a1414")), parent, at, null, rot, "seam");
            var thread = Lit(GameData.Hex("#e6d6b4"), null, 0.3f);
            for (int i = 0; i < stitches; i++)
            {
                float a = i * Mathf.PI * 2 / stitches;
                Prim(PrimitiveType.Cube, thread, parent, at + rot * new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * r * 1.12f, new Vector3(0.012f, 0.075f, 0.012f), "stitch")
                    .transform.localRotation = rot;
            }
        }

        static Quaternion Rad(float x, float y, float z) => Quaternion.Euler(x * Mathf.Rad2Deg, y * Mathf.Rad2Deg, z * Mathf.Rad2Deg);

        // ---------- body parts (Ghoul style) ----------
        // Gaunt, hunched, rotten flesh with ribs, claws and glowing red eyes. Skin is tinted toward the part's
        // size color and rags are dyed in it, so size sets stay easy to spot.
        static readonly Color GhoulSkin = GameData.Hex("#6f7d66");
        static Material SkinMat(int size, float k = 0.2f) => Lit(Color.Lerp(GhoulSkin, GameData.SizeMeshColors[size], k));
        static Material RagMat(int size) { var c = GameData.SizeMeshColors[size] * 0.75f; c.a = 1; return Lit(c, null, 0); }
        // Better parts (Uncommon and up) get a glossy, faintly glowing skin tinted toward their rarity color.
        static Material ShinyMat(Color skin, int rarity)
        {
            var rc = GameData.Hex(GameData.RarityHex[Mathf.Clamp(rarity, 1, 4)]);
            return Lit(Color.Lerp(skin, rc, 0.12f + 0.03f * rarity), rc * (0.06f + 0.05f * rarity), 0.72f + 0.05f * rarity, 0.35f);
        }

        // Builds one part at unit scale, centered at the origin in its "worn" orientation (front faces +Z).
        public static Transform PartMesh(Slot slot, int seed = 0, Element element = Element.None, bool ghost = false, int size = 0, int rarity = 0)
        {
            var type = GameData.BaseType(slot);
            int sz = size > 0 ? size : 3;
            Material G(Material m) => ghost ? GhostMat : m;
            Material Skin(float k) => ghost ? GhostMat : rarity > 0 ? ShinyMat(Color.Lerp(GhoulSkin, GameData.SizeMeshColors[sz], k), rarity) : SkinMat(sz, k);
            var skin = Skin(0.2f); var headSkin = Skin(0.35f); var cloth = RagMat(sz);
            var bone = G(Lit(GameData.Hex("#d8d0b0"), null, 0.4f));
            var wound = G(Lit(GameData.Hex("#5a1414"), GameData.Hex("#200000"), 0.6f));
            var dark = G(Lit(GameData.Hex("#0a0806")));
            var g = Group(type.ToString());
            switch (type)
            {
                case Slot.Torso:
                    MeshObj(CylMesh(0.24f, 0.17f, 0.75f, 10, 4, false, 0.03f, 21), skin, g, Vector3.zero, new Vector3(1.05f, 1, 0.7f));
                    if (!ghost)
                    {
                        for (int i = 0; i < 4; i++)
                            MeshObj(ArcMesh(0.2f, 0.014f, Mathf.PI * 0.9f), bone, g, new Vector3(0.02f, 0.17f - i * 0.09f, 0.06f), new Vector3(1.1f, 0.72f, 1), Rad(Mathf.PI / 2, 0, Mathf.PI * 0.55f), "rib");
                        for (int i = 0; i < 5; i++) Ball(0.035f, bone, g, new Vector3(0, 0.3f - i * 0.13f, -0.14f), new Vector3(1, 0.7f, 1), 6);
                        Ball(0.09f, wound, g, new Vector3(0.07f, 0, 0.12f), new Vector3(1.1f, 1.6f, 0.5f), 8);
                        Rag(0.22f, 0.3f, 0.4f, cloth, g, new Vector3(0, -0.35f, 0), 9);
                    }
                    break;
                case Slot.Head:
                    MeshObj(SphereMesh(0.22f, 10, 8, 0.035f, 31), headSkin, g, Vector3.zero, new Vector3(0.95f, 1.15f, 1));
                    if (!ghost)
                    {
                        Ball(0.05f, headSkin, g, new Vector3(0, 0.09f, 0.15f), new Vector3(2.4f, 0.5f, 0.6f), 8);
                        for (int i = 0; i < 5; i++)
                            Prim(PrimitiveType.Cube, Lit(GameData.Hex("#202018")), g, new Vector3(-0.1f + i * 0.05f, 0.17f, -0.08f), new Vector3(0.012f, 0.22f, 0.012f), "hair")
                                .transform.localRotation = Rad(-0.6f, 0, (i - 2) * 0.25f);
                        MeshObj(CylMesh(0.215f, 0.215f, 0.06f, 10, 1, true, 0.02f, 33), cloth, g, new Vector3(0, 0.1f, -0.01f), new Vector3(1, 1, 1.05f), Rad(-0.35f, 0, 0), "band");
                        Seam(g, new Vector3(0, -0.2f, 0), Vector3.up, 0.11f, 6); // sewn on at the neck
                    }
                    break;
                case Slot.Ears:
                    Ball(0.06f, headSkin, g, new Vector3(-0.22f, 0, 0), new Vector3(0.4f, 1.4f, 0.9f), 8);
                    Ball(0.055f, Skin(0.5f), g, new Vector3(0.21f, 0, 0), new Vector3(0.4f, 1, 0.8f), 6);
                    if (!ghost) Ball(0.03f, wound, g, new Vector3(0.225f, 0.02f, 0), new Vector3(0.5f, 1, 1), 6);
                    break;
                case Slot.Eyes:
                    foreach (int sx in new[] { -1, 1 })
                    {
                        Ball(0.055f, dark, g, new Vector3(sx * 0.08f, 0, 0), new Vector3(1.1f, 0.9f, 0.6f));
                        Ball(0.022f, ghost ? GhostMat : Unlit(GameData.Hex("#ff3a1a")), g, new Vector3(sx * 0.08f, 0, 0.03f));
                        // A ring of skin in the size color around the sockets, so loose eyes show their size.
                        if (!ghost) Ball(0.07f, headSkin, g, new Vector3(sx * 0.08f, 0, -0.025f), new Vector3(1.1f, 0.95f, 0.4f));
                    }
                    break;
                case Slot.Mouth:
                {
                    Prim(PrimitiveType.Cube, dark, g, Vector3.zero, new Vector3(0.15f, 0.06f, 0.05f), "gap");
                    var jaw = Group("jaw", g); jaw.localPosition = new Vector3(0, -0.03f, -0.1f); jaw.localRotation = Rad(0.35f, 0, 0);
                    Prim(PrimitiveType.Cube, headSkin, jaw, new Vector3(0, -0.03f, 0.06f), new Vector3(0.17f, 0.05f, 0.17f), "jaw");
                    if (!ghost)
                        for (int i = -3; i <= 3; i++)
                        {
                            MeshObj(Lathe("toothUp", new[] { 0f, 0.012f }, new[] { -0.025f, 0.025f }, 4, true), bone, g, new Vector3(i * 0.02f, 0.025f, 0.012f), null, null, "tooth");
                            MeshObj(Lathe("toothLow", new[] { 0.01f, 0f }, new[] { -0.02f, 0.02f }, 4, true), bone, jaw, new Vector3(i * 0.021f, 0, 0.135f), null, null, "tooth");
                        }
                    break;
                }
                case Slot.ArmL:
                case Slot.ArmR:
                {
                    // Long arm hanging from the shoulder (y = +0.45) down to clawed fingers.
                    int sx = type == Slot.ArmL ? -1 : 1;
                    Vector3 sh = new Vector3(0, 0.45f, 0), el = new Vector3(sx * 0.1f, 0.02f, 0.05f), wr = new Vector3(sx * 0.08f, -0.4f, 0.2f + sx * 0.08f);
                    Seg(sh, el, 0.06f, 0.045f, skin, g); Ball(0.055f, bone, g, el, null, 8); Seg(el, wr, 0.045f, 0.035f, skin, g);
                    if (!ghost)
                    {
                        Rag(0.075f, 0.09f, 0.2f, cloth, g, new Vector3(0, 0.37f, 0), sx + 50);
                        // sewn on at the shoulder and again below the elbow
                        Seam(g, sh, el - sh, 0.06f);
                        Seam(g, Vector3.Lerp(el, wr, 0.18f), wr - el, 0.045f);
                    }
                    bool hasEl = element != Element.None;
                    var nail = hasEl ? G(Lit(GameData.Elements[element].Color, GameData.Elements[element].Color)) : G(Lit(GameData.Hex("#1e1a14")));
                    for (float f = -1.5f; f <= 1.5f; f++)
                    {
                        var tip = wr + new Vector3(f * 0.03f, -0.16f, 0.04f);
                        Seg(wr, tip, 0.014f, 0.012f, skin, g, 5);
                        MeshObj(Lathe("claw", new[] { 0f, 0.012f }, new[] { -0.03f, 0.03f }, 4, true), nail, g, tip + new Vector3(0, -0.025f, 0), null, null, "claw");
                    }
                    if (hasEl) Ball(0.05f, nail, g, wr, new Vector3(1, 0.8f, 1), 8);
                    break;
                }
                case Slot.LegL:
                case Slot.LegR:
                {
                    int sx = type == Slot.LegL ? -1 : 1;
                    Vector3 hip = new Vector3(0, 0.45f, 0), kn = new Vector3(sx * 0.05f, -0.02f, 0.12f), an = new Vector3(sx * 0.02f, -0.42f, sx < 0 ? -0.06f : 0.04f);
                    Seg(hip, kn, 0.08f, 0.06f, skin, g); Ball(0.06f, bone, g, kn, null, 8); Seg(kn, an, 0.06f, 0.04f, skin, g);
                    if (!ghost)
                    {
                        Rag(0.1f, 0.13f, 0.32f, cloth, g, new Vector3(0, 0.3f, 0), sx * 3 + 70);
                        // sewn on at the hip and again below the knee
                        Seam(g, hip, kn - hip, 0.08f, 6);
                        Seam(g, Vector3.Lerp(kn, an, 0.18f), an - kn, 0.06f);
                    }
                    Prim(PrimitiveType.Cube, skin, g, an + new Vector3(0, -0.04f, 0.06f), new Vector3(0.1f, 0.05f, 0.22f), "foot");
                    break;
                }
                case Slot.Brain:
                    MeshObj(SphereMesh(0.15f, 9, 7, 0.035f, 41), G(Lit(GameData.Hex("#c7748c"), GameData.Hex("#401020"), 0.65f)), g, Vector3.zero, new Vector3(1, 0.65f, 1.2f), null, "brain");
                    break;
            }
            return g;
        }

        // Where each part sits on a body (unit scale), indexed by Slot. Front faces +Z.
        // Legs hang off the hips, the torso and arms off a hunched spine (relative to the hips at y = 0.95),
        // and head bits off a neck that tilts the face back up (relative to the neck on the spine).
        enum Anchor { Hips, Spine, Neck }
        static readonly (Anchor at, Vector3 pos)[] Layout =
        {
            (Anchor.Neck, new Vector3(0, 0.22f, 0.04f)),     // head
            (Anchor.Neck, new Vector3(0, 0.24f, 0.02f)),     // ears
            (Anchor.Neck, new Vector3(0, 0.25f, 0.22f)),     // eyes
            (Anchor.Neck, new Vector3(0, 0.11f, 0.2f)),      // mouth
            (Anchor.Spine, new Vector3(0, 0.38f, 0)),        // torso
            (Anchor.Spine, new Vector3(-0.33f, 0.25f, 0.02f)), // armL
            (Anchor.Spine, new Vector3(0.33f, 0.25f, 0.02f)),  // armR
            (Anchor.Hips, new Vector3(-0.15f, 0.5f, 0)),     // legL
            (Anchor.Hips, new Vector3(0.15f, 0.5f, 0)),      // legR
            (Anchor.Neck, new Vector3(0.03f, 0.45f, 0)),     // brain
            (Anchor.Spine, new Vector3(-0.45f, 0.15f, 0.12f)), // armL2
            (Anchor.Spine, new Vector3(0.45f, 0.15f, 0.12f)),  // armR2
            (Anchor.Hips, new Vector3(-0.3f, 0.5f, 0.12f)),  // legL2
            (Anchor.Hips, new Vector3(0.3f, 0.5f, 0.12f)),   // legR2
        };
        const float Hunch = 0.3f, NeckTilt = -0.35f;

        public struct BodyPart { public int size; public Element element; public int rarity; }

        // parts: size per slot (0 = empty). ghostSize: draw empty body slots as see-through at this size.
        public static Transform BodyMesh(BodyPart[] parts, int ghostSize = 0, int seed = 0, float wide = 1)
        {
            var g = Group("Body");
            var spine = Group("spine", g); spine.localPosition = new Vector3(0, 0.95f, 0); spine.localRotation = Rad(Hunch, 0, 0);
            var neck = Group("neck", spine); neck.localPosition = new Vector3(0, 0.78f, 0.02f); neck.localRotation = Rad(NeckTilt, 0, 0);
            int headSize = parts[(int)Slot.Head].size > 0 ? parts[(int)Slot.Head].size : ghostSize > 0 ? ghostSize : 3;
            float headK = SizeScale(headSize) / SizeScale(3);
            for (int i = 0; i < GameData.SlotCount; i++)
            {
                var slot = (Slot)i;
                var p = parts[i];
                bool has = p.size > 0;
                if (!has && (ghostSize == 0 || slot == Slot.Brain || GameData.IsExtra(slot))) continue;
                int size = has ? p.size : ghostSize;
                var m = PartMesh(slot, seed + slot.ToString().Length, has ? p.element : Element.None, !has, size, has ? p.rarity : 0);
                var (at, pos) = Layout[i];
                // Face bits follow the head's size so they stay on its surface.
                if (at == Anchor.Neck && slot != Slot.Head) pos = new Vector3(pos.x * headK, 0.22f + (pos.y - 0.22f) * headK, pos.z * headK);
                m.SetParent(at == Anchor.Hips ? g : at == Anchor.Spine ? spine : neck, false);
                var sc = Vector3.one * SizeScale(size);
                m.localPosition = new Vector3(pos.x * wide, pos.y, pos.z);
                if (slot == Slot.Torso) sc.x *= wide;
                if (GameData.IsExtra(slot)) sc *= 0.9f;
                m.localScale = sc;
            }
            return g;
        }

        public static BodyPart[] FromBench(Bench b)
        {
            var a = new BodyPart[GameData.SlotCount];
            for (int i = 0; i < a.Length; i++) a[i] = new BodyPart { size = b.parts[i].size, element = b.parts[i].element, rarity = b.parts[i].rarity };
            return a;
        }

        public static BodyPart[] FromZombie(Zombie z)
        {
            var a = new BodyPart[GameData.SlotCount];
            for (int i = 0; i < a.Length; i++) if ((Slot)i != Slot.Brain) a[i] = new BodyPart { size = z.parts[i].size, element = z.parts[i].element, rarity = z.parts[i].rarity };
            return a;
        }

        // ---------- rat ----------
        public class Rat : MonoBehaviour { public Transform tail; }

        // A rat with big eyes and a wiggly tail. Faces +Z.
        public static Rat RatMesh()
        {
            var g = new GameObject("Rat").transform;
            var fur = Lit(GameData.Hex("#6d6470"));
            var pink = Lit(GameData.Hex("#f0a0b0"));
            Prim(PrimitiveType.Sphere, fur, g, new Vector3(0, 0.17f, 0), new Vector3(0.35f, 0.31f, 0.57f), "body");
            Prim(PrimitiveType.Sphere, fur, g, new Vector3(0, 0.22f, 0.3f), Vector3.one * 0.3f, "head");
            Prim(PrimitiveType.Sphere, pink, g, new Vector3(0, 0.2f, 0.45f), Vector3.one * 0.07f, "nose");
            var eyeW = Lit(Color.white, null, 0.7f);
            var eyeB = Unlit(new Color(0.02f, 0.02f, 0.02f));
            foreach (int sx in new[] { -1, 1 })
            {
                Prim(PrimitiveType.Sphere, eyeW, g, new Vector3(0.07f * sx, 0.28f, 0.4f), Vector3.one * 0.15f, "eye");
                Prim(PrimitiveType.Sphere, eyeB, g, new Vector3(0.075f * sx, 0.29f, 0.46f), Vector3.one * 0.09f, "pupil");
                Prim(PrimitiveType.Sphere, Unlit(Color.white), g, new Vector3(0.085f * sx, 0.31f, 0.5f), Vector3.one * 0.03f, "shine");
                Prim(PrimitiveType.Sphere, pink, g, new Vector3(0.12f * sx, 0.38f, 0.25f), new Vector3(0.16f, 0.16f, 0.05f), "ear");
            }
            var tail = Group("tail", g); tail.localPosition = new Vector3(0, 0.14f, -0.27f);
            var parent = tail;
            for (int i = 0; i < 4; i++)
            {
                var seg = Group("seg" + i, parent);
                seg.localPosition = new Vector3(0, 0, i == 0 ? 0 : -0.14f);
                var c = Prim(PrimitiveType.Cylinder, pink, seg, new Vector3(0, 0, -0.07f), Cyl(0.022f - i * 0.003f, 0.15f));
                c.transform.localRotation = Quaternion.Euler(90, 0, 0);
                parent = seg;
            }
            var rat = g.gameObject.AddComponent<Rat>();
            rat.tail = tail;
            return rat;
        }

        // ---------- labels ----------
        static Font font;
        public static Font Font
        {
            get
            {
                if (font) return font;
                // Unity 2022.2+ ships LegacyRuntime.ttf; older versions ship Arial.ttf.
                var v = Application.unityVersion;
                bool old = v.StartsWith("20") && string.CompareOrdinal(v, "2022.2") < 0;
                foreach (var name in old ? new[] { "Arial.ttf", "LegacyRuntime.ttf" } : new[] { "LegacyRuntime.ttf", "Arial.ttf" })
                {
                    if (font) break;
                    try { font = Resources.GetBuiltinResource<Font>(name); } catch { }
                }
                if (!font) font = Font.CreateDynamicFontFromOSFont("Arial", 32);
                return font;
            }
        }

        // Global size knob for every in-world text label (3D labels and hunt numbers).
        public static float TextScale = 1f;

        // A camera-facing text label with a dark backing plate (like the canvas sprites on the web).
        public static TextMesh Label(string text, Color color, float scale = 1, Transform parent = null, bool billboard = true)
        {
            var go = new GameObject("Label");
            if (parent) go.transform.SetParent(parent, false);
            var tm = go.AddComponent<TextMesh>();
            tm.font = Font;
            tm.fontSize = 64;
            // TextMesh height is roughly fontSize * characterSize / 10 world units.
            tm.characterSize = 0.045f * scale * TextScale;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.fontStyle = FontStyle.Bold;
            tm.color = color;
            tm.text = text;
            var mr = go.GetComponent<MeshRenderer>();
            if (!mr) mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = Font.material;
            mr.sortingOrder = 50;
            if (billboard) go.AddComponent<Billboard>();
            return tm;
        }

        public static TextMesh SizeLabel(int size, Transform parent) => Label(size.ToString(), GameData.SizeColors[size], 0.6f, parent);

        // ---------- 2D sprites for the hunt ----------
        static Sprite circle, ring, square, triangle, soft;
        // Alpha mask that fades from the middle out: contact shadows, ambient occlusion blobs and particles.
        public static Sprite Soft => soft ? soft : soft = MakeSprite(64, (x, y, r) => { float d = Mathf.Clamp01(1 - Mathf.Sqrt(x * x + y * y) / r); return d * d; });
        public static Sprite Circle => circle ? circle : circle = MakeSprite(64, (x, y, r) => Mathf.Clamp01(r - Mathf.Sqrt(x * x + y * y)));
        public static Sprite Ring => ring ? ring : ring = MakeSprite(128, (x, y, r) => { float d = Mathf.Sqrt(x * x + y * y); return Mathf.Clamp01(1.5f - Mathf.Abs(d - (r - 2))); });
        public static Sprite Square => square ? square : square = MakeSprite(4, (x, y, r) => 1);
        public static Sprite Triangle => triangle ? triangle : triangle = MakeSprite(64, (x, y, r) => Mathf.Abs(x) <= (r - y) / 2 ? 1 : 0);

        // f(x, y, radius) returns alpha, with (x, y) relative to the texture center in pixels.
        static Sprite MakeSprite(int size, System.Func<float, float, float, float> f)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            float r = size / 2f;
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float fx = x + 0.5f - r, fy = y + 0.5f - r; // +y is up
                    byte a = (byte)(Mathf.Clamp01(f(fx, fy, r)) * 255);
                    px[y * size + x] = new Color32(255, 255, 255, a);
                }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        }

        public static Texture2D Solid(Color c)
        {
            var t = new Texture2D(1, 1);
            t.SetPixel(0, 0, c);
            t.Apply();
            return t;
        }
    }

    // Keeps a label turned toward the active camera.
    public class Billboard : MonoBehaviour
    {
        void LateUpdate()
        {
            var cam = Camera.main;
            if (cam) transform.rotation = cam.transform.rotation;
        }
    }
}
