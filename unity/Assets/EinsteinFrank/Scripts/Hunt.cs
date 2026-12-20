// Night phase: zombies raid a human settlement.
// Ported from src/hunt.js. The simulation keeps the web version's flat 960x540 field units
// (y grows downward); the view lays that field on the ground of a lit 3D night scene like the graveyard's.
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace EinsteinFrank
{
    public class HuntResult
    {
        public double gold; public int kills, escaped, parts, survivors, ratParts; public double ratGold;
        public List<string> lost = new List<string>(), refused = new List<string>(), deserted = new List<string>(), levelUps = new List<string>(), brokeFormation = new List<string>();
        public List<PartUpgrade> partUpgrades = new List<PartUpgrade>();
        public string area, formation;
    }

    // A veteran's body part that got one rarity step better during the hunt.
    public class PartUpgrade { public Zombie zombie; public Slot slot; }

    public class Hunt : MonoBehaviour
    {
        public const float W = 960, H = 540;
        const float PxToWorld = 0.04f; // world units per field unit

        public GameManager hooks;
        public Camera cam;
        public bool Running;
        public AreaInfo Area;
        public float TimeLeft;
        public HuntResult Result;
        public readonly Dictionary<string, float> Cooldowns = new Dictionary<string, float>();
        public string Armed; // ability waiting for a click
        public float Speed = 1;
        public Vector2 Mouse = new Vector2(W / 2, H / 2);

        float frenzy, strategy;
        int alert;
        string formation;
        Unit wedgeTarget;
        readonly List<Unit> zombies = new List<Unit>(), humans = new List<Unit>();
        readonly List<Shot> shots = new List<Shot>();
        readonly List<Fx> fx = new List<Fx>();
        readonly List<FloatText> texts = new List<FloatText>();
        Transform root, field;
        Camera backdrop;
        SpriteRenderer armedRing;
        Material groundMat;
        ParticleSystem burst;
        (float start, float end, float shadow)? savedFog;

        class Status
        {
            public float stun;
            public float slowT, slowF = 1;
            public float burnT, burnDps;
            public float poisonT, poisonDps;
        }

        class Unit
        {
            public char team; public Zombie zref; public string kind, name;
            public float x, y, hp, maxHp, atk, range, speed, crit, dodge, defense, gold, cd, healCd = 3, wide = 1, tall = 1, r;
            public bool ranged, taunt, heals, flees, stubborn, dead, aggro, escaped;
            public bool inForm, engaged; public int group; // formation membership, pincer half, line has reached the humans
            public float lifesteal, thorns, goldMult = 1, critMult = 2;
            public List<ElementHit> elements = new List<ElementHit>();
            public List<string> passives = new List<string>();
            public Color color;
            public int kills;
            public Vector2? wander;
            public Status status = new Status();
            // view
            public Transform view; public SpriteRenderer body, ring, hpFg; public Transform hpRoot; public TextMesh star;
            public Transform fig, over; public float height, yaw, walk, lastX, lastY, atkT, deadT; // 3D figure, overhead bars, animation
            public readonly List<Limb> limbs = new List<Limb>();
        }

        // An arm or leg that swings around its shoulder or hip.
        class Limb { public Transform t; public Vector3 basePos, pivot; public bool arm; public int side; }

        class Shot { public float x, y, speed; public Unit target, src; public Transform view; }
        class Fx { public float x, y, r, life, max; public Color color; public bool miasma; public SpriteRenderer view; }
        class FloatText { public float x, y, life; public TextMesh tm; }

        static float Dist(Unit a, Unit b) => Mathf.Sqrt((a.x - b.x) * (a.x - b.x) + (a.y - b.y) * (a.y - b.y));

        public static int AbilityLevel(string id) => Game.Lvl("ab_" + id);
        public static float AbilityCooldown(string id) => GameData.Ability(id).Cd * (id == "burst" ? 1 : Mathf.Pow(0.9f, Mathf.Max(0, AbilityLevel(id) - 1)));

        // ---------- view helpers ----------
        public void Build()
        {
            root = Look.Group("Hunt", transform);
            root.position = new Vector3(1000, 0, 0);
            // Tagged so camera-facing labels (Billboard) turn toward it while the graveyard camera is off.
            var camGo = new GameObject("Hunt Camera") { tag = "MainCamera" };
            camGo.transform.SetParent(root, false);
            camGo.transform.localPosition = new Vector3(0, 28, -20);
            camGo.transform.LookAt(root.position + new Vector3(0, 0, -0.5f));
            cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 44; cam.nearClipPlane = 0.5f; cam.farClipPlane = 150;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = GameData.Hex("#0b1020");
            cam.enabled = false;
            cam.depth = 0;
            // Clears the whole screen behind the letterboxed field.
            backdrop = new GameObject("Hunt Backdrop Camera").AddComponent<Camera>();
            backdrop.transform.SetParent(root, false);
            backdrop.clearFlags = CameraClearFlags.SolidColor; backdrop.backgroundColor = GameData.Hex("#05070d");
            backdrop.cullingMask = 0; backdrop.depth = -10; backdrop.enabled = false;
            // The graveyard's moonlight, with soft shadows. Ambient light and fog come from the graveyard's RenderSettings.
            var moon = new GameObject("Hunt moon").AddComponent<Light>();
            moon.transform.SetParent(root, false);
            moon.type = LightType.Directional; moon.color = GameData.Hex("#aabbee"); moon.intensity = 0.85f;
            moon.shadows = LightShadows.Soft; moon.shadowStrength = 0.75f;
            moon.transform.rotation = Quaternion.LookRotation(-new Vector3(-10, 20, -5));
            groundMat = HuntArt.TexMat("ground", () => HuntArt.Ground, Color.white);
            groundMat.mainTextureScale = new Vector2(6, 4);
            if (groundMat.HasProperty("_BaseMap")) groundMat.SetTextureScale("_BaseMap", new Vector2(6, 4));
            Look.Prim(PrimitiveType.Plane, groundMat, root, new Vector3(0, 0, 8), new Vector3(12, 1, 8), "Ground");
            // ground mist and drifting embers, plus a system that sprays blood on hits
            HuntArt.Drift(root, "Mist", new Color(0.6f, 0.66f, 0.8f, 0.07f), new ParticleSystem.MinMaxCurve(5, 10), 14, 0.35f, 5, new Vector3(60, 1, 40), 0.6f);
            HuntArt.Drift(root, "Embers", new Color(1, 0.75f, 0.4f, 0.8f), new ParticleSystem.MinMaxCurve(0.08f, 0.16f), 5, 0.4f, 6, new Vector3(40, 3, 24), 1.5f);
            burst = HuntArt.Particles(root, "Blood", Color.red, new ParticleSystem.MinMaxCurve(0.1f, 0.22f), 0.7f, 3, 600);
            var bm = burst.main; bm.gravityModifier = 1.2f; bm.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 4);
            var be = burst.emission; be.rateOverTime = 0;
            var bs = burst.shape; bs.shapeType = ParticleSystemShapeType.Sphere; bs.radius = 0.15f;
            burst.Play();
            armedRing = Flat(Look.Ring, Color.white, root, 30);
            armedRing.enabled = false;
            field = Look.Group("Field", root);
        }

        // Field position (y down) to a point on the ground, h world units up.
        static Vector3 P(float x, float y, float h = 0) => new Vector3((x - W / 2) * PxToWorld, h, (H / 2 - y) * PxToWorld);

        // A sprite lying flat on the ground, facing up.
        static SpriteRenderer Flat(Sprite s, Color c, Transform parent, int order)
        {
            var sr = Sprite(s, c, parent, order);
            sr.transform.localPosition = new Vector3(0, 0.03f, 0);
            sr.transform.localRotation = Quaternion.Euler(90, 0, 0);
            return sr;
        }

        static Vector3 W2(float x, float y, float z = 0) => new Vector3(x * PxToWorld, -y * PxToWorld, z);

        static SpriteRenderer Sprite(Sprite s, Color c, Transform parent, int order)
        {
            var go = new GameObject("sprite");
            go.transform.SetParent(parent, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = s; sr.color = c; sr.sortingOrder = order;
            return sr;
        }

        // Size a unit-diameter sprite to a radius in field pixels.
        static void SetRadius(Transform t, float rx, float ry) => t.localScale = new Vector3(rx * 2 * PxToWorld, ry * 2 * PxToWorld, 1);

        static TextMesh Text(string s, Color c, float px, Transform parent, int order, bool billboard = false)
        {
            var tm = Look.Label(s, c, 1, parent, billboard);
            tm.characterSize = px * PxToWorld * 10f / tm.fontSize * Look.TextScale;
            tm.GetComponent<MeshRenderer>().sortingOrder = order;
            return tm;
        }

        public void ShowField(bool on)
        {
            cam.enabled = on;
            backdrop.enabled = on;
            // The battlefield is seen from farther away than the graveyard, so push the fog back while it shows.
            if (on && savedFog == null)
            {
                savedFog = (RenderSettings.fogStartDistance, RenderSettings.fogEndDistance, QualitySettings.shadowDistance);
                RenderSettings.fogStartDistance = 34; RenderSettings.fogEndDistance = 95; QualitySettings.shadowDistance = 90;
            }
            else if (!on && savedFog.HasValue)
            {
                var v = savedFog.Value;
                RenderSettings.fogStartDistance = v.start; RenderSettings.fogEndDistance = v.end; QualitySettings.shadowDistance = v.shadow;
                savedFog = null;
            }
            root.gameObject.SetActive(on);
        }

        // ---------- lifecycle ----------
        public void Begin(AreaInfo area, List<Zombie> roster)
        {
            Look.Clear(field);
            Area = area;
            TimeLeft = GameData.HuntSeconds;
            fx.Clear(); shots.Clear(); texts.Clear();
            formation = GameData.Formation(Game.State.formation).Id;
            Result = new HuntResult { area = area.Name, formation = formation };
            wedgeTarget = null;
            foreach (var a in GameData.Abilities) Cooldowns[a.Id] = 0;
            frenzy = 0; Armed = null;
            var tint = area.Ground * 3.2f; tint.a = 1;
            groundMat.color = tint;
            if (groundMat.HasProperty("_BaseColor")) groundMat.SetColor("_BaseColor", tint);
            alert = Game.State.alert.Get(area.Id);
            float hScale = 1 + 0.2f * alert;

            // Deploy zombies (some may refuse, some may desert for good)
            var deployed = new List<Zombie>();
            foreach (var z in roster)
            {
                if (R.Chance(ZombieLogic.DesertChance(z))) { Result.deserted.Add(ZombieLogic.DisplayName(z)); z.deserted = true; continue; }
                if (R.Chance(ZombieLogic.RefuseChance(z))) { Result.refused.Add(ZombieLogic.DisplayName(z)); continue; }
                deployed.Add(z);
            }
            Game.State.zombies.RemoveAll(z => z.deserted);
            int strategists = deployed.Count(z => ZombieLogic.Intelligence(z) >= 15);
            strategy = Mathf.Min(0.4f, strategists * 0.04f);

            zombies.Clear();
            // Who keeps formation: brainy zombies may decide they know better.
            var members = new List<Zombie>();
            foreach (var z in deployed)
            {
                if (formation == "swarm") continue;
                if (R.Chance(ZombieLogic.FormationRefuseChance(z))) Result.brokeFormation.Add(ZombieLogic.DisplayName(z));
                else members.Add(z);
            }
            // tanks lead, spitters trail
            members = members.OrderBy(z => GameData.ClassById(z.cls).Taunt || z.mutations.Contains("fat") ? 0 : GameData.ClassById(z.cls).Range > 0 ? 2 : 1).ToList();

            for (int i = 0; i < deployed.Count; i++)
            {
                var z = deployed[i];
                var s = ZombieLogic.Stats(z);
                int k = members.IndexOf(z), n = members.Count;
                var pos = k < 0 ? new Vector2(R.Range(30, 140), 60 + (i * 97) % (H - 120) + R.Range(-15, 15)) : FormationSpot(k, n);
                var u = new Unit
                {
                    team = 'z', zref = z, name = z.name, x = pos.x, y = pos.y, inForm = k >= 0, group = k % 2,
                    hp = s.hp, maxHp = s.hp, atk = s.atk * (1 + strategy), range = s.range > 0 ? s.range : 22, ranged = s.range > 0, speed = s.speed,
                    crit = s.crit, dodge = s.dodge, defense = s.defense, taunt = s.taunt, heals = s.heals, elements = s.elements,
                    passives = z.passives, wide = z.mutations.Contains("fat") ? 1.7f : 1, tall = z.mutations.Contains("tall") ? 1.3f : 1,
                    cd = R.Range(0, 1), stubborn = z.passives.Contains("stubborn"), r = 11,
                    lifesteal = s.lifesteal, thorns = s.thorns, goldMult = s.goldMult, critMult = s.critMult,
                    color = GameData.SizeColors[Mathf.Clamp(z.P(Slot.Torso).size, 0, 5)],
                };
                if (u.inForm && formation == "line") u.defense = Mathf.Min(0.6f, u.defense + 0.15f);
                if (u.inForm && formation == "wedge") u.atk *= 1.1f;
                MakeZombieView(u);
                zombies.Add(u);
                if (k < 0 && formation != "swarm") AddText(u.x, u.y - 22, "does its own thing", GameData.Hex("#ffb070"), 2);
            }

            // Spawn humans: more humans for bigger armies
            float count = Mathf.Min(5, 0.5f + 0.22f * Mathf.Max(1, deployed.Count));
            humans.Clear();
            foreach (var (kind, n) in area.Mix)
            {
                int total = Mathf.Max(kind == "civilian" ? 1 : 0, Mathf.RoundToInt(n * count));
                var h = GameData.Human(kind);
                for (int i = 0; i < total; i++)
                {
                    var u = new Unit
                    {
                        team = 'h', kind = kind, x = R.Range(430, W - 40), y = R.Range(40, H - 40), hp = h.Hp * hScale, maxHp = h.Hp * hScale,
                        atk = h.Atk * hScale, range = h.Range > 0 ? h.Range : 20, ranged = h.Range > 0, speed = h.Speed, flees = h.Flees,
                        gold = h.Gold * (1 + 0.25f * alert), color = h.Color, cd = R.Range(0, 1.5f), r = kind == "hunter" ? 12 : 9,
                    };
                    MakeHumanView(u);
                    humans.Add(u);
                }
            }
            MakeDecor();
            Running = true;
            if (deployed.Count == 0) TimeLeft = 0.01f;
        }

        // Start position of the k-th of n zombies keeping formation, in field units.
        Vector2 FormationSpot(int k, int n)
        {
            switch (formation)
            {
                case "line": return new Vector2(120, 40 + (H - 80) * (k + 0.5f) / n);
                case "wedge":
                {
                    int rank = (k + 1) / 2, side = k % 2 == 1 ? -1 : 1;
                    return new Vector2(Mathf.Max(20, 160 - 24 * rank), Mathf.Clamp(H / 2 + side * 24 * rank, 20, H - 20));
                }
                default: // pincer: even members top, odd members bottom
                    return new Vector2(R.Range(30, 140), k % 2 == 0 ? R.Range(30, 150) : R.Range(H - 150, H - 30));
            }
        }

        // Houses, dead trees and rocks, spread out by Poisson disk sampling; each sits in a soft occlusion blob.
        void MakeDecor()
        {
            var decor = Look.Group("Decor", field);
            var taken = new List<Vector2>();
            // the village lines the far edge, so houses never hide the fight
            foreach (var p in HuntArt.Poisson(new Rect(400, -190, W - 360, 160), 160, 5, taken))
                Place(HuntArt.House(decor), p, R.Range(-12, 12), 4.6f, 3.6f, R.Range(0.85f, 1.15f));
            // trees mostly ring the field; a few stand among the fighters
            // none on the near side, where they would hide the fight
            foreach (var p in HuntArt.Poisson(new Rect(-300, -320, W + 600, H + 320), 100, 45, taken))
                if (p.x < 0 || p.x > W || p.y < 0 || R.Chance(0.15f)) Place(HuntArt.Tree(decor), p, R.Range(0, 360), 2.4f, 2.4f, R.Range(0.8f, 1.3f));
            foreach (var p in HuntArt.Poisson(new Rect(0, 0, W, H), 70, 14, taken))
                Place(HuntArt.Rock(decor), p, R.Range(0, 360), 1, 1, 1);
            HuntArt.CastShadows(decor);
        }

        void Place(Transform t, Vector2 p, float yaw, float aoX, float aoZ, float scale)
        {
            t.localPosition = P(p.x, p.y);
            t.localRotation = Quaternion.Euler(0, yaw, 0);
            t.localScale = Vector3.one * scale;
            Flat(Look.Soft, new Color(0, 0, 0, 0.6f), t, -6).transform.localScale = new Vector3(aoX, aoZ, 1);
        }

        // Unit-scale figures are about 2.1 units tall with their feet at the origin.
        const float FigScale = 0.85f;

        void MakeCommonView(Unit u, float height)
        {
            u.height = height;
            u.yaw = u.team == 'z' ? 90 : -90;
            u.lastX = u.x; u.lastY = u.y;
            u.view = Look.Group(u.team == 'z' ? "Zombie" : "Human " + u.kind, field);
            // soft contact shadow under the feet (frenzy tints it)
            u.body = Flat(Look.Soft, new Color(0, 0, 0, 0.6f), u.view, 0);
            SetRadius(u.body.transform, u.r * u.wide * 1.4f, u.r * 1.2f);
            u.ring = Flat(Look.Ring, Color.white, u.view, 1);
            SetRadius(u.ring.transform, u.r * u.wide + 5, u.r + 5);
            u.ring.enabled = false;
            // bars and labels float over the head, turned toward the camera
            u.over = Look.Group("overhead", u.view);
            u.over.localPosition = new Vector3(0, height + 0.3f, 0);
            u.over.gameObject.AddComponent<Billboard>();
            u.star = Text("\u2605", Color.white, 14, u.over, 40);
            u.star.transform.localPosition = W2(0, -26);
            u.star.gameObject.SetActive(false);
            float w = u.team == 'z' ? 26 : 22;
            u.hpRoot = Look.Group("hp", u.over);
            u.hpRoot.localPosition = W2(-w / 2, 0);
            var bg = Sprite(Look.Square, Color.black, u.hpRoot, 20);
            bg.transform.localPosition = W2(w / 2, 0);
            bg.transform.localScale = new Vector3(w * PxToWorld, 4 * PxToWorld, 1) / Look.Square.bounds.size.x;
            var fgPivot = Look.Group("fg", u.hpRoot);
            u.hpFg = Sprite(Look.Square, u.team == 'z' ? GameData.Hex("#7dff6b") : GameData.Hex("#ff6b6b"), fgPivot, 21);
            u.hpFg.transform.localPosition = new Vector3(0.5f * Look.Square.bounds.size.x, 0, 0);
            fgPivot.localScale = new Vector3(w * PxToWorld, 4 * PxToWorld, 1) / Look.Square.bounds.size.x;
        }

        void AddLimb(Unit u, Transform t, bool arm, int side, Vector3 pivot) =>
            u.limbs.Add(new Limb { t = t, basePos = t.localPosition, pivot = pivot, arm = arm, side = side });

        // A villager: legs, a shirt in the human type's color, a head, and the tool of their trade.
        void MakeHumanView(Unit u)
        {
            float k = u.r / 9f;
            MakeCommonView(u, 2.1f * FigScale * k);
            u.fig = Look.Group("figure", u.view);
            u.fig.localScale = Vector3.one * FigScale * k;
            var skin = Look.Lit(GameData.Hex("#f1d3b0"));
            var shirt = Look.Lit(u.color);
            var pants = Look.Lit(u.kind == "soldier" ? GameData.Hex("#3e5a30") : GameData.Hex("#3a3328"));
            var dark = Look.Lit(GameData.Hex("#222222"), null, 0.5f, 0.6f);
            Transform MakeLimb(float x, float y, Material m, float len, float thick, bool arm, int side)
            {
                var g = Look.Group(arm ? "arm" : "leg", u.fig);
                g.localPosition = new Vector3(x, y, 0);
                Look.Prim(PrimitiveType.Capsule, m, g, new Vector3(0, -len / 2, 0), new Vector3(thick, len / 2, thick));
                AddLimb(u, g, arm, side, Vector3.zero);
                return g;
            }
            MakeLimb(-0.13f, 0.9f, pants, 0.9f, 0.18f, false, -1);
            MakeLimb(0.13f, 0.9f, pants, 0.9f, 0.18f, false, 1);
            Look.Prim(PrimitiveType.Cube, shirt, u.fig, new Vector3(0, 1.25f, 0), new Vector3(0.5f, 0.75f, 0.3f), "torso");
            MakeLimb(-0.33f, 1.55f, shirt, 0.7f, 0.14f, true, -1);
            var hand = MakeLimb(0.33f, 1.55f, shirt, 0.7f, 0.14f, true, 1);
            Look.Prim(PrimitiveType.Sphere, skin, u.fig, new Vector3(0, 1.88f, 0), Vector3.one * 0.42f, "head");
            Look.Prim(PrimitiveType.Sphere, Look.Unlit(Color.black), u.fig, new Vector3(0.08f, 1.92f, 0.19f), Vector3.one * 0.06f, "eye");
            Look.Prim(PrimitiveType.Sphere, Look.Unlit(Color.black), u.fig, new Vector3(-0.08f, 1.92f, 0.19f), Vector3.one * 0.06f, "eye");
            if (u.kind == "farmer")
            {
                Look.Prim(PrimitiveType.Cylinder, Look.Lit(GameData.Hex("#d8b45a")), u.fig, new Vector3(0, 2.05f, 0), new Vector3(0.7f, 0.03f, 0.7f), "hat");
                Look.Prim(PrimitiveType.Cylinder, Look.Lit(GameData.Hex("#8a6a3a")), hand, new Vector3(0, -0.7f, 0.05f), new Vector3(0.05f, 0.75f, 0.05f), "pitchfork");
            }
            if (u.kind == "knife") Look.Prim(PrimitiveType.Cube, Look.Lit(GameData.Hex("#dfe6ee"), null, 0.9f, 0.8f), hand, new Vector3(0, -0.75f, 0.18f), new Vector3(0.04f, 0.05f, 0.35f), "knife");
            if (u.ranged) Look.Prim(PrimitiveType.Cube, dark, hand, new Vector3(0, -0.72f, 0.3f), new Vector3(0.07f, 0.1f, u.kind == "gunner" ? 0.5f : 0.75f), "gun");
            if (u.kind == "soldier") Look.Prim(PrimitiveType.Sphere, pants, u.fig, new Vector3(0, 2.0f, 0), new Vector3(0.48f, 0.26f, 0.48f), "helmet");
            if (u.kind == "hunter")
            {
                Look.Prim(PrimitiveType.Cylinder, dark, u.fig, new Vector3(0, 2.02f, 0), new Vector3(0.75f, 0.02f, 0.75f), "brim");
                Look.Prim(PrimitiveType.Cylinder, dark, u.fig, new Vector3(0, 2.18f, 0), new Vector3(0.38f, 0.15f, 0.38f), "hat");
            }
            u.hpRoot.gameObject.SetActive(false);
            HuntArt.CastShadows(u.fig);
        }

        // The zombie as it was stitched in the graveyard, with every body part it has.
        void MakeZombieView(Unit u)
        {
            MakeCommonView(u, 2.15f * FigScale * u.tall);
            u.fig = Look.BodyMesh(Look.FromZombie(u.zref), 0, u.zref.id * 13, u.wide);
            u.fig.SetParent(u.view, false);
            u.fig.localScale = new Vector3(1, u.tall, 1) * FigScale;
            foreach (var t in u.fig.GetComponentsInChildren<Transform>())
            {
                bool arm = t.name == "ArmL" || t.name == "ArmR", leg = t.name == "LegL" || t.name == "LegR";
                // part meshes hang from y = +0.45 (shoulder or hip)
                if (arm || leg) AddLimb(u, t, arm, t.name.EndsWith("L") ? -1 : 1, Vector3.Scale(t.localScale, new Vector3(0, 0.45f, 0)));
            }
            HuntArt.CastShadows(u.fig);
            if (!string.IsNullOrEmpty(u.name))
            {
                var n = Text(u.name, GameData.Hex("#d8ffb0"), 12, u.over, 41);
                n.transform.localPosition = W2(0, -12);
            }
        }

        // ---------- abilities ----------
        public void UseAbility(string id)
        {
            if (AbilityLevel(id) == 0 || Cooldowns[id] > 0) return;
            if (GameData.Ability(id).Targeted) { Armed = Armed == id ? null : id; return; }
            Cast(id, Vector2.zero);
        }

        void Cast(string id, Vector2 pos)
        {
            if (AbilityLevel(id) == 0 || Cooldowns[id] > 0) { Armed = null; return; }
            var ab = GameData.Ability(id);
            int lv = AbilityLevel(id);
            Cooldowns[id] = AbilityCooldown(id);
            Armed = null;
            Sfx.Play("ability");
            if (id == "frenzy") { frenzy = 6; AddText(W / 2, 40, "FRENZY!", GameData.Hex("#ff5c5c"), 1.5f); return; }
            var color = GameData.Hex(id == "burst" ? "#9dff5c" : id == "grip" ? "#c9a27a" : "#8a6bbf");
            bool miasma = id == "miasma";
            AddFx(pos.x, pos.y, ab.Radius, miasma ? 5 : 0.6f, color, miasma);
            foreach (var h in humans.Where(h => !h.dead && Vector2.Distance(new Vector2(h.x, h.y), pos) <= ab.Radius).ToList())
            {
                if (id == "burst") Damage(h, 25 * Mathf.Pow(1.3f, lv - 1) * (1 + 0.1f * Game.Lvl("atk")), null, color);
                if (id == "grip") h.status.stun = 2.5f;
                if (miasma) { h.status.slowT = 5; h.status.slowF = 0.5f; }
            }
            if (id == "burst") Sfx.Play("boom");
        }

        void AddFx(float x, float y, float r, float life, Color c, bool miasma = false)
        {
            var sr = Flat(Look.Circle, c, field, -5);
            sr.transform.localPosition = P(x, y, 0.05f);
            SetRadius(sr.transform, r, r);
            fx.Add(new Fx { x = x, y = y, r = r, life = life, max = life, color = c, miasma = miasma, view = sr });
        }

        void AddText(float x, float y, string s, Color c, float life)
        {
            var tm = Text(s, c, 16, field, 50, true);
            tm.transform.localPosition = P(x, y, 2.4f);
            texts.Add(new FloatText { x = x, y = y, life = life, tm = tm });
        }

        // ---------- combat ----------
        void Damage(Unit target, float amount, Unit source, Color? color = null)
        {
            if (target.dead) return;
            if (target.team == 'z')
            {
                if (R.Chance(target.dodge)) { AddText(target.x, target.y - 18, "dodge", new Color(0.67f, 0.67f, 0.67f), 0.6f); return; }
                amount *= 1 - target.defense;
            }
            target.hp -= amount;
            Splat(target, 6);
            if (source != null && source.team == 'z' && source.lifesteal > 0 && !source.dead) source.hp = Mathf.Min(source.maxHp, source.hp + amount * source.lifesteal);
            AddText(target.x + R.Range(-6, 6), target.y - 16, Mathf.RoundToInt(amount).ToString(), color ?? (target.team == 'h' ? GameData.Hex("#ffe27a") : GameData.Hex("#ff6b6b")), 0.7f);
            if (target.hp <= 0)
            {
                if (target.stubborn) { target.stubborn = false; target.hp = 1; AddText(target.x, target.y - 26, "Stubborn!", Color.white, 1); return; }
                Kill(target, source);
            }
        }

        void Kill(Unit t, Unit source)
        {
            t.dead = true;
            Splat(t, 24);
            if (t.team == 'h')
            {
                double g = System.Math.Round(t.gold * Game.GoldMult * (source != null && source.team == 'z' ? source.goldMult : 1));
                Result.gold += g; Result.kills++;
                Game.AddGold(g);
                Game.State.stats.humansEaten++;
                AddText(t.x, t.y - 24, $"+{g}g", GameData.Hex("#ffd34d"), 1.1f);
                Sfx.Play("coin");
                if (R.Chance(0.3f)) LootPart(GameData.Human(t.kind).Flees ? 3 : 5);
                if (source != null && source.team == 'z')
                {
                    source.kills++;
                    if (source.passives.Contains("glutton")) source.hp = Mathf.Min(source.maxHp, source.hp + source.maxHp * 0.15f);
                }
            }
            else
            {
                Sfx.Play("death");
                Result.lost.Add(ZombieLogic.DisplayName(t.zref));
                if (t.passives.Contains("volatile"))
                {
                    Sfx.Play("boom");
                    AddFx(t.x, t.y, 70, 0.5f, GameData.Hex("#ff9a3c"));
                    foreach (var h in humans.ToList()) if (!h.dead && Dist(h, t) < 70) Damage(h, t.maxHp * 0.3f, null, GameData.Hex("#ff9a3c"));
                }
            }
        }

        // Blood for villagers, green ichor for zombies.
        void Splat(Unit u, int n) => burst.Emit(new ParticleSystem.EmitParams
        {
            position = field.TransformPoint(P(u.x, u.y, 1.1f)), applyShapeToPosition = true,
            startColor = u.team == 'h' ? GameData.Hex("#8a0f0f") : GameData.Hex("#6a9a2a"),
        }, n);

        // Harder areas drop rarer parts.
        int Tier => Mathf.Max(0, System.Array.FindIndex(GameData.Areas, a => a.Id == Area.Id));

        void LootPart(int maxSize)
        {
            var type = R.Chance(0.05f) ? Slot.Brain : R.Pick(GameData.Slots);
            int size = 1 + Random.Range(0, maxSize);
            Game.State.incomingParts.Add(Game.NewPart(type, size, Element.None, true, 0.4f * Tier));
            Result.parts++;
        }

        void Attack(Unit a, Unit b)
        {
            a.atkT = 0.3f;
            a.yaw = Mathf.Atan2(b.x - a.x, a.y - b.y) * Mathf.Rad2Deg;
            if (a.ranged)
            {
                var sr = Look.Prim(PrimitiveType.Sphere, Look.Unlit(a.team == 'z' ? GameData.Hex("#9dff5c") : GameData.Hex("#fff6a0")), field, P(a.x, a.y, 1.1f), Vector3.one * 0.2f, "shot").transform;
                shots.Add(new Shot { x = a.x, y = a.y, target = b, src = a, speed = a.team == 'z' ? 280 : 520, view = sr });
                Sfx.Play(a.team == 'z' ? "spit" : "gun");
            }
            else Hit(a, b);
        }

        void Hit(Unit a, Unit b)
        {
            if (a.dead && a.team == 'h') return;
            float dmg = a.atk;
            if (a.team == 'z')
            {
                if (frenzy > 0) dmg *= 1.5f;
                if (a.passives.Contains("bloodhound") && b.flees) dmg *= 1.3f;
                if (a.inForm && formation == "pincer" && b.flees) dmg *= 1.25f;
                bool crit = R.Chance(a.crit);
                if (crit) dmg *= a.critMult;
                foreach (var el in a.elements)
                {
                    if (el.type == Element.Fire) { b.status.burnT = 3; b.status.burnDps = el.power * 1.5f; }
                    if (el.type == Element.Ice) { b.status.slowT = 2; b.status.slowF = 0.5f; if (R.Chance(0.2f)) b.status.stun = 1; }
                    if (el.type == Element.Poison)
                    {
                        float prev = b.status.poisonT > 0 ? b.status.poisonDps : 0;
                        b.status.poisonT = 5; b.status.poisonDps = Mathf.Min(prev + el.power * 0.8f, el.power * 4);
                    }
                }
                if (a.passives.Contains("rotcore") && R.Chance(0.15f))
                {
                    float prev = b.status.poisonT > 0 ? b.status.poisonDps : 0;
                    b.status.poisonT = 5; b.status.poisonDps = prev + 2;
                }
                Damage(b, dmg, a, crit ? GameData.Hex("#ff4df0") : (Color?)null);
            }
            else
            {
                Damage(b, dmg, a);
                if (!a.ranged && b.thorns > 0 && !b.dead) Damage(a, dmg * b.thorns, b, GameData.Hex("#c9a27a"));
            }
            Sfx.Play("hit");
        }

        Unit Nearest(Unit from, List<Unit> list, System.Func<Unit, bool> filter = null)
        {
            Unit best = null; float bd = float.PositiveInfinity;
            foreach (var o in list)
            {
                if (o.dead || (filter != null && !filter(o))) continue;
                float d = Dist(from, o);
                if (d < bd) { bd = d; best = o; }
            }
            return best;
        }

        static void MoveToward(Unit e, float tx, float ty, float dt, float speedMult = 1)
        {
            float dx = tx - e.x, dy = ty - e.y, d = Mathf.Sqrt(dx * dx + dy * dy);
            if (d < 1) return;
            float sp = e.speed * speedMult;
            if (e.status.slowT > 0) sp *= e.status.slowF;
            float step = Mathf.Min(d, sp * dt);
            e.x += dx / d * step; e.y += dy / d * step;
        }

        void TickStatus(Unit e, float dt)
        {
            var s = e.status;
            if (s.stun > 0) s.stun -= dt;
            if (s.slowT > 0) s.slowT -= dt;
            if (s.burnT > 0) { s.burnT -= dt; Dot(e, s.burnDps * dt); }
            if (s.poisonT > 0) { s.poisonT -= dt; Dot(e, s.poisonDps * dt); }
        }

        void Dot(Unit e, float amt)
        {
            if (e.dead) return;
            e.hp -= amt;
            if (e.hp <= 0) Kill(e, null);
        }

        // ---------- update ----------
        public void Tick(float dtReal, bool mouseInField)
        {
            if (!Running) return;
            // input
            foreach (var ab in GameData.Abilities)
                if (Inp.Down(ab.Key == "1" ? K.D1 : ab.Key == "2" ? K.D2 : ab.Key == "3" ? K.D3 : K.D4)) UseAbility(ab.Id);
            if (Inp.Down(K.Esc) || Inp.RightDown) Armed = null;
            if (Armed != null && mouseInField && Inp.LeftDown) Cast(Armed, Mouse);

            // Fast speeds run several small simulation steps per frame, so x10 plays like x1, just faster.
            float total = Mathf.Min(0.05f, dtReal) * Speed;
            int steps = Mathf.Max(1, Mathf.CeilToInt(total / 0.05f - 0.001f));
            for (int i = 0; i < steps && Running; i++) Step(total / steps);
        }

        void Step(float dt)
        {
            TimeLeft -= dt;
            frenzy = Mathf.Max(0, frenzy - dt);
            foreach (var k in Cooldowns.Keys.ToList()) Cooldowns[k] = Mathf.Max(0, Cooldowns[k] - dt);
            float fz = frenzy > 0 ? 1.5f : 1;
            // The line marches at its slowest walker's pace until each member reaches the humans.
            float lineSpeed = formation == "line" ? zombies.Where(z => !z.dead && z.inForm && !z.engaged).Select(z => z.speed).DefaultIfEmpty(0).Min() : 0;
            // The wedge picks one victim at a time, chosen from the tip of the wedge.
            if (formation == "wedge" && (wedgeTarget == null || wedgeTarget.dead))
            {
                var tip = zombies.Where(z => !z.dead && z.inForm).OrderByDescending(z => z.x).FirstOrDefault();
                wedgeTarget = tip != null ? Nearest(tip, humans) : null;
            }

            foreach (var z in zombies)
            {
                if (z.dead) continue;
                TickStatus(z, dt);
                if (z.dead || z.status.stun > 0) continue;
                z.cd -= dt;
                if (z.heals)
                {
                    z.healCd -= dt;
                    if (z.healCd <= 0)
                    {
                        z.healCd = 3;
                        foreach (var o in zombies) if (!o.dead && Dist(o, z) < 90) o.hp = Mathf.Min(o.maxHp, o.hp + o.maxHp * 0.08f + z.atk);
                        AddFx(z.x, z.y, 90, 0.6f, GameData.Hex("#7dff6b"));
                    }
                }
                var target = PickTarget(z);
                if (target == null) continue;
                float d = Dist(z, target);
                if (z.inForm && formation == "line" && d < z.range + 60) z.engaged = true;
                float pace = z.inForm && formation == "line" && !z.engaged && lineSpeed > 0 ? lineSpeed / Mathf.Max(1, z.speed) : 1;
                if (d > z.range) MoveToward(z, target.x, target.y, dt, fz * pace);
                else if (z.cd <= 0) { z.cd = 1 / fz; Attack(z, target); }
            }

            foreach (var h in humans)
            {
                if (h.dead) continue;
                TickStatus(h, dt);
                if (h.dead || h.status.stun > 0) continue;
                h.cd -= dt;
                var near = Nearest(h, zombies);
                if (near != null && Dist(h, near) < 260) h.aggro = true;
                if (h.flees)
                {
                    if (near != null && Dist(h, near) < 140)
                    {
                        // run away from the closest zombie, toward the nearest edge
                        float dx = h.x - near.x, dy = h.y - near.y, d = Mathf.Sqrt(dx * dx + dy * dy); if (d == 0) d = 1;
                        MoveToward(h, h.x + dx / d * 50 + 20, h.y + dy / d * 50, dt);
                        if (h.x > W - 6 || h.y < 6 || h.y > H - 6)
                        {
                            h.dead = true; h.escaped = true; Result.escaped++;
                            AddText(h.x - 20, h.y, "escaped", new Color(0.8f, 0.8f, 0.8f), 1);
                        }
                    }
                    else Wander(h, dt);
                    continue;
                }
                if (!h.aggro || near == null) { Wander(h, dt); continue; }
                // armed humans prefer taunting zombies nearby
                var taunter = Nearest(h, zombies, z => z.taunt && Dist(h, z) < 220);
                var tgt = taunter ?? near;
                float dist = Dist(h, tgt);
                if (dist > h.range) MoveToward(h, tgt.x, tgt.y, dt);
                else if (h.cd <= 0) { h.cd = h.kind == "knife" ? 0.7f : 1.1f; Attack(h, tgt); }
            }

            // separation so units don't stack
            var all = zombies.Concat(humans).Where(e => !e.dead).ToList();
            for (int i = 0; i < all.Count; i++)
                for (int j = i + 1; j < all.Count; j++)
                {
                    var a = all[i]; var b = all[j];
                    float dx = b.x - a.x, dy = b.y - a.y, d = Mathf.Sqrt(dx * dx + dy * dy), min = a.r * a.wide + b.r * b.wide - 4;
                    if (d < min && d > 0)
                    {
                        float push = (min - d) / 2;
                        a.x -= dx / d * push; a.y -= dy / d * push; b.x += dx / d * push; b.y += dy / d * push;
                    }
                }
            foreach (var e in all) { e.x = Mathf.Clamp(e.x, 5, W - 5); e.y = Mathf.Clamp(e.y, 5, H - 5); }

            for (int i = shots.Count - 1; i >= 0; i--)
            {
                var s = shots[i]; var t = s.target;
                bool remove = t.dead;
                if (!remove)
                {
                    float dx = t.x - s.x, dy = t.y - s.y, d = Mathf.Sqrt(dx * dx + dy * dy);
                    if (d < 8) { Hit(s.src, t); remove = true; }
                    else { s.x += dx / d * s.speed * dt; s.y += dy / d * s.speed * dt; s.view.localPosition = P(s.x, s.y, 1.1f); }
                }
                if (remove) { Destroy(s.view.gameObject); shots.RemoveAt(i); }
            }
            for (int i = fx.Count - 1; i >= 0; i--)
            {
                var f = fx[i];
                f.life -= dt;
                if (f.life <= 0) { Destroy(f.view.gameObject); fx.RemoveAt(i); continue; }
                // miasma keeps slowing inside the cloud
                if (f.miasma) foreach (var h in humans) if (!h.dead && Mathf.Sqrt((h.x - f.x) * (h.x - f.x) + (h.y - f.y) * (h.y - f.y)) < f.r) { h.status.slowT = Mathf.Max(h.status.slowT, 0.3f); h.status.slowF = 0.5f; }
            }
            for (int i = texts.Count - 1; i >= 0; i--)
            {
                var t = texts[i];
                t.y -= 22 * dt; t.life -= dt;
                if (t.life <= 0) { Destroy(t.tm.gameObject); texts.RemoveAt(i); }
            }

            bool humansLeft = humans.Any(h => !h.dead);
            bool zombiesLeft = zombies.Any(z => !z.dead);
            if (TimeLeft <= 0 || !humansLeft || !zombiesLeft) Finish();
        }

        Unit PickTarget(Unit z)
        {
            if (!z.inForm) return Nearest(z, humans);
            if (formation == "wedge" && wedgeTarget != null && !wedgeTarget.dead) return wedgeTarget;
            if (formation == "pincer") return Nearest(z, humans, h => (h.y < H / 2) == (z.group == 0)) ?? Nearest(z, humans);
            return Nearest(z, humans);
        }

        void Wander(Unit h, float dt)
        {
            if (!h.wander.HasValue || Vector2.Distance(new Vector2(h.x, h.y), h.wander.Value) < 5)
                h.wander = new Vector2(Mathf.Clamp(h.x + R.Range(-80, 80), 360, W - 20), Mathf.Clamp(h.y + R.Range(-80, 80), 20, H - 20));
            MoveToward(h, h.wander.Value.x, h.wander.Value.y, dt, 0.35f);
        }

        void Finish()
        {
            Running = false;
            Armed = null;
            var r = Result;
            var s = Game.State;
            foreach (var z in zombies)
            {
                var zr = z.zref;
                zr.hunts++;
                zr.kills += z.kills;
                if (z.dead)
                {
                    // the fallen leave one or two body parts behind for you
                    int n = 1 + (R.Chance(0.5f) ? 1 : 0) + (zr.passives.Contains("scavenger") ? 1 : 0);
                    var slots = zr.BodySlots().OrderBy(_ => Random.value).Take(n).ToList();
                    foreach (var sl in slots) s.incomingParts.Add(Game.PartFrom(ZombieLogic.LooseType(zr, sl), zr.P(sl)));
                    r.parts += slots.Count;
                    s.stats.zombiesLost++;
                }
                else
                {
                    r.survivors++;
                    if (zr.passives.Contains("scavenger")) LootPart(4);
                    // veterans (two or more hunts) sometimes come back with a better body part
                    if (zr.hunts >= 2 && R.Chance(GameData.VeteranUpgradeChance))
                    {
                        var up = ZombieLogic.UpgradeRandomPart(zr);
                        if (up.HasValue) r.partUpgrades.Add(new PartUpgrade { zombie = zr, slot = up.Value });
                    }
                    zr.xp += (1 + z.kills * 0.25f) * Game.XpMult;
                    while (zr.xp >= ZombieLogic.XpToLevel(zr))
                    {
                        zr.xp -= ZombieLogic.XpToLevel(zr); zr.level++;
                        r.levelUps.Add($"{ZombieLogic.DisplayName(zr)} reached level {zr.level}");
                        if (zr.level == 5 && zr.passives.Count < 2)
                        {
                            var options = new[] { "ferocious", "thickhide", "volatile", "stride", "glutton", "rotcore", "bloodhound", "stubborn", "scavenger" }.Where(p => !zr.passives.Contains(p)).ToList();
                            zr.passives.Add(R.Pick(options));
                            r.levelUps.Add($"{ZombieLogic.DisplayName(zr)} learned a second passive!");
                        }
                    }
                }
            }
            // Rats scurry around the battlefield and bring back loot: waiting for pets at dawn.
            s.ratLoot = new List<RatLoot>();
            int tier = Mathf.Max(0, System.Array.FindIndex(GameData.Areas, a => a.Id == Area.Id));
            for (int i = 0; i < Game.RatCount; i++)
            {
                if (R.Chance(0.6f))
                {
                    int amount = Mathf.Max(2, Mathf.RoundToInt(4 * Mathf.Pow(3, tier) * (0.7f + R.Value * 0.8f) * Game.GoldMult));
                    s.ratLoot.Add(new RatLoot { kind = "gold", amount = amount });
                    r.ratGold += amount;
                }
                else
                {
                    var type = R.Chance(0.05f) ? Slot.Brain : R.Pick(GameData.Slots);
                    int size = 1 + Random.Range(0, Mathf.Min(5, 2 + tier));
                    s.ratLoot.Add(new RatLoot { kind = "part", part = Game.NewPart(type, size, Element.None, true, 0.4f * tier) });
                    r.ratParts++;
                }
            }
            var deadIds = new HashSet<int>(zombies.Where(z => z.dead).Select(z => z.zref.id));
            s.zombies.RemoveAll(z => deadIds.Contains(z.id));
            // the raided area grows more alert, others calm down
            foreach (var k in s.alert.keys.ToList()) s.alert.Set(k, Mathf.Max(0, s.alert.Get(k) - 1));
            s.alert.Set(Area.Id, s.alert.Get(Area.Id) + 2);
            hooks.OnHuntEnd(r);
        }

        // ---------- drawing ----------
        void LateUpdate()
        {
            if (!cam.enabled) return;
            foreach (var u in humans) DrawUnit(u);
            foreach (var u in zombies) DrawUnit(u);
            foreach (var f in fx)
            {
                var c = f.color; c.a = Mathf.Min(1, f.life / f.max) * 0.6f; f.view.color = c;
                float k = f.max < 1 ? 1 - f.life / f.max * 0.3f : 1;
                SetRadius(f.view.transform, f.r * k, f.r * k);
            }
            foreach (var t in texts)
            {
                t.tm.transform.localPosition = P(t.x, t.y, 2.4f);
                var c = t.tm.color; c.a = Mathf.Min(1, t.life * 2); t.tm.color = c;
            }
            armedRing.enabled = Armed != null;
            if (Armed != null)
            {
                armedRing.transform.localPosition = P(Mouse.x, Mouse.y, 0.06f);
                float rad = GameData.Ability(Armed).Radius;
                SetRadius(armedRing.transform, rad, rad);
            }
        }

        void DrawUnit(Unit u)
        {
            float dt = Time.deltaTime * Speed;
            if (u.dead)
            {
                if (!u.view.gameObject.activeSelf) return;
                // topple over, then vanish
                u.deadT += dt;
                if (u.deadT > 1.2f) { u.view.gameObject.SetActive(false); return; }
                u.over.gameObject.SetActive(false); u.ring.enabled = false;
                u.fig.localRotation = Facing(u) * Quaternion.Euler(85 * Mathf.Min(1, u.deadT / 0.35f), 0, 0); // falls on its face
                return;
            }
            u.view.localPosition = P(u.x, u.y);
            float dx = u.x - u.lastX, dy = u.y - u.lastY, moved = Mathf.Sqrt(dx * dx + dy * dy);
            u.lastX = u.x; u.lastY = u.y;
            if (moved > 0.05f && u.atkT <= 0) u.yaw = Mathf.MoveTowardsAngle(u.yaw, Mathf.Atan2(dx, -dy) * Mathf.Rad2Deg, 540 * dt);
            u.walk += moved * 0.22f;
            u.atkT = Mathf.Max(0, u.atkT - dt);
            float lunge = u.atkT > 0 ? Mathf.Sin(Mathf.PI * (1 - u.atkT / 0.3f)) : 0, step = Mathf.Sin(u.walk);
            u.fig.localRotation = Facing(u);
            u.fig.localPosition = Facing(u) * new Vector3(0, Mathf.Abs(Mathf.Sin(u.walk)) * 0.08f, lunge * 0.3f);
            foreach (var l in u.limbs)
            {
                // Rotating about -X swings a hanging limb forward; zombies reach out, gunmen aim.
                float a = l.arm
                    ? (u.team == 'z' ? -70 : u.ranged ? -80 : 0) + step * l.side * 25 * (u.team == 'z' ? 0.4f : 1) - (l.side > 0 || u.team == 'z' ? lunge * 70 : 0)
                    : -step * l.side * 30;
                var q = Quaternion.Euler(a, 0, 0);
                l.t.localRotation = q;
                l.t.localPosition = l.basePos + l.pivot - q * l.pivot;
            }
            if (u.team == 'z') u.body.color = frenzy > 0 ? new Color(0.9f, 0.4f, 0.2f, 0.7f) : new Color(0, 0, 0, 0.4f);
            var s = u.status;
            u.ring.enabled = s.burnT > 0 || s.poisonT > 0 || s.slowT > 0;
            if (u.ring.enabled) u.ring.color = s.burnT > 0 ? GameData.Hex("#ff7a1a") : s.poisonT > 0 ? GameData.Hex("#8cff3a") : GameData.Hex("#7fe8ff");
            u.star.gameObject.SetActive(s.stun > 0);
            bool showHp = u.team == 'z' || u.hp < u.maxHp;
            u.hpRoot.gameObject.SetActive(showHp);
            if (showHp)
            {
                var p = u.hpFg.transform.parent; var sc = p.localScale;
                float full = (u.team == 'z' ? 26 : 22) * PxToWorld / Look.Square.bounds.size.x;
                sc.x = full * Mathf.Max(0, u.hp / u.maxHp);
                p.localScale = sc;
            }
        }

        // Figures are built facing +Z; yaw turns them toward where they head (0 = up the field).
        static Quaternion Facing(Unit u) => Quaternion.Euler(0, u.yaw, 0);

        // Converts a screen position to field units by casting it onto the ground. Returns false when outside the field.
        public bool ScreenToField(Vector2 screen, out Vector2 f)
        {
            var ray = cam.ScreenPointToRay(new Vector3(screen.x, screen.y, 0));
            float t = ray.direction.y < -1e-4f ? (root.position.y - ray.origin.y) / ray.direction.y : 0;
            var local = ray.GetPoint(t) - root.position;
            f = new Vector2(local.x / PxToWorld + W / 2, H / 2 - local.z / PxToWorld);
            return t > 0 && cam.pixelRect.Contains(screen) && f.x >= 0 && f.x <= W && f.y >= 0 && f.y <= H;
        }
    }
}
