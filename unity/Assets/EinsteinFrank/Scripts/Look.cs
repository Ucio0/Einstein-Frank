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

        static readonly Color[] Flesh = { GameData.Hex("#8fa37a"), GameData.Hex("#9aa886"), GameData.Hex("#7f9a6e"), GameData.Hex("#a3a07f"), GameData.Hex("#889c8a") };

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

        // ---------- body parts ----------
        // Builds one part centered at the origin in its "worn" orientation (front faces +Z).
        public static Transform PartMesh(Slot slot, int seed = 0, Element element = Element.None, bool ghost = false, int size = 0)
        {
            var type = GameData.BaseType(slot);
            Material M(Color c, Color? em = null) => ghost ? GhostMat : Lit(c, em);
            var flesh = M(size > 0 ? GameData.SizeMeshColors[size] : Flesh[Mathf.Abs(seed) % Flesh.Length]);
            var g = Group(type.ToString());
            switch (type)
            {
                case Slot.Torso:
                    Prim(PrimitiveType.Cube, flesh, g, Vector3.zero, new Vector3(0.6f, 0.8f, 0.35f));
                    if (!ghost) Prim(PrimitiveType.Cube, Lit(GameData.Hex("#222222")), g, new Vector3(0, 0.1f, 0.18f), new Vector3(0.62f, 0.02f, 0.02f), "stitch");
                    break;
                case Slot.Head:
                    Prim(PrimitiveType.Sphere, flesh, g, Vector3.zero, Vector3.one * 0.5f);
                    break;
                case Slot.Ears:
                    Prim(PrimitiveType.Sphere, flesh, g, new Vector3(-0.26f, 0, 0), new Vector3(0.096f, 0.192f, 0.16f));
                    Prim(PrimitiveType.Sphere, flesh, g, new Vector3(0.26f, 0, 0), new Vector3(0.096f, 0.192f, 0.16f));
                    break;
                case Slot.Eyes:
                {
                    var white = M(GameData.Hex("#f2f0e0")); var black = M(GameData.Hex("#111111"));
                    Prim(PrimitiveType.Sphere, white, g, new Vector3(-0.09f, 0, 0), Vector3.one * 0.12f);
                    Prim(PrimitiveType.Sphere, white, g, new Vector3(0.09f, 0, 0), Vector3.one * 0.12f);
                    Prim(PrimitiveType.Sphere, black, g, new Vector3(-0.09f, 0, 0.05f), Vector3.one * 0.06f);
                    Prim(PrimitiveType.Sphere, black, g, new Vector3(0.1f, 0.01f, 0.05f), Vector3.one * 0.06f);
                    break;
                }
                case Slot.Mouth:
                    Prim(PrimitiveType.Cube, M(GameData.Hex("#6b1f1f")), g, Vector3.zero, new Vector3(0.2f, 0.06f, 0.06f));
                    if (!ghost) for (int i = -2; i <= 2; i++) Prim(PrimitiveType.Cube, Lit(GameData.Hex("#e8e0b0")), g, new Vector3(i * 0.04f, 0.03f, 0.03f), new Vector3(0.03f, 0.04f, 0.02f), "tooth");
                    break;
                case Slot.ArmL:
                case Slot.ArmR:
                {
                    var hand = element != Element.None ? M(GameData.Elements[element].Color, GameData.Elements[element].Color) : flesh;
                    Prim(PrimitiveType.Cylinder, flesh, g, Vector3.zero, Cyl(0.08f, 0.75f));
                    Prim(PrimitiveType.Sphere, hand, g, new Vector3(0, -0.42f, 0), Vector3.one * 0.18f);
                    break;
                }
                case Slot.LegL:
                case Slot.LegR:
                    Prim(PrimitiveType.Cylinder, flesh, g, Vector3.zero, Cyl(0.11f, 0.85f));
                    Prim(PrimitiveType.Cube, M(GameData.Hex("#2a2420")), g, new Vector3(0, -0.44f, 0.05f), new Vector3(0.16f, 0.08f, 0.26f));
                    break;
                case Slot.Brain:
                    Prim(PrimitiveType.Sphere, M(GameData.Hex("#f2a0b8"), GameData.Hex("#401020")), g, Vector3.zero, new Vector3(0.4f, 0.34f, 0.44f));
                    break;
            }
            return g;
        }

        // Where each part sits on a body (unit scale), indexed by Slot. Front faces +Z.
        static readonly Vector3[] Layout =
        {
            new Vector3(0, 1.95f, 0),        // head
            new Vector3(0, 1.97f, 0),        // ears
            new Vector3(0, 2.0f, 0.22f),     // eyes
            new Vector3(0, 1.86f, 0.22f),    // mouth
            new Vector3(0, 1.3f, 0),         // torso
            new Vector3(-0.42f, 1.32f, 0),   // armL
            new Vector3(0.42f, 1.32f, 0),    // armR
            new Vector3(-0.17f, 0.45f, 0),   // legL
            new Vector3(0.17f, 0.45f, 0),    // legR
            new Vector3(0, 2.22f, 0),        // brain
            new Vector3(-0.62f, 1.25f, 0.12f), // armL2
            new Vector3(0.62f, 1.25f, 0.12f),  // armR2
            new Vector3(-0.32f, 0.45f, 0.14f), // legL2
            new Vector3(0.32f, 0.45f, 0.14f),  // legR2
        };

        public struct BodyPart { public int size; public Element element; }

        // parts: size per slot (0 = empty). ghostSize: draw empty body slots as see-through at this size.
        public static Transform BodyMesh(BodyPart[] parts, int ghostSize = 0, int seed = 0, float wide = 1)
        {
            var g = Group("Body");
            for (int i = 0; i < GameData.SlotCount; i++)
            {
                var slot = (Slot)i;
                var p = parts[i];
                bool has = p.size > 0;
                if (!has && (ghostSize == 0 || slot == Slot.Brain || GameData.IsExtra(slot))) continue;
                int size = has ? p.size : ghostSize;
                var m = PartMesh(slot, seed + slot.ToString().Length, has ? p.element : Element.None, !has, has ? p.size : 0);
                m.SetParent(g, false);
                float s = SizeScale(size);
                var sc = Vector3.one * s;
                var pos = Layout[i];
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
            for (int i = 0; i < a.Length; i++) a[i] = new BodyPart { size = b.parts[i].size, element = b.parts[i].element };
            return a;
        }

        public static BodyPart[] FromZombie(Zombie z)
        {
            var a = new BodyPart[GameData.SlotCount];
            for (int i = 0; i < a.Length; i++) if ((Slot)i != Slot.Brain) a[i] = new BodyPart { size = z.parts[i].size, element = z.parts[i].element };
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
        static Sprite circle, ring, square, triangle;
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
