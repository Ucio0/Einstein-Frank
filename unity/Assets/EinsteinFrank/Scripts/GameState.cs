// Game state, persistence and derived values. Ported from src/state.js.
// Saves go to PlayerPrefs as JSON (works on desktop, mobile and WebGL).
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace EinsteinFrank
{
    // A body part lying in the graveyard, carried, or waiting to surface at dawn.
    [Serializable]
    public class Part
    {
        public int id;
        public Slot type;
        public int size;
        public Element element;
        public int seed;
        public int rarity;                                  // 0 common .. 4 legendary, one affix per level
        public List<string> affixes = new List<string>();
        public float x, z, rot;

        public Part Clone() { var c = (Part)MemberwiseClone(); c.affixes = new List<string>(affixes ?? new List<string>()); return c; }
    }

    // A part placed on a mannequin. size 0 means the slot is empty.
    [Serializable]
    public class BenchPart
    {
        public int size;
        public Element element;
        public int seed;
        public bool wrongSide; // e.g. a left arm stitched where the right arm goes
        public int rarity;
        public List<string> affixes = new List<string>();
    }

    [Serializable]
    public class Bench
    {
        public int size; // the size the mannequin is "tuned" to (first part or torso)
        public BenchPart[] parts = NewParts();

        public static BenchPart[] NewParts()
        {
            var a = new BenchPart[GameData.SlotCount];
            for (int i = 0; i < a.Length; i++) a[i] = new BenchPart();
            return a;
        }

        public bool Has(Slot s) => parts != null && parts[(int)s] != null && parts[(int)s].size > 0;
        public BenchPart Get(Slot s) => parts[(int)s];
        public int Count
        {
            get { int n = 0; for (int i = 0; i < GameData.SlotCount; i++) if (parts[i].size > 0) n++; return n; }
        }
        public void Fix()
        {
            if (parts == null || parts.Length != GameData.SlotCount) parts = NewParts();
            for (int i = 0; i < parts.Length; i++) { if (parts[i] == null) parts[i] = new BenchPart(); parts[i].affixes ??= new List<string>(); }
        }
    }

    // A zombie body part with its own upgrade level. size 0 means missing.
    [Serializable]
    public class ZPart
    {
        public int size;
        public Element element;
        public int level;
        public bool wrongSide;
        public int rarity;
        public List<string> affixes = new List<string>();
    }

    [Serializable]
    public class Zombie
    {
        public int id;
        public string name = "";
        public string cls = "brawler";
        public ZPart[] parts; // indexed by Slot; the Brain index is unused, see brain
        public ZPart brain = new ZPart();
        public List<string> mutations = new List<string>();
        public float quality = 1;
        public List<string> passives = new List<string>();
        public int level = 1;
        public float xp;
        public int hunts;
        public int kills;
        public int born;
        public bool stay; // stays home during the hunt
        [NonSerialized] public bool deserted;

        public bool Has(Slot s) => parts[(int)s] != null && parts[(int)s].size > 0;
        public ZPart P(Slot s) => parts[(int)s];
        public bool HasBrain => brain != null && brain.size > 0;

        public IEnumerable<Slot> BodySlots()
        {
            for (int i = 0; i < GameData.SlotCount; i++)
                if ((Slot)i != Slot.Brain && parts[i] != null && parts[i].size > 0) yield return (Slot)i;
        }
    }

    [Serializable]
    public class IntMap
    {
        public List<string> keys = new List<string>();
        public List<int> vals = new List<int>();

        public int Get(string k) { int i = keys.IndexOf(k); return i < 0 ? 0 : vals[i]; }
        public void Set(string k, int v) { int i = keys.IndexOf(k); if (i < 0) { keys.Add(k); vals.Add(v); } else vals[i] = v; }
        public IntMap Clone() => new IntMap { keys = new List<string>(keys), vals = new List<int>(vals) };
    }

    [Serializable]
    public class RatLoot
    {
        public string kind; // "gold" or "part"
        public int amount;
        public Part part;
    }

    [Serializable]
    public class Stats
    {
        public int zombiesMade, humansEaten, zombiesLost;
    }

    [Serializable]
    public class GameState
    {
        public int version = 1;
        public int day = 1;
        public double gold;
        public double runGold;
        public double totalGold;
        public int sparks;
        public IntMap sparkUp = new IntMap();
        public int prestiges;
        public IntMap up = new IntMap();
        public List<Zombie> zombies = new List<Zombie>();
        public int nextZombieId = 1;
        public int nextPartId = 1;
        public List<Part> groundParts = new List<Part>();   // parts lying in the graveyard
        public List<Part> incomingParts = new List<Part>(); // parts returned from hunts, placed at dawn
        public List<RatLoot> ratLoot = new List<RatLoot>(); // what the rats found, shown off at dawn
        public int scatteredDay;                             // last day random pieces were scattered
        public List<Part> altar = new List<Part>();          // up to two parts waiting to be sacrificed
        public List<Bench> benches = new List<Bench>();      // mannequins: placed parts
        public List<string> unlockedAreas = new List<string> { "farm" };
        public IntMap alert = new IntMap(); // area id -> alert level
        public Stats stats = new Stats();
        public string phase = "day";
        public bool started;
        public string formation = "swarm";
    }

    [Serializable]
    public class Settings
    {
        public float master = 0.4f, music = 0.5f, sfx = 0.8f, sensitivity = 1f;
        public bool invertY;
    }

    public static class Game
    {
        const string SaveKey = "einsteinFrank.save.v1";
        const string SettingsKey = "einsteinFrank.settings.v1";
        public const int MaxBenches = 6;

        public static GameState State;
        public static Settings Settings = new Settings();

        public static GameState NewRun(GameState prev = null)
        {
            var s = new GameState();
            if (prev != null)
            {
                s.sparks = prev.sparks;
                s.sparkUp = prev.sparkUp.Clone();
                s.totalGold = prev.totalGold;
                s.prestiges = prev.prestiges;
                s.formation = prev.formation;
            }
            s.gold = 100 * s.sparkUp.Get("nest");
            for (int i = 0; i < MaxBenches; i++) s.benches.Add(new Bench());
            return s;
        }

        public static void Load()
        {
            try
            {
                string raw = PlayerPrefs.GetString(SaveKey, "");
                State = string.IsNullOrEmpty(raw) ? NewRun() : JsonUtility.FromJson<GameState>(raw);
                if (State == null) State = NewRun();
                Repair(State);
            }
            catch (Exception e)
            {
                Debug.LogWarning("Save could not be read, starting fresh: " + e.Message);
                State = NewRun();
            }
            try
            {
                string raw = PlayerPrefs.GetString(SettingsKey, "");
                if (!string.IsNullOrEmpty(raw)) Settings = JsonUtility.FromJson<Settings>(raw) ?? new Settings();
            }
            catch (Exception) { Settings = new Settings(); }
        }

        // Makes sure an older or partial save has every field the game expects.
        static void Repair(GameState s)
        {
            s.sparkUp ??= new IntMap(); s.up ??= new IntMap(); s.alert ??= new IntMap(); s.stats ??= new Stats();
            s.zombies ??= new List<Zombie>(); s.groundParts ??= new List<Part>(); s.incomingParts ??= new List<Part>();
            s.ratLoot ??= new List<RatLoot>(); s.unlockedAreas ??= new List<string>(); s.altar ??= new List<Part>();
            foreach (var p in s.groundParts.Concat(s.incomingParts).Concat(s.altar)) p.affixes ??= new List<string>();
            foreach (var r in s.ratLoot) if (r.part != null) r.part.affixes ??= new List<string>();
            if (string.IsNullOrEmpty(s.formation)) s.formation = "swarm";
            if (!s.unlockedAreas.Contains("farm")) s.unlockedAreas.Add("farm");
            s.benches ??= new List<Bench>();
            while (s.benches.Count < MaxBenches) s.benches.Add(new Bench());
            foreach (var b in s.benches) b.Fix();
            foreach (var z in s.zombies)
            {
                if (z.parts == null || z.parts.Length != GameData.SlotCount)
                {
                    var p = new ZPart[GameData.SlotCount];
                    for (int i = 0; i < p.Length; i++) p[i] = z.parts != null && i < z.parts.Length ? z.parts[i] : new ZPart();
                    z.parts = p;
                }
                for (int i = 0; i < z.parts.Length; i++) { z.parts[i] ??= new ZPart(); z.parts[i].affixes ??= new List<string>(); }
                z.brain ??= new ZPart();
                z.mutations ??= new List<string>(); z.passives ??= new List<string>();
                z.name ??= ""; z.cls ??= "brawler";
            }
        }

        public static void Save()
        {
            try
            {
                PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(State));
                PlayerPrefs.Save();
            }
            catch (Exception e) { Debug.LogWarning("Save failed: " + e.Message); }
        }

        public static void SaveSettings()
        {
            PlayerPrefs.SetString(SettingsKey, JsonUtility.ToJson(Settings));
            PlayerPrefs.Save();
        }

        public static void HardReset()
        {
            PlayerPrefs.DeleteKey(SaveKey);
            PlayerPrefs.DeleteKey(SettingsKey);
            PlayerPrefs.Save();
            State = NewRun();
            Settings = new Settings();
        }

        public static int Lvl(string id) => State.up.Get(id);
        public static int SLvl(string id) => State.sparkUp.Get(id);

        public static double UpgradeCost(string id)
        {
            var u = Array.Find(GameData.Upgrades, x => x.Id == id);
            return Math.Ceiling(u.Cost(Lvl(id)));
        }
        public static int SparkCost(string id)
        {
            var u = Array.Find(GameData.SparkUpgrades, x => x.Id == id);
            return (int)Math.Ceiling(u.Cost(SLvl(id)));
        }

        // Derived gameplay values
        public static int CarryCapacity => 1 + Lvl("carry") + SLvl("hands");
        public static float WalkSpeed => 6f * (1 + 0.12f * Lvl("speed"));
        public static float SpawnInterval => 3.2f * Mathf.Pow(0.85f, Lvl("spawn"));
        public static float AttuneBias => 0.45f + 0.08f * Lvl("attune");
        public static float StitchTime => 3f * Mathf.Pow(0.8f, Lvl("stitch"));
        public static int RatCount => Lvl("rats") + SLvl("ratking");
        public static float RatSpeed => 3.2f * (1 + 0.2f * Lvl("cheese"));
        public static float ElementChance => 0.04f + 0.03f * Lvl("cursed") + 0.03f * SLvl("static");
        public static int BenchCount => 2 + Lvl("benches");
        public static float MismatchPenalty => 0.07f * Mathf.Pow(0.7f, Lvl("mutation"));
        public static float GoldMult => 1 + 0.25f * SLvl("profit");
        public static float StatMult => 1 + 0.15f * SLvl("bones");
        public static float XpMult => 1 + 0.5f * SLvl("learner");

        public static int SparksOnPrestige() => (int)Math.Floor(Math.Sqrt(State.runGold / 2000.0));

        public static void AddGold(double n)
        {
            State.gold += n;
            State.runGold += n;
            State.totalGold += n;
        }

        public static string Fmt(double n)
        {
            if (n >= 1e6) return (n / 1e6).ToString("0.00") + "M";
            if (n >= 1e4) return (n / 1e3).ToString("0.0") + "k";
            return Math.Floor(n).ToString("0");
        }

        // A new loose part. roll: give it a random rarity (rarityBonus raises the odds) and one affix per rarity level.
        public static Part NewPart(Slot type, int size, Element element = Element.None, bool roll = true, float rarityBonus = 0)
        {
            var p = new Part { id = State.nextPartId++, type = type, size = size, element = element, seed = UnityEngine.Random.Range(0, 1000) };
            if (roll && type != Slot.Brain) { p.rarity = RollRarity(rarityBonus); p.affixes = RollAffixes(p.rarity); }
            return p;
        }

        // A part taken back off a zombie keeps its rarity and affixes.
        public static Part PartFrom(Slot type, ZPart z) => new Part
        {
            id = State.nextPartId++, type = type, size = z.size, element = z.element, seed = UnityEngine.Random.Range(0, 1000),
            rarity = z.rarity, affixes = new List<string>(z.affixes ?? new List<string>()),
        };

        // Base odds: 75% common, 17% uncommon, 5.5% rare, 2.1% epic, 0.4% legendary.
        public static int RollRarity(float bonus)
        {
            float m = 1 + Mathf.Max(0, bonus), r = UnityEngine.Random.value;
            if (r < 0.004f * m) return 4;
            if (r < 0.025f * m) return 3;
            if (r < 0.08f * m) return 2;
            if (r < 0.25f * m) return 1;
            return 0;
        }

        public static List<string> RollAffixes(int n)
        {
            var pool = GameData.Affixes.Select(a => a.Id).OrderBy(_ => UnityEngine.Random.value).ToList();
            return pool.Take(Mathf.Clamp(n, 0, pool.Count)).ToList();
        }

        // Rich text like "★★ Rare (Sturdy, Keen)" for a part, or "" for a common one.
        public static string RarityTag(int rarity, List<string> affixes)
        {
            if (rarity <= 0) return "";
            var names = (affixes ?? new List<string>()).Select(a => GameData.Affix(a)?.Name).Where(n => n != null);
            return $"<color={GameData.RarityHex[Mathf.Clamp(rarity, 0, 4)]}>{GameData.Stars(rarity)} {GameData.RarityNames[Mathf.Clamp(rarity, 0, 4)]}</color> ({string.Join(", ", names)})";
        }
    }
}
