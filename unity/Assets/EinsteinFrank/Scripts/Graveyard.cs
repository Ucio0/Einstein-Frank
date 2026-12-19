// Day phase: first-person graveyard where you gather body parts and stitch zombies.
// Ported from src/graveyard.js. Unity is left-handed, so every Z from the web version is
// mirrored: the player starts at z = -3 looking toward +Z, and the benches sit at z = +3.
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace EinsteinFrank
{
    public class Graveyard : MonoBehaviour
    {
        const float Bounds = 16f;
        const float BenchZ = 3f;
        const float Reach = 3.2f;
        const int MaxGround = 30;
        static readonly Vector3 RatDrop = new Vector3(-9, 0, -8);

        public GameManager hooks;
        public Camera cam;

        // Read by the HUD.
        public float TimeLeft;
        public readonly List<Part> Carry = new List<Part>();
        public string Tip = "";
        public float StitchProgress;
        public bool Running, Paused;
        public int IgnoreClickFrame = -1; // the click that locks the cursor should not also pick things up

        float yaw, pitch;
        float spawnTimer, flash;
        bool stitchLatch; // E must be released before another stitch can start
        Transform world, benchGroup, lineup, hand;
        Light lantern, zapLight, moonLight;
        LineRenderer bolt;
        readonly List<Vector2> tombs = new List<Vector2>();
        readonly List<Transform> mannequins = new List<Transform>();
        readonly Dictionary<int, PartObj> partObjs = new Dictionary<int, PartObj>();
        readonly List<RatData> rats = new List<RatData>();
        readonly List<(Transform t, float phase)> lineupBodies = new List<(Transform, float)>();

        class PartObj { public Transform t; public Part p; public bool rise; }

        class RatData
        {
            public int index;
            public Transform obj; public Look.Rat look;
            public string state = "seek";
            public Part part, target;
            public Transform carried, disp;
            public float wait, happy; public int pets;
            public Vector3? wander;
            public RatLoot loot;
            public readonly List<(TextMesh tm, float life)> hearts = new List<(TextMesh, float)>();
        }

        static Vector3 BenchPos(int i) => new Vector3((i - (Game.BenchCount - 1) / 2f) * 4.4f, 0, BenchZ);

        // ---------- scene ----------
        public void Build()
        {
            world = Look.Group("Graveyard", transform);

            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            camGo.transform.SetParent(transform, false);
            cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 70; cam.nearClipPlane = 0.05f; cam.farClipPlane = 200;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = GameData.Hex("#0b1020");
            cam.transform.position = new Vector3(0, 1.7f, -3);

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 8; RenderSettings.fogEndDistance = 45;
            RenderSettings.fogColor = cam.backgroundColor;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = GameData.Hex("#6070a0") * 0.8f;
            RenderSettings.ambientEquatorColor = GameData.Hex("#30384a");
            RenderSettings.ambientGroundColor = GameData.Hex("#101810");

            moonLight = new GameObject("Moon light").AddComponent<Light>();
            moonLight.transform.SetParent(world, false);
            moonLight.type = LightType.Directional;
            moonLight.color = GameData.Hex("#aabbee");
            moonLight.intensity = 0.7f;
            moonLight.shadows = LightShadows.None;
            moonLight.transform.rotation = Quaternion.LookRotation(-new Vector3(-10, 20, -5));

            Look.Prim(PrimitiveType.Sphere, Look.Unlit(GameData.Hex("#f4f0d0")), world, new Vector3(-60, 45, 90), Vector3.one * 6, "Moon");

            Look.Prim(PrimitiveType.Plane, Look.Lit(GameData.Hex("#24301c"), null, 0), world, Vector3.zero, new Vector3(12, 1, 12), "Ground");

            // Tombstones and crosses
            var stone = Look.Lit(GameData.Hex("#6b6f75"), null, 0);
            var dirt = Look.Lit(GameData.Hex("#3a2a1c"), null, 0);
            for (int i = 0; i < 32; i++)
            {
                float x, z;
                do { x = R.Range(-Bounds + 2, Bounds - 2); z = R.Range(-Bounds + 2, Bounds - 2); }
                while ((Mathf.Abs(x) < 13 && Mathf.Abs(z - BenchZ) < 4.5f) || new Vector2(x, z + 3).magnitude < 3 || new Vector2(x - RatDrop.x, z - RatDrop.z).magnitude < 3);
                var t = Look.Group("Tomb", world);
                if (R.Chance(0.7f))
                {
                    float h = R.Range(0.9f, 1.4f);
                    Look.Prim(PrimitiveType.Cube, stone, t, new Vector3(0, 0.5f, 0), new Vector3(0.8f, h, 0.2f), "slab");
                    var top = Look.Prim(PrimitiveType.Cylinder, stone, t, new Vector3(0, 0.5f + h / 2, 0), new Vector3(0.8f, 0.1f, 0.8f), "top");
                    top.transform.localRotation = Quaternion.Euler(90, 0, 0);
                }
                else
                {
                    Look.Prim(PrimitiveType.Cube, stone, t, new Vector3(0, 0.7f, 0), new Vector3(0.15f, 1.4f, 0.15f));
                    Look.Prim(PrimitiveType.Cube, stone, t, new Vector3(0, 1.0f, 0), new Vector3(0.7f, 0.15f, 0.15f));
                }
                Look.Prim(PrimitiveType.Cube, dirt, t, new Vector3(0, 0.05f, -1.1f), new Vector3(0.9f, 0.15f, 1.8f), "mound");
                t.localPosition = new Vector3(x, 0, z);
                t.localRotation = Quaternion.Euler(0, R.Range(-8.6f, 8.6f), R.Range(-4.6f, 4.6f));
                tombs.Add(new Vector2(x, z));
            }

            // Fence
            var iron = Look.Lit(GameData.Hex("#1a1a1f"), null, 0.5f, 0.6f);
            var fence = Look.Group("Fence", world);
            for (int i = (int)-Bounds; i <= Bounds; i++)
                foreach (var p in new[] { new Vector2(i, -Bounds - 1), new Vector2(i, Bounds + 1), new Vector2(-Bounds - 1, i), new Vector2(Bounds + 1, i) })
                    Look.Prim(PrimitiveType.Cylinder, iron, fence, new Vector3(p.x, 1, p.y), new Vector3(0.08f, 1, 0.08f), "bar");

            // Dead trees
            var bark = Look.Lit(GameData.Hex("#2a2018"), null, 0);
            for (int i = 0; i < 9; i++)
            {
                var tree = Look.Group("Tree", world);
                Look.Prim(PrimitiveType.Cylinder, bark, tree, new Vector3(0, 2.5f, 0), new Vector3(0.42f, 2.5f, 0.42f), "trunk");
                for (int j = 0; j < 4; j++)
                {
                    var pivot = Look.Group("branch", tree);
                    pivot.localPosition = new Vector3(0, 3 + j * 0.5f, 0);
                    pivot.localRotation = Quaternion.Euler(0, R.Range(0, 360), R.Range(35, 70) * (j % 2 == 1 ? 1 : -1));
                    Look.Prim(PrimitiveType.Cylinder, bark, pivot, new Vector3(0, 1, 0), new Vector3(0.14f, 1, 0.14f));
                }
                float a = R.Range(0, Mathf.PI * 2), r = R.Range(Bounds - 3, Bounds);
                tree.localPosition = new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r);
            }

            benchGroup = Look.Group("Benches", world);
            lantern = new GameObject("Lantern").AddComponent<Light>();
            lantern.transform.SetParent(world, false);
            lantern.type = LightType.Point; lantern.color = GameData.Hex("#ffb060"); lantern.range = 22; lantern.intensity = 2;
            lantern.transform.localPosition = new Vector3(0, 2.4f, BenchZ - 1.2f);
            Look.Prim(PrimitiveType.Cylinder, iron, world, new Vector3(0, 3, BenchZ + 2.5f), new Vector3(0.08f, 3, 0.08f), "Lightning rod");
            zapLight = new GameObject("Zap light").AddComponent<Light>();
            zapLight.transform.SetParent(world, false);
            zapLight.type = LightType.Point; zapLight.color = GameData.Hex("#a0d0ff"); zapLight.range = 30; zapLight.intensity = 0;
            zapLight.transform.localPosition = new Vector3(0, 4, BenchZ);

            // Rat burrow
            Look.Prim(PrimitiveType.Cylinder, Look.Unlit(new Color(0.02f, 0.02f, 0.02f)), world, new Vector3(RatDrop.x + 1, 0.01f, RatDrop.z), new Vector3(1, 0.005f, 1), "Burrow");

            lineup = Look.Group("Lineup", world);
            hand = Look.Group("Hand", cam.transform);
            hand.localPosition = new Vector3(0.35f, -0.32f, 0.6f);

            bolt = new GameObject("Bolt").AddComponent<LineRenderer>();
            bolt.transform.SetParent(world, false);
            bolt.sharedMaterial = Look.Unlit(GameData.Hex("#cfe8ff"));
            bolt.widthMultiplier = 0.08f;
            bolt.enabled = false;
        }

        // ---------- day lifecycle ----------
        public void BeginDay()
        {
            Running = true; Paused = false;
            TimeLeft = GameData.DaySeconds;
            Carry.Clear();
            spawnTimer = 0; StitchProgress = 0;
            cam.transform.position = new Vector3(0, 1.7f, -3);
            yaw = 0; pitch = -0.15f;
            foreach (var o in partObjs.Values) Destroy(o.t.gameObject);
            partObjs.Clear();
            var s = Game.State;
            foreach (var p in s.groundParts) { p.x = Mathf.Clamp(p.x, -Bounds + 1, Bounds - 1); p.z = Mathf.Clamp(p.z, -Bounds + 1, Bounds - 1); }
            // Fresh random pieces surface in the graveyard every dawn.
            if (s.scatteredDay != s.day)
            {
                s.scatteredDay = s.day;
                int n = s.day == 1 ? 12 : 8;
                for (int i = 0; i < n; i++) s.groundParts.Add(MakePart());
            }
            foreach (var p in s.incomingParts) { PlaceNear(p); s.groundParts.Add(p); }
            s.incomingParts.Clear();
            EnsureFullSet();
            foreach (var p in s.groundParts) AddPartObj(p);
            BuildBenches();
            RebuildLineup();
            RebuildRats();
            RebuildHand();
        }

        public void EndDay()
        {
            Running = false;
            var s = Game.State;
            // Anything still carried is dropped at the bench so it is not lost.
            foreach (var p in Carry) { p.x = R.Range(-4, 4); p.z = BenchZ - R.Range(1.5f, 2.5f); s.groundParts.Add(p); }
            Carry.Clear();
            RebuildHand();
            foreach (var r in rats) if (r.loot != null) ClaimLoot(r, true);
            foreach (var r in rats)
                if (r.part != null) { r.part.x = r.obj.position.x; r.part.z = r.obj.position.z; s.groundParts.Add(r.part); r.part = null; }
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
        }

        Part MakePart(bool nearTomb = true)
        {
            var benches = Game.State.benches.Take(Game.BenchCount).ToList();
            var missing = GameData.Slots.Where(sl => benches.Any(b => !b.Has(sl))).ToList();
            Slot type; int size;
            if (R.Chance(0.06f)) type = Slot.Brain;
            else if (missing.Count > 0 && R.Chance(Game.AttuneBias)) type = R.Pick(missing);
            else type = R.Pick(GameData.Slots);
            var sized = benches.Where(b => b.size > 0).ToList();
            if (sized.Count > 0 && R.Chance(Game.AttuneBias)) size = R.Pick(sized).size;
            else
            {
                int[] w = { 30, 27, 22, 14, 7 }; float r = R.Value * 100; size = 1;
                for (int i = 0; i < 5; i++) { if ((r -= w[i]) < 0) { size = i + 1; break; } }
            }
            var element = Element.None;
            if ((type == Slot.ArmL || type == Slot.ArmR) && R.Chance(Game.ElementChance)) element = R.Pick(GameData.ElementList);
            var p = Game.NewPart(type, size, element);
            p.rot = R.Range(0, 6.28f);
            if (nearTomb) PlaceNear(p);
            return p;
        }

        // Makes sure one full zombie can always be built: for the mannequin closest to done, every slot
        // it still needs has at least one matching part lying around, carried, or being dragged by a rat.
        // Surfaces the missing ones (sized to fit that mannequin) and returns them.
        List<Part> EnsureFullSet()
        {
            var s = Game.State;
            var added = new List<Part>();
            if (tombs.Count == 0) return added;
            Bench best = null; int bestCount = -1;
            for (int i = 0; i < Game.BenchCount; i++)
            {
                int n = GameData.Slots.Count(sl => s.benches[i].Has(sl));
                if (n > bestCount) { bestCount = n; best = s.benches[i]; }
            }
            if (best == null) return added;
            // Count loose parts by kind; a left arm can fill a right arm spot, so arms and legs pool by pair.
            var loose = s.groundParts.Select(p => p.type).Concat(Carry.Select(p => p.type))
                .Concat(rats.Where(r => r.part != null).Select(r => r.part.type)).ToList();
            Slot Kind(Slot sl) => sl == Slot.ArmR ? Slot.ArmL : sl == Slot.LegR ? Slot.LegL : sl;
            var have = loose.GroupBy(Kind).ToDictionary(g => g.Key, g => g.Count());
            foreach (var sl in GameData.Slots)
            {
                if (best.Has(sl)) continue;
                var kind = Kind(sl);
                if (have.TryGetValue(kind, out int n) && n > 0) { have[kind] = n - 1; continue; }
                int size = best.size > 0 ? best.size : UnityEngine.Random.Range(1, 4);
                var p = Game.NewPart(sl, size);
                PlaceNear(p);
                s.groundParts.Add(p);
                added.Add(p);
            }
            return added;
        }

        void PlaceNear(Part p)
        {
            var t = R.Pick(tombs);
            p.x = t.x + R.Range(-0.7f, 0.7f); p.z = t.y - R.Range(0.6f, 2.2f); p.rot = R.Range(0, 6.28f);
        }

        static bool IsHeadBit(Slot t) => t == Slot.Head || t == Slot.Brain || t == Slot.Eyes || t == Slot.Ears || t == Slot.Mouth;

        void AddPartObj(Part p, bool rise = false)
        {
            var g = Look.Group("Part " + p.type, world);
            var m = Look.PartMesh(p.type, p.seed, p.element, false, p.size);
            m.SetParent(g, false);
            m.localScale = Vector3.one * Look.SizeScale(p.size);
            if (!IsHeadBit(p.type)) m.localRotation = Quaternion.Euler(0, 0, 90);
            if (Game.Lvl("lens") > 0) Look.SizeLabel(p.size, g).transform.localPosition = new Vector3(0, 0.6f, 0);
            if (p.element != Element.None)
            {
                var glow = new GameObject("glow").AddComponent<Light>();
                glow.transform.SetParent(g, false);
                glow.transform.localPosition = new Vector3(0, 0.4f, 0);
                glow.type = LightType.Point; glow.color = GameData.Elements[p.element].Color; glow.range = 3; glow.intensity = 1.5f;
            }
            g.localPosition = new Vector3(p.x, rise ? -0.6f : 0.15f, p.z);
            g.localRotation = Quaternion.Euler(0, p.rot * Mathf.Rad2Deg, 0);
            partObjs[p.id] = new PartObj { t = g, p = p, rise = rise };
        }

        void RemovePartObj(Part p)
        {
            if (partObjs.TryGetValue(p.id, out var o)) { Destroy(o.t.gameObject); partObjs.Remove(p.id); }
        }

        void BuildBenches()
        {
            Look.Clear(benchGroup);
            mannequins.Clear();
            var wood = Look.Lit(GameData.Hex("#5a3b22"), null, 0.1f);
            for (int i = 0; i < Game.BenchCount; i++)
            {
                var pos = BenchPos(i);
                var bench = Look.Group("Bench " + (i + 1), benchGroup);
                Look.Prim(PrimitiveType.Cube, wood, bench, new Vector3(0, 0.9f, 0), new Vector3(3, 0.15f, 1.4f), "top");
                foreach (var l in new[] { new Vector2(-1.35f, -0.6f), new Vector2(1.35f, -0.6f), new Vector2(-1.35f, 0.6f), new Vector2(1.35f, 0.6f) })
                    Look.Prim(PrimitiveType.Cube, wood, bench, new Vector3(l.x, 0.45f, l.y), new Vector3(0.15f, 0.9f, 0.15f), "leg");
                bench.localPosition = pos;
                var root = Look.Group("Mannequin " + (i + 1), benchGroup);
                root.localPosition = new Vector3(pos.x, 0.97f, pos.z);
                root.localRotation = Quaternion.Euler(0, 180, 0); // face the player
                root.localScale = Vector3.one * 0.62f;
                mannequins.Add(root);
            }
            RebuildMannequins();
        }

        public void RebuildMannequins()
        {
            for (int i = 0; i < mannequins.Count; i++)
            {
                var root = mannequins[i];
                Look.Clear(root);
                var b = Game.State.benches[i];
                var body = Look.BodyMesh(Look.FromBench(b), b.size > 0 ? b.size : 3, 7 + i);
                body.SetParent(root, false);
                float q = ZombieLogic.BenchQuality(b);
                if (b.size > 0)
                {
                    var l = Look.Label(q < 0.995f ? $"Quality {Mathf.RoundToInt(q * 100)}%" : "Perfect fit", q < 0.995f ? GameData.Hex("#ffd27a") : GameData.Hex("#bbffff"), 1.2f, root);
                    l.transform.localPosition = new Vector3(0, 3.1f, 0);
                }
            }
        }

        public void RebuildLineup()
        {
            Look.Clear(lineup);
            lineupBodies.Clear();
            var zs = Game.State.zombies.Skip(Mathf.Max(0, Game.State.zombies.Count - 16)).ToList();
            for (int i = 0; i < zs.Count; i++)
            {
                var z = zs[i];
                float wide = z.mutations.Contains("fat") ? 1.8f : 1;
                float tall = z.mutations.Contains("tall") ? 1.25f : 1;
                var holder = Look.Group(ZombieLogic.DisplayName(z), lineup);
                var body = Look.BodyMesh(Look.FromZombie(z), 0, z.id * 13, wide);
                body.SetParent(holder, false);
                body.localScale = new Vector3(1, tall, 1);
                int row = i / 8, col = i % 8;
                holder.localPosition = new Vector3(-7 + col * 2, 0, 9 + row * 2.2f);
                holder.localRotation = Quaternion.Euler(0, 180, 0);
                if (!string.IsNullOrEmpty(z.name))
                    Look.Label(z.name, GameData.Hex("#d8ffb0"), 0.9f, holder).transform.localPosition = new Vector3(0, 2.7f * tall, 0);
                lineupBodies.Add((holder, R.Range(0, 6)));
            }
        }

        void RebuildRats()
        {
            foreach (var r in rats) Destroy(r.obj.gameObject);
            rats.Clear();
            for (int i = 0; i < Game.RatCount; i++)
            {
                var look = Look.RatMesh();
                look.transform.SetParent(world, false);
                look.transform.localPosition = new Vector3(RatDrop.x + 1 + R.Range(-0.5f, 0.5f), 0, RatDrop.z + R.Range(-0.5f, 0.5f));
                rats.Add(new RatData { index = i, obj = look.transform, look = look });
            }
            // Rats that went hunting with the horde come back to proudly show off their loot.
            var loot = Game.State.ratLoot;
            Game.State.ratLoot = new List<RatLoot>();
            int shown = Mathf.Min(loot.Count, rats.Count);
            for (int i = 0; i < loot.Count; i++)
            {
                var item = loot[i];
                if (i >= rats.Count) { ApplyLoot(item, null); continue; }
                var r = rats[i];
                r.obj.localPosition = new Vector3((i - (shown - 1) / 2f) * 1.1f, 0, -1);
                r.loot = item; r.state = "show";
                var disp = Look.Group("Loot", r.obj);
                if (item.kind == "gold")
                {
                    var coin = Look.Prim(PrimitiveType.Cylinder, Look.Lit(GameData.Hex("#ffd34d"), GameData.Hex("#6a4a00"), 0.7f, 0.8f), disp, Vector3.zero, new Vector3(0.24f, 0.015f, 0.24f), "coin");
                    coin.transform.localRotation = Quaternion.Euler(90, 0, 0);
                    Look.Label($"+{item.amount}g", GameData.Hex("#ffd34d"), 0.8f, disp).transform.localPosition = new Vector3(0, 0.3f, 0);
                }
                else
                {
                    var m = Look.PartMesh(item.part.type, item.part.seed, item.part.element, false, item.part.size);
                    m.SetParent(disp, false);
                    m.localScale = Vector3.one * Look.SizeScale(item.part.size) * 0.4f;
                }
                disp.localPosition = new Vector3(0, 0.62f, 0.15f);
                r.disp = disp;
            }
        }

        void ApplyLoot(RatLoot item, RatData r)
        {
            if (item.kind == "gold")
            {
                Game.AddGold(item.amount);
                hooks.Toast($"The rat proudly drops {item.amount} gold at your feet!");
                Sfx.Play("coin");
            }
            else
            {
                var p = item.part;
                var pos = r != null ? r.obj.position : cam.transform.position;
                p.x = pos.x + R.Range(-0.3f, 0.3f); p.z = pos.z - R.Range(0.4f, 0.8f); p.rot = R.Range(0, 6.28f);
                Game.State.groundParts.Add(p);
                if (Running) AddPartObj(p);
                hooks.Toast("The rat proudly presents a body part!");
            }
        }

        void ClaimLoot(RatData r, bool silent)
        {
            var item = r.loot; if (item == null) return;
            r.loot = null;
            if (r.disp) { Destroy(r.disp.gameObject); r.disp = null; }
            if (r.state == "show") r.state = "seek";
            if (silent)
            {
                if (item.kind == "gold") Game.AddGold(item.amount);
                else { item.part.x = r.obj.position.x; item.part.z = r.obj.position.z; Game.State.groundParts.Add(item.part); }
            }
            else ApplyLoot(item, r);
        }

        void RebuildHand()
        {
            Look.Clear(hand);
            for (int i = 0; i < Carry.Count; i++)
            {
                var p = Carry[i];
                var m = Look.PartMesh(p.type, p.seed, p.element, false, p.size);
                m.SetParent(hand, false);
                m.localScale = Vector3.one * Look.SizeScale(p.size) * 0.35f;
                m.localPosition = new Vector3(-i * 0.12f, i * 0.08f, 0);
            }
        }

        // ---------- interaction ----------
        enum TargetKind { None, Bench, Part, Rat }
        struct Target { public TargetKind kind; public int bench; public PartObj part; public RatData rat; }

        Target LookTarget()
        {
            var c = cam.transform.position;
            var dir = cam.transform.forward;
            var best = new Target(); float bestScore = float.NegativeInfinity;
            void Consider(Target t, Vector3 pos, float reach, float minCos)
            {
                var v = pos - c; float d = v.magnitude;
                if (d > reach) return;
                float cos = Vector3.Dot(v.normalized, dir);
                if (cos < minCos) return;
                float score = cos * 2 - d * 0.1f;
                if (score > bestScore) { bestScore = score; best = t; }
            }
            for (int i = 0; i < Game.BenchCount; i++) { var bp = BenchPos(i); Consider(new Target { kind = TargetKind.Bench, bench = i }, new Vector3(bp.x, 1.2f, bp.z), 3.4f, 0.8f); }
            foreach (var o in partObjs.Values) if (!o.rise) Consider(new Target { kind = TargetKind.Part, part = o }, o.t.position, Reach, 0.9f);
            foreach (var r in rats) Consider(new Target { kind = TargetKind.Rat, rat = r }, new Vector3(r.obj.position.x, 0.25f, r.obj.position.z), Reach, 0.92f);
            return best;
        }

        void Interact()
        {
            var t = LookTarget();
            switch (t.kind)
            {
                case TargetKind.Part: PickUp(t.part.p); break;
                case TargetKind.Rat: PetRat(t.rat); break;
                case TargetKind.Bench:
                    if (Carry.Count > 0) Deposit(t.bench);
                    else if (!BenchFull(t.bench)) hooks.Toast("The mannequin is waiting for body parts.");
                    break; // a full bench is stitched in Tick while E is held
            }
        }

        void PickUp(Part p)
        {
            if (Carry.Count >= Game.CarryCapacity)
            {
                hooks.Toast($"Your hands are full ({Game.CarryCapacity}). Bring parts to the bench or drop one with Q.");
                Sfx.Play("wrong");
                return;
            }
            Carry.Add(p);
            Game.State.groundParts.RemoveAll(g => g.id == p.id);
            RemovePartObj(p);
            foreach (var r in rats) if (r.target == p) { r.target = null; r.state = "seek"; }
            RebuildHand();
            Sfx.Play("pickup");
        }

        void DropPart()
        {
            if (Carry.Count == 0) return;
            var p = Carry[Carry.Count - 1];
            Carry.RemoveAt(Carry.Count - 1);
            var dir = new Vector3(Mathf.Sin(yaw), 0, Mathf.Cos(yaw)) * 1.2f;
            p.x = cam.transform.position.x + dir.x; p.z = cam.transform.position.z + dir.z;
            Game.State.groundParts.Add(p);
            AddPartObj(p);
            RebuildHand();
            Sfx.Play("drop");
        }

        static string FitReason(Part p, Bench b)
        {
            if (p.type == Slot.Brain) return b.Has(Slot.Brain) ? "This mannequin already has a brain." : null;
            // A zombie gets at most 2 arms, 2 legs and one of every other part.
            // An arm or leg can take the other side's spot (two left arms...), see SlotFor.
            var opp = GameData.Opposite(p.type);
            if (opp.HasValue)
            {
                if (!b.Has(p.type) || !b.Has(opp.Value)) return null;
                return $"This mannequin already has two {(p.type == Slot.ArmL || p.type == Slot.ArmR ? "arms" : "legs")}.";
            }
            if (b.Has(p.type)) return $"This mannequin already has {Article(p.type)}{GameData.Parts[p.type].Name.ToLower()}.";
            return null;
        }

        static string Article(Slot s) => s == Slot.Ears || s == Slot.Eyes ? "" : "a ";

        static bool AnyBenchFits(Part p)
        {
            for (int i = 0; i < Game.BenchCount; i++) if (FitReason(p, Game.State.benches[i]) == null) return true;
            return false;
        }

        void Deposit(int i)
        {
            var b = Game.State.benches[i];
            int placed = 0; string reason = null, wrongMsg = null;
            var keep = new List<Part>();
            foreach (var p in Carry)
            {
                var r = FitReason(p, b);
                if (r != null) { keep.Add(p); reason = r; continue; }
                if (p.type == Slot.Torso || (b.size == 0 && p.type != Slot.Brain)) b.size = p.size;
                var slot = b.Has(p.type) ? GameData.Opposite(p.type).Value : p.type;
                bool wrong = slot != p.type;
                b.parts[(int)slot] = new BenchPart { size = p.size, element = p.element, seed = p.seed, wrongSide = wrong };
                if (wrong) wrongMsg = $"Two {GameData.Parts[p.type].Name.ToLower()}s? It will be clumsy and weaker, but it can still fight.";
                placed++;
            }
            Carry.Clear(); Carry.AddRange(keep);
            RebuildHand();
            if (placed > 0) { RebuildMannequins(); Sfx.Play("deposit"); }
            if (wrongMsg != null) hooks.Toast(wrongMsg);
            if (reason != null) { hooks.Toast(reason); if (placed == 0) Sfx.Play("wrong"); }
            if (BenchFull(i) && placed > 0)
            {
                float q = ZombieLogic.BenchQuality(b);
                hooks.Toast(q < 0.995f
                    ? $"All parts in place. Mismatched sizes make it {Mathf.RoundToInt((1 - q) * 100)}% weaker. Hold E to stitch it anyway."
                    : "A perfect fit! Hold E at the bench to stitch and zap it to life.");
            }
        }

        void ClearBench()
        {
            var t = LookTarget();
            if (t.kind != TargetKind.Bench) return;
            int i = t.bench;
            var b = Game.State.benches[i]; var bp0 = BenchPos(i);
            if (b.Count == 0) return;
            for (int k = 0; k < GameData.SlotCount; k++)
            {
                var bp = b.parts[k];
                if (bp.size == 0) continue;
                var p = new Part { id = Game.State.nextPartId++, type = GameData.PartTypeOf((Slot)k, bp.wrongSide), size = bp.size, element = bp.element, seed = bp.seed, x = bp0.x + R.Range(-1.5f, 1.5f), z = bp0.z - R.Range(1.3f, 2.6f), rot = R.Range(0, 6.28f) };
                Game.State.groundParts.Add(p); AddPartObj(p);
            }
            Game.State.benches[i] = new Bench();
            RebuildMannequins();
            Sfx.Play("drop");
            hooks.Toast("You pulled every part off the mannequin.");
        }

        public bool BenchFull(int i) => GameData.Slots.All(s => Game.State.benches[i].Has(s));

        void CompleteStitch(int i)
        {
            StitchProgress = 0;
            var bp0 = BenchPos(i);
            flash = 1;
            Sfx.Play("zap");
            Sfx.PlayDelayed("groan", 0.5f);
            var pts = new List<Vector3>();
            float x = bp0.x + 1.8f, z = bp0.z + 0.8f;
            pts.Add(new Vector3(x, 25, z));
            for (int k = 0; k < 10; k++) pts.Add(new Vector3(x + R.Range(-1, 1), 25 - k * 2.2f, z + R.Range(-1, 1)));
            pts.Add(new Vector3(bp0.x, 1.8f, bp0.z));
            bolt.positionCount = pts.Count;
            bolt.SetPositions(pts.ToArray());
            bolt.enabled = true;
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            hooks.OnStitched(i);
        }

        void PetRat(RatData r)
        {
            if (r.happy > 0 && r.pets > 4) return;
            r.happy = 20; r.pets++;
            Sfx.Play("squeak");
            for (int i = 0; i < 3; i++)
            {
                var h = Look.Label("\u2665", GameData.Hex("#ff6b9a"), 0.8f, r.obj);
                h.transform.localPosition = new Vector3(R.Range(-0.2f, 0.2f), 0.6f, R.Range(-0.2f, 0.2f));
                r.hearts.Add((h, 1.2f + i * 0.2f));
            }
            if (r.state == "wait") r.wait = 0;
            if (r.loot != null) ClaimLoot(r, false);
            else hooks.Toast("The rat squeaks happily. It runs faster for a while!");
        }

        // ---------- simulation ----------
        public void Tick(float dt, bool acceptInput)
        {
            float t = Time.time;
            if (Running && !Paused)
            {
                TimeLeft -= dt;
                bool locked = Cursor.lockState == CursorLockMode.Locked;
                if (acceptInput && locked)
                {
                    var md = Inp.MouseDelta;
                    float k = 0.0022f * Game.Settings.sensitivity;
                    yaw += md.x * k;
                    pitch += md.y * k * (Game.Settings.invertY ? -1 : 1);
                    pitch = Mathf.Clamp(pitch, -1.4f, 1.4f);
                }
                if (acceptInput) MovePlayer(dt);
                cam.transform.rotation = Quaternion.Euler(-pitch * Mathf.Rad2Deg, yaw * Mathf.Rad2Deg, 0);

                bool click = locked && Time.frameCount != IgnoreClickFrame;
                bool ePressed = acceptInput && (Inp.Down(K.E) || (click && Inp.LeftDown));
                bool eHeld = acceptInput && (Inp.Held(K.E) || (click && Inp.LeftHeld));
                if (!eHeld) stitchLatch = false;
                if (ePressed) Interact();
                if (acceptInput && Inp.Down(K.Q)) DropPart();
                if (acceptInput && Inp.Down(K.R)) ClearBench();

                spawnTimer += dt;
                if (spawnTimer >= Game.SpawnInterval)
                {
                    spawnTimer = 0;
                    if (Game.State.groundParts.Count < MaxGround) { var p = MakePart(); Game.State.groundParts.Add(p); AddPartObj(p, true); }
                    foreach (var p in EnsureFullSet()) AddPartObj(p, true);
                }
                UpdateRats(dt, t);

                // stitching
                var target = LookTarget();
                if (eHeld && !stitchLatch && target.kind == TargetKind.Bench && BenchFull(target.bench) && Carry.Count == 0)
                {
                    StitchProgress += dt / Game.StitchTime;
                    if (StitchProgress >= 1) { stitchLatch = true; CompleteStitch(target.bench); }
                }
                else StitchProgress = Mathf.Max(0, StitchProgress - dt);
                Tip = TipFor(target);
                if (TimeLeft <= 0) { TimeLeft = 0; hooks.OnDayEnd(); }
            }

            // animations
            foreach (var o in partObjs.Values)
            {
                if (!o.rise) continue;
                var pos = o.t.localPosition; pos.y += dt * 1.2f;
                if (pos.y >= 0.15f) { pos.y = 0.15f; o.rise = false; }
                o.t.localPosition = pos;
            }
            foreach (var (b, phase) in lineupBodies)
                if (b) b.localRotation = Quaternion.Euler(0, 180, Mathf.Sin(t * 1.3f + phase) * 0.05f * Mathf.Rad2Deg);
            if (flash > 0)
            {
                flash = Mathf.Max(0, flash - dt * 1.5f);
                zapLight.intensity = flash * 8 * (R.Chance(0.5f) ? 1 : 0.3f);
                bolt.enabled = flash > 0.4f;
            }
            // sky: the day dims to dusk as time runs out
            float f = Running ? Mathf.Max(0, TimeLeft / GameData.DaySeconds) : 1;
            var sky = Color.Lerp(GameData.Hex("#0b1020"), GameData.Hex("#2a3550"), f * 0.8f);
            sky = Color.Lerp(sky, GameData.Hex("#40203a"), (1 - f) * 0.4f);
            cam.backgroundColor = sky; RenderSettings.fogColor = sky;
            lantern.intensity = 2 + Mathf.Sin(t * 9) * 0.19f + R.Value * 0.12f;
            hand.localPosition = new Vector3(0.35f, -0.32f + Mathf.Sin(t * 2) * 0.01f, 0.6f);
        }

        void MovePlayer(float dt)
        {
            float fwd = (Inp.Held(K.W) || Inp.Held(K.Up) ? 1 : 0) - (Inp.Held(K.S) || Inp.Held(K.Down) ? 1 : 0);
            float side = (Inp.Held(K.D) || Inp.Held(K.Right) ? 1 : 0) - (Inp.Held(K.A) || Inp.Held(K.Left) ? 1 : 0);
            float speed = Game.WalkSpeed * (Inp.Held(K.Shift) ? 1.35f : 1);
            var forward = new Vector3(Mathf.Sin(yaw), 0, Mathf.Cos(yaw));
            var right = new Vector3(Mathf.Cos(yaw), 0, -Mathf.Sin(yaw));
            var move = forward * fwd + right * side;
            var p = cam.transform.position;
            if (move.sqrMagnitude > 0)
            {
                p += move.normalized * speed * dt;
                p.y = 1.7f + Mathf.Abs(Mathf.Sin(Time.time * 6.25f)) * 0.05f;
            }
            p.x = Mathf.Clamp(p.x, -Bounds, Bounds);
            p.z = Mathf.Clamp(p.z, -Bounds, Bounds);
            // bench collision (box)
            for (int i = 0; i < Game.BenchCount; i++)
            {
                var bc = BenchPos(i); float bx = p.x - bc.x, bz = p.z - bc.z;
                if (Mathf.Abs(bx) < 1.9f && Mathf.Abs(bz) < 1.1f)
                {
                    if (1.9f - Mathf.Abs(bx) < 1.1f - Mathf.Abs(bz)) p.x = bc.x + (bx >= 0 ? 1 : -1) * 1.9f;
                    else p.z = bc.z + (bz >= 0 ? 1 : -1) * 1.1f;
                }
            }
            foreach (var t in tombs)
            {
                float dx = p.x - t.x, dz = p.z - t.y, d = Mathf.Sqrt(dx * dx + dz * dz);
                if (d < 0.65f && d > 0) { p.x = t.x + dx / d * 0.65f; p.z = t.y + dz / d * 0.65f; }
            }
            cam.transform.position = p;
        }

        void UpdateRats(float dt, float t)
        {
            var claimed = new HashSet<int>(rats.Where(r => r.target != null).Select(r => r.target.id));
            var s = Game.State;
            foreach (var r in rats)
            {
                var o = r.obj;
                if (r.happy > 0) r.happy -= dt;
                float spd = Game.RatSpeed * (r.happy > 0 ? 1.5f : 1);
                Vector3? goal = null; float wiggle = 6;
                var cp = cam.transform.position;
                if (r.state == "seek")
                {
                    if (r.target == null || !partObjs.ContainsKey(r.target.id))
                    {
                        // prefer parts that fit a mannequin, far from the bench
                        Part best = null; float bestD = float.PositiveInfinity;
                        foreach (var p in s.groundParts)
                        {
                            if (claimed.Contains(p.id) || !partObjs.ContainsKey(p.id)) continue;
                            if (Mathf.Abs(p.x) < Game.BenchCount * 2.4f + 2 && Mathf.Abs(p.z - BenchZ) < 5) continue;
                            float d = new Vector2(p.x - o.position.x, p.z - o.position.z).magnitude;
                            if (AnyBenchFits(p)) d *= 0.4f;
                            if (d < bestD) { bestD = d; best = p; }
                        }
                        r.target = best;
                        if (best != null) claimed.Add(best.id);
                    }
                    if (r.target != null)
                    {
                        goal = new Vector3(r.target.x, 0, r.target.z);
                        if (Flat(o.position, goal.Value) < 0.4f)
                        {
                            var p = r.target;
                            s.groundParts.RemoveAll(g => g.id == p.id);
                            var po = partObjs[p.id];
                            partObjs.Remove(p.id);
                            po.t.SetParent(o, false);
                            po.t.localPosition = new Vector3(0, 0.1f, -0.5f);
                            po.t.localRotation = Quaternion.identity;
                            po.t.localScale = Vector3.one * 0.7f;
                            r.carried = po.t; r.part = p; r.target = null; r.state = "drag";
                        }
                    }
                    else
                    {
                        if (!r.wander.HasValue || Flat(o.position, r.wander.Value) < 0.5f)
                            r.wander = new Vector3(RatDrop.x + R.Range(-4, 4), 0, RatDrop.z + R.Range(-4, 4));
                        goal = r.wander;
                    }
                }
                else if (r.state == "drag")
                {
                    wiggle = 14;
                    goal = RatDrop + new Vector3(Mathf.Sin(r.index * 2.3f) * 1.2f, 0, Mathf.Cos(r.index * 2.3f) * 1.2f);
                    if (Flat(o.position, goal.Value) < 0.4f)
                    {
                        var p = r.part;
                        if (r.carried) Destroy(r.carried.gameObject);
                        r.carried = null; r.part = null;
                        p.x = o.position.x + R.Range(-0.4f, 0.4f); p.z = o.position.z - R.Range(0.2f, 0.6f); p.rot = R.Range(0, 6.28f);
                        s.groundParts.Add(p); AddPartObj(p);
                        r.state = "wait"; r.wait = 2.5f;
                    }
                }
                else if (r.state == "show")
                {
                    wiggle = 20;
                    o.rotation = Quaternion.Euler(0, Mathf.Atan2(cp.x - o.position.x, cp.z - o.position.z) * Mathf.Rad2Deg, 0);
                }
                else if (r.state == "wait")
                {
                    wiggle = 20;
                    r.wait -= dt;
                    // look at the player hopefully
                    o.rotation = Quaternion.Euler(0, Mathf.Atan2(cp.x - o.position.x, cp.z - o.position.z) * Mathf.Rad2Deg, 0);
                    if (r.wait <= 0) r.state = "seek";
                }
                if (goal.HasValue)
                {
                    var g = goal.Value;
                    float dx = g.x - o.position.x, dz = g.z - o.position.z, d = Mathf.Sqrt(dx * dx + dz * dz);
                    var pos = o.position;
                    if (d > 0.05f)
                    {
                        float step = Mathf.Min(d, spd * dt * (r.state == "drag" ? 0.7f : 1));
                        pos.x += dx / d * step; pos.z += dz / d * step;
                        o.rotation = Quaternion.Euler(0, Mathf.Atan2(dx, dz) * Mathf.Rad2Deg, 0);
                    }
                    pos.y = Mathf.Abs(Mathf.Sin(t * 14 + r.index)) * 0.04f;
                    o.position = pos;
                }
                // tail wiggle
                var seg = r.look.tail; int i = 0;
                while (seg)
                {
                    seg.localRotation = Quaternion.Euler(0, Mathf.Sin(t * wiggle + i * 0.8f) * 0.35f * Mathf.Rad2Deg, 0);
                    Transform next = null;
                    foreach (Transform c in seg) if (c.name.StartsWith("seg")) next = c;
                    seg = next; i++;
                }
                // hearts float up and fade
                for (int h = r.hearts.Count - 1; h >= 0; h--)
                {
                    var (tm, life) = r.hearts[h];
                    life -= dt;
                    if (life <= 0 || !tm) { if (tm) Destroy(tm.gameObject); r.hearts.RemoveAt(h); continue; }
                    tm.transform.localPosition += Vector3.up * dt * 0.6f;
                    var c = tm.color; c.a = Mathf.Clamp01(life); tm.color = c;
                    r.hearts[h] = (tm, life);
                }
            }
        }

        static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

        string TipFor(Target target)
        {
            switch (target.kind)
            {
                case TargetKind.Part:
                {
                    var p = target.part.p;
                    string sz = Game.Lvl("lens") > 0 ? $"{GameData.SizeNames[p.size]} ({p.size})" : "size unknown";
                    string el = p.element != Element.None ? GameData.Elements[p.element].Name + " " : "";
                    bool full = !AnyBenchFits(p);
                    return $"[E] Pick up {el}{GameData.Parts[p.type].Name}, {sz}{(full ? "  (every mannequin has this slot filled)" : "")}";
                }
                case TargetKind.Rat: return "[E] Pet the rat";
                case TargetKind.Bench:
                {
                    var bb = Game.State.benches[target.bench];
                    if (Carry.Count > 0) return "[E] Place parts on this mannequin";
                    if (BenchFull(target.bench)) return $"[Hold E] Stitch it (quality {Mathf.RoundToInt(ZombieLogic.BenchQuality(bb) * 100)}%)";
                    return bb.Count > 0 ? "[R] Pull all parts off this mannequin" : "Mannequin: bring it any body parts";
                }
            }
            return "";
        }

        public void SetVisible(bool on)
        {
            world.gameObject.SetActive(on);
            cam.enabled = on;
        }
    }
}
