// Static game data: body parts, upgrades, passives, humans, areas, abilities.
// Ported from src/data.js. Balance numbers are identical to the web version.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace EinsteinFrank
{
    public enum Slot { Head, Ears, Eyes, Mouth, Torso, ArmL, ArmR, LegL, LegR, Brain, ArmL2, ArmR2, LegL2, LegR2 }

    public enum Element { None, Fire, Ice, Poison }

    public class PartInfo { public string Name; public string Group; public PartInfo(string n, string g) { Name = n; Group = g; } }

    public class ElementInfo { public string Name, Desc; public Color Color; }

    public class ClassInfo
    {
        public string Id, Name, Desc; public float Hp, Atk, Range; public bool Taunt, Heals;
    }

    public class NamedDesc { public string Id, Name, Desc; public NamedDesc(string id, string n, string d) { Id = id; Name = n; Desc = d; } }

    public class HumanInfo
    {
        public string Id, Name; public float Hp, Atk, Range, Speed, Gold; public Color Color; public bool Flees;
    }

    public class AreaInfo
    {
        public string Id, Name; public double Cost; public Color Ground; public (string kind, int n)[] Mix;
    }

    public class AbilityInfo
    {
        public string Id, Name, Key, Desc; public float Cd, Radius; public bool Targeted;
    }

    public class UpgradeInfo
    {
        public string Id, Cat, Name; public int Max; public Func<int, double> Cost; public Func<int, string> Desc;
    }

    public class AffixInfo { public string Id, Name, Desc; }

    public class FormationInfo { public string Id, Name, Desc; }

    public static class GameData
    {
        public const float DaySeconds = 60f;
        public const float HuntSeconds = 60f;

        // The nine slots every zombie needs.
        public static readonly Slot[] Slots = { Slot.Head, Slot.Ears, Slot.Eyes, Slot.Mouth, Slot.Torso, Slot.ArmL, Slot.ArmR, Slot.LegL, Slot.LegR };
        // Optional second limbs on the same side: clumsy and weaker, but they still hunt.
        public static readonly Slot[] ExtraSlots = { Slot.ArmL2, Slot.ArmR2, Slot.LegL2, Slot.LegR2 };
        public const int SlotCount = 14;

        public static Slot BaseType(Slot s)
        {
            switch (s)
            {
                case Slot.ArmL2: return Slot.ArmL;
                case Slot.ArmR2: return Slot.ArmR;
                case Slot.LegL2: return Slot.LegL;
                case Slot.LegR2: return Slot.LegR;
                default: return s;
            }
        }

        // Returns the extra slot for a limb, or null if the slot has none.
        public static Slot? ExtraOf(Slot s)
        {
            switch (s)
            {
                case Slot.ArmL: return Slot.ArmL2;
                case Slot.ArmR: return Slot.ArmR2;
                case Slot.LegL: return Slot.LegL2;
                case Slot.LegR: return Slot.LegR2;
                default: return null;
            }
        }

        public static bool IsExtra(Slot s) => s >= Slot.ArmL2;

        // The limb slot on the other side of the body, or null for non-limbs.
        public static Slot? Opposite(Slot s)
        {
            switch (s)
            {
                case Slot.ArmL: return Slot.ArmR;
                case Slot.ArmR: return Slot.ArmL;
                case Slot.LegL: return Slot.LegR;
                case Slot.LegR: return Slot.LegL;
                default: return null;
            }
        }

        // What kind of loose part a filled slot turns back into (a left arm stitched on the right is still a left arm).
        public static Slot PartTypeOf(Slot slot, bool wrongSide)
        {
            var b = BaseType(slot);
            return wrongSide && Opposite(b).HasValue ? Opposite(b).Value : b;
        }

        // Quality lost for each limb stitched on the wrong side (two left arms, two right legs...).
        public const float WrongSidePenalty = 0.12f;

        public static readonly Dictionary<Slot, PartInfo> Parts = new Dictionary<Slot, PartInfo>
        {
            { Slot.Head, new PartInfo("Head", "head") },
            { Slot.Ears, new PartInfo("Ears", "head") },
            { Slot.Eyes, new PartInfo("Eyes", "head") },
            { Slot.Mouth, new PartInfo("Mouth", "head") },
            { Slot.Torso, new PartInfo("Torso", "torso") },
            { Slot.ArmL, new PartInfo("Left Arm", "arms") },
            { Slot.ArmR, new PartInfo("Right Arm", "arms") },
            { Slot.LegL, new PartInfo("Left Leg", "legs") },
            { Slot.LegR, new PartInfo("Right Leg", "legs") },
            { Slot.Brain, new PartInfo("Brain", "brain") },
            { Slot.ArmL2, new PartInfo("Extra Left Arm", "arms") },
            { Slot.ArmR2, new PartInfo("Extra Right Arm", "arms") },
            { Slot.LegL2, new PartInfo("Extra Left Leg", "legs") },
            { Slot.LegR2, new PartInfo("Extra Right Leg", "legs") },
        };

        public static readonly string[] SizeNames = { "", "Tiny", "Small", "Medium", "Large", "Huge" };
        // Parts of the same size share a color: tiny gray, small green, medium blue, large purple, huge orange.
        public static readonly string[] SizeHex = { "", "#c9c9d4", "#5fe36a", "#4aa3ff", "#b36bff", "#ff8a3c" };
        public static readonly Color[] SizeColors = { Hex("#8fa37a"), Hex("#c9c9d4"), Hex("#5fe36a"), Hex("#4aa3ff"), Hex("#b36bff"), Hex("#ff8a3c") };
        // Darker body tints used on 3D meshes so lighting still reads.
        public static readonly Color[] SizeMeshColors = { Hex("#8fa37a"), Hex("#9a9aa8"), Hex("#46b04f"), Hex("#3a82d6"), Hex("#8a52d6"), Hex("#e0762a") };

        public static readonly Dictionary<Element, ElementInfo> Elements = new Dictionary<Element, ElementInfo>
        {
            { Element.Fire, new ElementInfo { Name = "Burning", Color = Hex("#ff7a1a"), Desc = "sets enemies on fire" } },
            { Element.Ice, new ElementInfo { Name = "Frozen", Color = Hex("#7fe8ff"), Desc = "chills and sometimes freezes enemies" } },
            { Element.Poison, new ElementInfo { Name = "Rotten", Color = Hex("#8cff3a"), Desc = "poisons enemies, stacking" } },
        };
        public static readonly Element[] ElementList = { Element.Fire, Element.Ice, Element.Poison };

        public static readonly ClassInfo[] Classes =
        {
            new ClassInfo { Id = "brawler", Name = "Brawler", Desc = "Plain old biter.", Hp = 1, Atk = 1, Range = 0 },
            new ClassInfo { Id = "tank", Name = "Tank", Desc = "Draws enemy fire. +60% HP, -30% attack.", Hp = 1.6f, Atk = 0.7f, Range = 0, Taunt = true },
            new ClassInfo { Id = "spitter", Name = "Spitter", Desc = "Spits acid bile from range. -20% HP and attack.", Hp = 0.8f, Atk = 0.8f, Range = 140 },
            new ClassInfo { Id = "plague", Name = "Plaguebearer", Desc = "Heals nearby undead with the plague. Weak attack.", Hp = 1, Atk = 0.5f, Range = 0, Heals = true },
        };
        public static ClassInfo ClassById(string id) => Array.Find(Classes, c => c.Id == id) ?? Classes[0];

        public static readonly NamedDesc[] Passives =
        {
            new NamedDesc("ferocious", "Ferocious", "+10% damage"),
            new NamedDesc("thickhide", "Thick Hide", "+10% defense"),
            new NamedDesc("volatile", "Volatile", "Explodes on death, damaging nearby humans"),
            new NamedDesc("stride", "Long Stride", "+15% move speed"),
            new NamedDesc("glutton", "Glutton", "Heals 15% HP on each kill"),
            new NamedDesc("rotcore", "Rotten Core", "15% chance on hit to poison"),
            new NamedDesc("bloodhound", "Bloodhound", "+30% damage against fleeing civilians"),
            new NamedDesc("matching", "Matching Set", "+15% to all stats if every part is the same size"),
            new NamedDesc("stubborn", "Stubborn", "Survives one killing blow per hunt with 1 HP"),
            new NamedDesc("scavenger", "Scavenger", "Always brings back an extra body part"),
        };
        public static NamedDesc Passive(string id) => Array.Find(Passives, p => p.Id == id);

        public static readonly NamedDesc[] Mutations =
        {
            new NamedDesc("tall", "Tall", "Long legs: +50% speed"),
            new NamedDesc("fat", "Fat", "Twice as wide: x2 HP, draws fire"),
            new NamedDesc("brute", "Brute", "Huge arms: +50% attack"),
            new NamedDesc("bobble", "Bobblehead", "Giant head: +15% crit chance"),
            new NamedDesc("lopsided", "Lopsided", "Mismatched sides: -15% speed, +25% attack"),
            new NamedDesc("stubby", "Stubby", "Tiny legs: -25% speed, +20% defense"),
        };
        public static NamedDesc Mutation(string id) => Array.Find(Mutations, p => p.Id == id);

        // ---------- part rarity and affixes ----------
        // Every rarity level above Common gives the part one random affix. Affixes stack across the whole body.
        public static readonly string[] RarityNames = { "Common", "Uncommon", "Rare", "Epic", "Legendary" };
        public static readonly string[] RarityHex = { "#bdbdbd", "#e8e0a0", "#ffd34d", "#ff9a3c", "#ff4df0" };
        public static string Stars(int rarity) => rarity <= 0 ? "" : new string('\u2605', rarity);

        public static readonly AffixInfo[] Affixes =
        {
            new AffixInfo { Id = "sturdy", Name = "Sturdy", Desc = "+8% HP" },
            new AffixInfo { Id = "vicious", Name = "Vicious", Desc = "+8% attack" },
            new AffixInfo { Id = "swift", Name = "Swift", Desc = "+6% speed" },
            new AffixInfo { Id = "keen", Name = "Keen", Desc = "+4% crit chance" },
            new AffixInfo { Id = "nimble", Name = "Nimble", Desc = "+3% dodge" },
            new AffixInfo { Id = "plated", Name = "Plated", Desc = "+4% defense" },
            new AffixInfo { Id = "leeching", Name = "Leeching", Desc = "Heals 4% of the damage it deals" },
            new AffixInfo { Id = "thorned", Name = "Thorned", Desc = "Reflects 10% of melee damage taken" },
            new AffixInfo { Id = "gilded", Name = "Gilded", Desc = "+10% gold from its kills" },
            new AffixInfo { Id = "brutal", Name = "Brutal", Desc = "Crits deal +25% damage" },
        };
        public static AffixInfo Affix(string id) => Array.Find(Affixes, a => a.Id == id);

        // A zombie whose every body part is Uncommon or better.
        public const string GleamingName = "Gleaming Set", GleamingDesc = "+20% HP and attack, +10% speed (every part is Uncommon or better)";

        // Chance per hunt that a zombie with 2+ hunts behind it improves one body part by a rarity step.
        public const float VeteranUpgradeChance = 0.02f;

        // How the horde marches into a hunt. Zombies with brains may ignore it.
        public static readonly FormationInfo[] Formations =
        {
            new FormationInfo { Id = "swarm", Name = "Swarm", Desc = "Every zombie runs at the nearest human. No plan, no bonus." },
            new FormationInfo { Id = "line", Name = "Shambling Line", Desc = "A wall that walks at the pace of its slowest member until it reaches the humans. +15% defense." },
            new FormationInfo { Id = "wedge", Name = "Wedge", Desc = "Tanks at the tip, spitters at the back. The whole wedge picks one victim at a time. +10% attack." },
            new FormationInfo { Id = "pincer", Name = "Pincer", Desc = "Splits in two and sweeps the top and bottom of the field, cutting off escapes. +25% damage to fleeing humans." },
        };
        public static FormationInfo Formation(string id) => Array.Find(Formations, f => f.Id == id) ?? Formations[0];

        public static readonly HumanInfo[] Humans =
        {
            new HumanInfo { Id = "civilian", Name = "Civilian", Hp = 20, Atk = 0, Range = 0, Speed = 55, Gold = 2, Color = Hex("#e8d9b0"), Flees = true },
            new HumanInfo { Id = "farmer", Name = "Farmer", Hp = 45, Atk = 4, Range = 0, Speed = 45, Gold = 5, Color = Hex("#c99a5b") },
            new HumanInfo { Id = "knife", Name = "Knifer", Hp = 55, Atk = 8, Range = 0, Speed = 60, Gold = 9, Color = Hex("#b8c4cc") },
            new HumanInfo { Id = "gunner", Name = "Gunner", Hp = 60, Atk = 9, Range = 170, Speed = 40, Gold = 16, Color = Hex("#6f86ff") },
            new HumanInfo { Id = "soldier", Name = "Soldier", Hp = 130, Atk = 14, Range = 190, Speed = 45, Gold = 35, Color = Hex("#5f8f4a") },
            new HumanInfo { Id = "hunter", Name = "Monster Hunter", Hp = 280, Atk = 24, Range = 150, Speed = 50, Gold = 90, Color = Hex("#d14a4a") },
        };
        public static HumanInfo Human(string id) => Array.Find(Humans, h => h.Id == id);

        public static readonly AreaInfo[] Areas =
        {
            new AreaInfo { Id = "farm", Name = "Sleepy Farm", Cost = 0, Ground = Hex("#2b3a1f"), Mix = new[] { ("civilian", 8), ("farmer", 2) } },
            new AreaInfo { Id = "village", Name = "Foggy Village", Cost = 250, Ground = Hex("#2d2f26"), Mix = new[] { ("civilian", 8), ("farmer", 3), ("knife", 3) } },
            new AreaInfo { Id = "town", Name = "Market Town", Cost = 1500, Ground = Hex("#2c2a30"), Mix = new[] { ("civilian", 8), ("knife", 4), ("gunner", 4) } },
            new AreaInfo { Id = "outpost", Name = "Army Outpost", Cost = 8000, Ground = Hex("#262d24"), Mix = new[] { ("civilian", 3), ("gunner", 5), ("soldier", 5) } },
            new AreaInfo { Id = "citadel", Name = "Hunters' Citadel", Cost = 40000, Ground = Hex("#2a1f22"), Mix = new[] { ("gunner", 4), ("soldier", 6), ("hunter", 3) } },
        };
        public static AreaInfo Area(string id) => Array.Find(Areas, a => a.Id == id);

        public static readonly AbilityInfo[] Abilities =
        {
            new AbilityInfo { Id = "burst", Name = "Plague Burst", Key = "1", Cd = 12, Radius = 75, Targeted = true, Desc = "Small explosion of plague that damages humans in an area." },
            new AbilityInfo { Id = "grip", Name = "Grave Grip", Key = "2", Cd = 16, Radius = 60, Targeted = true, Desc = "Hands burst from the ground and stun humans for 2.5s." },
            new AbilityInfo { Id = "miasma", Name = "Miasma", Key = "3", Cd = 14, Radius = 100, Targeted = true, Desc = "A choking cloud slows humans by 50% for 5s." },
            new AbilityInfo { Id = "frenzy", Name = "Frenzy", Key = "4", Cd = 25, Radius = 0, Targeted = false, Desc = "All zombies get +50% attack and speed for 6s." },
        };
        public static AbilityInfo Ability(string id) => Array.Find(Abilities, a => a.Id == id);

        static double Pow(double a, double b) => Math.Pow(a, b);

        // Gold upgrades. Cost(level) returns the gold cost of the next level.
        public static readonly UpgradeInfo[] Upgrades =
        {
            // Graveyard
            new UpgradeInfo { Id = "carry", Cat = "Graveyard", Name = "Bigger Sack", Max = 5, Cost = l => 40 * Pow(3, l), Desc = l => $"Carry {l + 2} body parts at once." },
            new UpgradeInfo { Id = "speed", Cat = "Graveyard", Name = "Grave Boots", Max = 5, Cost = l => 30 * Pow(2.2, l), Desc = l => "+12% walking speed." },
            new UpgradeInfo { Id = "spawn", Cat = "Graveyard", Name = "Fresh Graves", Max = 8, Cost = l => 35 * Pow(2, l), Desc = l => "Body parts surface 15% faster." },
            new UpgradeInfo { Id = "attune", Cat = "Graveyard", Name = "Mannequin Attunement", Max = 5, Cost = l => 60 * Pow(2.4, l), Desc = l => "More of the parts that surface fit the mannequin." },
            new UpgradeInfo { Id = "benches", Cat = "Graveyard", Name = "Extra Mannequins", Max = 4, Cost = l => 80 * Pow(2.6, l), Desc = l => $"Build {l + 3} zombies at once." },
            new UpgradeInfo { Id = "lens", Cat = "Graveyard", Name = "Size Lens", Max = 1, Cost = l => 120, Desc = l => "Shows the exact size number of every body part." },
            new UpgradeInfo { Id = "stitch", Cat = "Graveyard", Name = "Quick Stitch", Max = 5, Cost = l => 50 * Pow(2.2, l), Desc = l => "Stitching a zombie is 20% faster." },
            new UpgradeInfo { Id = "rats", Cat = "Graveyard", Name = "Rat Burrow", Max = 8, Cost = l => 150 * Pow(2.3, l), Desc = l => "One more rat drags body parts to your bench." },
            new UpgradeInfo { Id = "cheese", Cat = "Graveyard", Name = "Cheese Rations", Max = 5, Cost = l => 120 * Pow(2.2, l), Desc = l => "Rats run 20% faster." },
            new UpgradeInfo { Id = "cursed", Cat = "Graveyard", Name = "Cursed Soil", Max = 5, Cost = l => 200 * Pow(2.5, l), Desc = l => "Elemental arms (fire, ice, rot) surface more often." },
            // Mad science
            new UpgradeInfo { Id = "mutation", Cat = "Mad Science", Name = "Mutation Lab", Max = 3, Cost = l => new double[] { 300, 1500, 7000 }[Mathf.Clamp(l, 0, 2)], Desc = l => "Better stitching: size-mismatch penalty is 30% smaller." },
            new UpgradeInfo { Id = "hp", Cat = "Mad Science", Name = "Reinforced Stitching", Max = 20, Cost = l => 60 * Pow(1.7, l), Desc = l => "+10% zombie health." },
            new UpgradeInfo { Id = "atk", Cat = "Mad Science", Name = "Sharpened Bones", Max = 20, Cost = l => 60 * Pow(1.7, l), Desc = l => "+10% zombie attack." },
            // Abilities
            new UpgradeInfo { Id = "ab_burst", Cat = "Abilities", Name = "Plague Burst", Max = 5, Cost = l => 100 * Pow(2.5, l), Desc = l => l == 0 ? "Unlock: damage humans in an area (key 1)." : "+30% burst damage." },
            new UpgradeInfo { Id = "ab_grip", Cat = "Abilities", Name = "Grave Grip", Max = 5, Cost = l => 250 * Pow(2.5, l), Desc = l => l == 0 ? "Unlock: stun humans in an area (key 2)." : "-10% cooldown." },
            new UpgradeInfo { Id = "ab_miasma", Cat = "Abilities", Name = "Miasma", Max = 5, Cost = l => 400 * Pow(2.5, l), Desc = l => l == 0 ? "Unlock: slow humans in an area (key 3)." : "-10% cooldown." },
            new UpgradeInfo { Id = "ab_frenzy", Cat = "Abilities", Name = "Frenzy", Max = 5, Cost = l => 800 * Pow(2.5, l), Desc = l => l == 0 ? "Unlock: buff all zombies (key 4)." : "-10% cooldown." },
        };

        // Prestige (Sparks) upgrades, permanent across resets.
        public static readonly UpgradeInfo[] SparkUpgrades =
        {
            new UpgradeInfo { Id = "profit", Name = "Galvanic Profit", Max = 50, Cost = l => l + 1, Desc = l => "+25% gold from hunts." },
            new UpgradeInfo { Id = "hands", Name = "Charged Hands", Max = 3, Cost = l => 3 * (l + 1), Desc = l => "Carry +1 body part." },
            new UpgradeInfo { Id = "ratking", Name = "Rat King", Max = 4, Cost = l => 2 * (l + 1), Desc = l => "Start every run with one more rat." },
            new UpgradeInfo { Id = "static", Name = "Static Soil", Max = 5, Cost = l => 2 * (l + 1), Desc = l => "+3% chance for elemental arms." },
            new UpgradeInfo { Id = "bones", Name = "Old Bones", Max = 30, Cost = l => l + 1, Desc = l => "+15% zombie health and attack." },
            new UpgradeInfo { Id = "learner", Name = "Quick Learners", Max = 5, Cost = l => 2 * (l + 1), Desc = l => "+50% zombie experience." },
            new UpgradeInfo { Id = "nest", Name = "Nest Egg", Max = 10, Cost = l => l + 1, Desc = l => "Start each run with 100 more gold." },
        };

        public static readonly string[] Names = { "Gerald", "Mortimer", "Stitches", "Bob", "Lefty", "Grub", "Nibbles", "Otto", "Doris", "Igor", "Moldy Pete", "Gristle", "Patches", "Sir Limps", "Brenda", "Chompers", "Wendell", "Rotney", "Clyde", "Mabel" };

        public static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString(hex, out var c);
            return c;
        }

        public static string ToHex(Color c) => "#" + ColorUtility.ToHtmlStringRGB(c);
    }

    // Small random helpers mirroring the JS ones.
    public static class R
    {
        public static float Range(float a, float b) => UnityEngine.Random.Range(a, b);
        public static float Value => UnityEngine.Random.value;
        public static T Pick<T>(IList<T> list) => list[UnityEngine.Random.Range(0, list.Count)];
        public static bool Chance(float p) => UnityEngine.Random.value < p;
    }
}
