// Zombie creation and stat calculation. Ported from src/zombie.js.
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace EinsteinFrank
{
    public struct ElementHit { public Element type; public float power; }

    public class ZStats
    {
        public int hp; public float atk; public int speed;
        public float crit, dodge, defense, range;
        public bool taunt, heals;
        public float intel;
        public float lifesteal, thorns, goldMult = 1, critMult = 2; // from part affixes
        public List<ElementHit> elements = new List<ElementHit>();
    }

    public static class ZombieLogic
    {
        // Sizes for every body slot (0 = missing), indexed by Slot.
        public static List<string> DetectMutations(int[] sz)
        {
            float T = sz[(int)Slot.Torso];
            float legs = (sz[(int)Slot.LegL] + sz[(int)Slot.LegR]) / 2f;
            float arms = (sz[(int)Slot.ArmL] + sz[(int)Slot.ArmR]) / 2f;
            var o = new List<string>();
            if (legs >= T + 1) o.Add("tall");
            if (legs <= T - 1) o.Add("stubby");
            if (T >= Mathf.Max(arms, legs) + 1) o.Add("fat");
            if (arms >= T + 1) o.Add("brute");
            if (sz[(int)Slot.Head] >= T + 1) o.Add("bobble");
            if (Mathf.Abs(sz[(int)Slot.LegL] - sz[(int)Slot.LegR]) >= 1 || Mathf.Abs(sz[(int)Slot.ArmL] - sz[(int)Slot.ArmR]) >= 1) o.Add("lopsided");
            return o;
        }

        // Mismatched sizes make a clumsy, weaker zombie. Quality scales every stat.
        public static float QualityOf(int[] sizes, int wrongSides = 0)
        {
            int t = sizes[(int)Slot.Torso];
            float diff = 0; int extras = 0;
            foreach (var k in GameData.Slots) diff += Mathf.Abs(sizes[(int)k] - t);
            foreach (var k in GameData.ExtraSlots) if (sizes[(int)k] > 0) { diff += Mathf.Abs(sizes[(int)k] - t); extras++; }
            return Mathf.Max(0.35f, 1 - Game.MismatchPenalty * diff - 0.15f * extras - GameData.WrongSidePenalty * wrongSides);
        }

        public static float BenchQuality(Bench b)
        {
            if (b.size == 0) return 1;
            var sizes = new int[GameData.SlotCount];
            foreach (var k in GameData.Slots) sizes[(int)k] = b.Has(k) ? b.Get(k).size : b.size;
            foreach (var k in GameData.ExtraSlots) if (b.Has(k)) sizes[(int)k] = b.Get(k).size;
            return QualityOf(sizes, b.parts.Count(p => p.size > 0 && p.wrongSide));
        }

        public static Zombie Create(Bench b, string name, string cls)
        {
            var parts = new ZPart[GameData.SlotCount];
            var sizes = new int[GameData.SlotCount];
            for (int i = 0; i < GameData.SlotCount; i++)
            {
                parts[i] = new ZPart();
                if ((Slot)i == Slot.Brain) continue;
                var p = b.parts[i];
                if (p.size > 0) { parts[i] = new ZPart { size = p.size, element = p.element, level = 0, wrongSide = p.wrongSide, rarity = p.rarity, affixes = new List<string>(p.affixes ?? new List<string>()) }; sizes[i] = p.size; }
            }
            var brain = b.Has(Slot.Brain) ? new ZPart { size = b.Get(Slot.Brain).size } : new ZPart();
            var z = new Zombie
            {
                id = Game.State.nextZombieId++,
                name = Trim(name),
                cls = string.IsNullOrEmpty(cls) ? "brawler" : cls,
                parts = parts,
                brain = brain,
                mutations = DetectMutations(sizes),
                quality = QualityOf(sizes, parts.Count(p => p.size > 0 && p.wrongSide)),
                passives = new List<string> { R.Pick(GameData.Passives).Id },
                level = 1,
                born = Game.State.day,
            };
            return z;
        }

        public static string Trim(string name)
        {
            name = (name ?? "").Trim();
            return name.Length > 20 ? name.Substring(0, 20) : name;
        }

        public static string RandomName() => R.Pick(GameData.Names);

        public static float Intelligence(Zombie z) => z.HasBrain ? 8 * z.brain.size + 12 * z.brain.level : 0;
        public static float RefuseChance(Zombie z) => Mathf.Clamp((Intelligence(z) - 25) / 150f, 0, 0.5f);
        public static float DesertChance(Zombie z)
        {
            float i = Intelligence(z);
            return i >= 90 ? Mathf.Min(0.4f, (i - 80) / 300f) : 0;
        }

        // Brainless zombies always march in formation; the smarter the brain, the likelier it does its own thing.
        public static float FormationRefuseChance(Zombie z) => z.HasBrain ? Mathf.Clamp(0.25f + Intelligence(z) / 200f, 0.25f, 0.9f) : 0;

        // Every body part is Uncommon or better.
        public static bool IsGleaming(Zombie z) => z.BodySlots().Any() && z.BodySlots().All(k => z.P(k).rarity > 0);

        // A veteran's body part gets one rarity step better and gains a new affix. Returns the slot, or null if nothing could improve.
        public static Slot? UpgradeRandomPart(Zombie z)
        {
            var slots = z.BodySlots().Where(k => z.P(k).rarity < 4).ToList();
            if (slots.Count == 0) return null;
            var slot = R.Pick(slots);
            var p = z.P(slot);
            p.rarity++;
            p.affixes ??= new List<string>();
            var fresh = GameData.Affixes.Select(a => a.Id).Where(a => !p.affixes.Contains(a)).ToList();
            if (fresh.Count > 0) p.affixes.Add(R.Pick(fresh));
            return slot;
        }

        public static int XpToLevel(Zombie z) => 2 + z.level * 2;

        public static bool IsMatching(Zombie z)
        {
            int s = z.P(Slot.Torso).size;
            return z.BodySlots().All(k => z.P(k).size == s);
        }

        public static ZStats Stats(Zombie z)
        {
            float p(Slot k) => z.Has(k) ? z.P(k).size * (1 + 0.25f * z.P(k).level) : 0;
            float hp = 4 * p(Slot.LegL) + 4 * p(Slot.LegR) + 14 * p(Slot.Torso) + 5 * p(Slot.Head);
            float atk = 2.5f * p(Slot.ArmL) + 2.5f * p(Slot.ArmR) + 1.5f * p(Slot.Mouth);
            float speed = 30 + 5 * (p(Slot.LegL) + p(Slot.LegR)) / 2;
            int extras = 0;
            // Extra limbs help a little but make the zombie clumsy (see QualityOf for the extra penalty).
            foreach (var k in new[] { Slot.ArmL2, Slot.ArmR2 }) if (z.Has(k)) { atk += 1.0f * p(k); extras++; }
            foreach (var k in new[] { Slot.LegL2, Slot.LegR2 }) if (z.Has(k)) { hp += 1.6f * p(k); extras++; }
            speed *= Mathf.Pow(0.92f, extras);
            // Two arms or two legs from the same side: clumsy, but they still fight.
            int wrongArms = 0, wrongLegs = 0;
            foreach (var k in new[] { Slot.ArmL, Slot.ArmR }) if (z.Has(k) && z.P(k).wrongSide) wrongArms++;
            foreach (var k in new[] { Slot.LegL, Slot.LegR }) if (z.Has(k) && z.P(k).wrongSide) wrongLegs++;
            atk *= Mathf.Pow(0.9f, wrongArms);
            speed *= Mathf.Pow(0.85f, wrongLegs);
            float crit = 0.03f * p(Slot.Eyes);
            float dodge = 0.015f * p(Slot.Ears);
            float defense = 0;
            float intel = Intelligence(z);
            float brainMult = 1 + intel / 100f;
            hp *= brainMult; atk *= brainMult;

            var c = GameData.ClassById(z.cls);
            hp *= c.Hp; atk *= c.Atk;
            var m = z.mutations;
            if (m.Contains("tall")) speed *= 1.5f;
            if (m.Contains("fat")) hp *= 2;
            if (m.Contains("brute")) atk *= 1.5f;
            if (m.Contains("bobble")) crit += 0.15f;
            if (m.Contains("lopsided")) { speed *= 0.85f; atk *= 1.25f; }
            if (m.Contains("stubby")) { speed *= 0.75f; defense += 0.2f; }

            var pas = z.passives;
            if (pas.Contains("ferocious")) atk *= 1.1f;
            if (pas.Contains("thickhide")) defense += 0.1f;
            if (pas.Contains("stride")) speed *= 1.15f;
            if (pas.Contains("matching") && IsMatching(z)) { hp *= 1.15f; atk *= 1.15f; speed *= 1.15f; }
            if (IsGleaming(z)) { hp *= 1.2f; atk *= 1.2f; speed *= 1.1f; }

            // affixes: one per rarity level on each part; they stack across the body
            float lifesteal = 0, thorns = 0, goldMult = 1, critMult = 2;
            foreach (var k in z.BodySlots())
                foreach (var af in z.P(k).affixes ?? new List<string>())
                    switch (af)
                    {
                        case "sturdy": hp *= 1.08f; break;
                        case "vicious": atk *= 1.08f; break;
                        case "swift": speed *= 1.06f; break;
                        case "keen": crit += 0.04f; break;
                        case "nimble": dodge += 0.03f; break;
                        case "plated": defense += 0.04f; break;
                        case "leeching": lifesteal += 0.04f; break;
                        case "thorned": thorns += 0.1f; break;
                        case "gilded": goldMult += 0.1f; break;
                        case "brutal": critMult += 0.25f; break;
                    }

            float q = z.quality <= 0 ? 1 : z.quality;
            hp *= q; atk *= q; speed *= 0.5f + 0.5f * q;
            float levelMult = 1 + 0.1f * (z.level - 1);
            hp *= levelMult * (1 + 0.1f * Game.Lvl("hp")) * Game.StatMult;
            atk *= levelMult * (1 + 0.1f * Game.Lvl("atk")) * Game.StatMult;

            var s = new ZStats
            {
                hp = Mathf.RoundToInt(hp), atk = Mathf.Round(atk * 10) / 10f, speed = Mathf.RoundToInt(speed),
                crit = Mathf.Min(0.75f, crit), dodge = Mathf.Min(0.5f, dodge), defense = Mathf.Min(0.6f, defense),
                range = c.Range, taunt = c.Taunt || m.Contains("fat"), heals = c.Heals, intel = intel,
                lifesteal = lifesteal, thorns = thorns, goldMult = goldMult, critMult = critMult,
            };
            foreach (var k in new[] { Slot.ArmL, Slot.ArmR, Slot.ArmL2, Slot.ArmR2 })
                if (z.Has(k) && z.P(k).element != Element.None) s.elements.Add(new ElementHit { type = z.P(k).element, power = p(k) });
            return s;
        }

        public static Slot LooseType(Zombie z, Slot s) => GameData.PartTypeOf(s, z.P(s).wrongSide);

        public static double PartUpgradeCost(Zombie z, Slot slot)
        {
            var part = slot == Slot.Brain ? z.brain : z.P(slot);
            return System.Math.Ceiling(25 * part.size * System.Math.Pow(part.level + 1, 2.2));
        }

        public static string DisplayName(Zombie z) => string.IsNullOrEmpty(z.name) ? $"Nameless #{z.id}" : z.name;
    }
}
