// Entry point: screens, game loop and wiring between graveyard, lab and hunt.
// Ported from src/main.js. The game builds itself at startup (see Boot), so it runs
// from any scene, including an empty one: open the project and press Play.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace EinsteinFrank
{
    public partial class GameManager : MonoBehaviour
    {
        public static GameManager Instance;

        public enum Mode { Title, Day, Night, Camp }
        public Mode mode = Mode.Title;

        Graveyard gy;
        Hunt hunt;

        // overlays
        bool pauseOpen, settingsOpen, stitchOpen, deployOpen, resultsOpen;
        ConfirmBox confirm;
        string toastMsg; float toastUntil;
        string selectedArea = "farm";
        float autosave;
        bool wantLock;
        readonly Queue<Action> pending = new Queue<Action>();

        class ConfirmBox
        {
            public string title, text, type, yes = "Confirm", typed = "";
            public Action onYes;
        }

        bool Modal => pauseOpen || settingsOpen || stitchOpen || confirm != null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (Instance) return;
            // The game brings its own cameras and lights; switch off the scene's defaults.
            foreach (var c in Camera.allCameras) c.gameObject.SetActive(false);
            foreach (var l in Light.GetLights(LightType.Directional, 0)) l.gameObject.SetActive(false);
            new GameObject("Einstein Frank").AddComponent<GameManager>();
        }

        void Awake()
        {
            Instance = this;
            Application.targetFrameRate = 120;
            Game.Load();
            gameObject.AddComponent<AudioListener>();
            Sfx.Init(gameObject);
            gy = new GameObject("Graveyard").AddComponent<Graveyard>();
            gy.transform.SetParent(transform, false);
            gy.hooks = this;
            gy.Build();
            hunt = new GameObject("Hunt").AddComponent<Hunt>();
            hunt.transform.SetParent(transform, false);
            hunt.hooks = this;
            hunt.Build();
            hunt.ShowField(false);
            SetScreen(Mode.Title);
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        // Defers a state change to the next Update so IMGUI layout stays consistent.
        void Do(Action a) => pending.Enqueue(a);

        public void Toast(string msg) { toastMsg = msg; toastUntil = Time.unscaledTime + 3.2f; }

        void SetScreen(Mode m)
        {
            mode = m;
            pauseOpen = stitchOpen = deployOpen = resultsOpen = false;
            hunt.ShowField(false);
            gy.SetVisible(true);
        }

        // ---------- main loop ----------
        void Update()
        {
            while (pending.Count > 0) pending.Dequeue()();
            float dt = Mathf.Min(0.1f, Time.unscaledDeltaTime);

            if (mode == Mode.Day)
            {
                if (Inp.Down(K.Esc))
                {
                    if (confirm != null) confirm = null;
                    else if (settingsOpen) CloseSettings();
                    else if (!stitchOpen) { if (pauseOpen) ClosePause(); else OpenPause(); }
                }
                // Losing the cursor lock (alt-tab, Esc in the editor) pauses like the web version.
                if (wantLock && Cursor.lockState != CursorLockMode.Locked)
                {
                    wantLock = false;
                    if (!Modal && gy.Running) OpenPause();
                }
                if (!Modal && gy.Running && Cursor.lockState != CursorLockMode.Locked && Inp.LeftDown) Lock();
                gy.Paused = Modal;
                gy.Tick(dt, !Modal);
                autosave += dt;
                if (autosave > 15 && !Modal) { autosave = 0; Game.Save(); }
            }
            else
            {
                if (Inp.Down(K.Esc)) { if (confirm != null) confirm = null; else if (settingsOpen) CloseSettings(); }
                gy.Tick(dt, false);
            }

            if (mode == Mode.Night && hunt.Running)
            {
                FitHuntViewport();
                bool inField = hunt.ScreenToField(Inp.MousePos, out var f);
                hunt.Mouse = f;
                hunt.Tick(dt, inField && !Modal);
            }
        }

        void Lock()
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            wantLock = true;
            gy.IgnoreClickFrame = Time.frameCount;
        }

        void Unlock()
        {
            wantLock = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        // Letterbox the 16:9 battlefield between the hunt's top bar and ability bar.
        void FitHuntViewport()
        {
            float s = UiScale;
            float top = 56 * s, bottom = 96 * s;
            float availW = Screen.width, availH = Mathf.Max(10, Screen.height - top - bottom);
            float w = availW, h = w * Hunt.H / Hunt.W;
            if (h > availH) { h = availH; w = h * Hunt.W / Hunt.H; }
            float x = (Screen.width - w) / 2, y = bottom + (availH - h) / 2;
            hunt.cam.rect = new Rect(x / Screen.width, y / Screen.height, w / Screen.width, h / Screen.height);
        }

        void OnApplicationPause(bool paused) { if (paused && Game.State != null) Game.Save(); }
        void OnApplicationQuit() { if (Game.State != null) Game.Save(); }

        // ---------- title ----------
        void PressStart()
        {
            Sfx.Play("click");
            var s = Game.State;
            if (s.started) { if (s.phase == "camp") OpenCamp(); else BeginDay(); }
            else { s.started = true; BeginDay(); }
        }

        // ---------- day ----------
        void BeginDay()
        {
            Game.State.phase = "day";
            SetScreen(Mode.Day);
            gy.BeginDay();
            autosave = 0;
            Game.Save();
        }

        public void OnDayEnd() => Do(EndDay);

        void EndDay()
        {
            if (!gy.Running) return;
            gy.EndDay();
            wantLock = false;
            Sfx.Play("bell");
            Game.Save();
            OpenDeploy();
        }

        void OpenPause()
        {
            if (mode != Mode.Day || Modal) return;
            pauseOpen = true;
            Unlock();
        }

        void ClosePause() { pauseOpen = false; }

        void QuitToTitle()
        {
            gy.EndDay();
            Game.Save();
            SetScreen(Mode.Title);
        }

        // ---------- settings / confirm ----------
        void OpenSettings() { settingsOpen = true; }
        void CloseSettings() { settingsOpen = false; Game.SaveSettings(); }

        void Confirm(string title, string text, string yes, Action onYes, string type = null)
        {
            confirm = new ConfirmBox { title = title, text = text, yes = yes, onYes = onYes, type = type };
        }

        void AskHardReset()
        {
            Confirm("Hard reset?", "This erases EVERYTHING: your zombies, upgrades, gold, prestige sparks and settings. There is no undo.",
                "Erase everything", () =>
                {
                    Game.HardReset();
                    Restart();
                }, "RESET");
        }

        // Rebuilds the whole game from scratch, like reloading the web page.
        void Restart()
        {
            Unlock();
            Instance = null;
            Destroy(gameObject);
            new GameObject("Einstein Frank").AddComponent<GameManager>();
        }

        // ---------- stitching ----------
        int stitchBench;
        string stitchClass = "brawler", stitchName = "";
        Zombie stitchPreview;

        public void OnStitched(int i) => Do(() => OpenStitch(i));

        void OpenStitch(int i)
        {
            Unlock();
            stitchOpen = true;
            stitchBench = i;
            stitchClass = "brawler";
            stitchName = "";
            stitchPreview = ZombieLogic.Create(Game.State.benches[i], "", stitchClass);
            Game.State.nextZombieId--; // the preview does not use up an id
        }

        bool ClassUnlocked(string id) => true; // every class is available from the start

        void Rise()
        {
            var s = Game.State;
            var z = ZombieLogic.Create(s.benches[stitchBench], stitchName, stitchClass);
            s.zombies.Add(z);
            s.stats.zombiesMade++;
            s.benches[stitchBench] = new Bench();
            stitchOpen = false;
            gy.RebuildMannequins(); gy.RebuildLineup();
            var st = ZombieLogic.Stats(z);
            Toast($"{ZombieLogic.DisplayName(z)} rises! HP {st.hp}, attack {st.atk}. Passive: {GameData.Passive(z.passives[0]).Name}.");
            Game.Save();
        }

        // ---------- night ----------
        void OpenDeploy()
        {
            SetScreen(Mode.Night);
            Game.State.phase = "deploy";
            deployOpen = true;
        }

        void ScoutArea(AreaInfo a)
        {
            if (Game.State.gold < a.Cost) return;
            Game.State.gold -= a.Cost;
            Game.State.unlockedAreas.Add(a.Id);
            selectedArea = a.Id;
            Sfx.Play("buy");
        }

        void SkipNight()
        {
            deployOpen = false;
            Game.State.day++;
            OpenCamp();
        }

        void StartHunt()
        {
            var area = GameData.Area(selectedArea);
            deployOpen = false;
            Game.State.phase = "hunt";
            hunt.Speed = 1;
            gy.SetVisible(false);
            hunt.ShowField(true);
            FitHuntViewport();
            hunt.Begin(area, Game.State.zombies.Where(z => !z.stay).ToList());
        }

        HuntResult lastResult;

        public void OnHuntEnd(HuntResult r) => Do(() => ShowResults(r));

        void ShowResults(HuntResult r)
        {
            Game.State.phase = "results";
            lastResult = r;
            hunt.ShowField(false);
            gy.SetVisible(true);
            Game.State.day++;
            Game.Save();
            resultsOpen = true;
            if (r.partUpgrades.Count > 0) { Sfx.PlayDelayed("levelup", 0.4f); gy.RebuildLineup(); }
        }

        // ---------- camp ----------
        string campTab = "army";
        int renamingId = -1; string renameText = "";

        void OpenCamp()
        {
            SetScreen(Mode.Camp);
            Game.State.phase = "camp";
            Game.Save();
        }

        void Buy(UpgradeInfo u)
        {
            double cost = Game.UpgradeCost(u.Id);
            if (Game.State.gold < cost) return;
            Game.State.gold -= cost;
            Game.State.up.Set(u.Id, Game.Lvl(u.Id) + 1);
            Sfx.Play("buy");
            Game.Save();
        }

        // Test helper: free gold that does not count toward rebirth sparks.
        void CheatGold()
        {
            Game.State.gold += 10000;
            Sfx.Play("coin");
            Game.Save();
        }

        void BuySpark(UpgradeInfo u)
        {
            int cost = Game.SparkCost(u.Id);
            if (Game.State.sparks < cost) return;
            Game.State.sparks -= cost;
            Game.State.sparkUp.Set(u.Id, Game.SLvl(u.Id) + 1);
            Sfx.Play("buy");
            Game.Save();
        }

        void UpgradePart(Zombie z, Slot s)
        {
            double cost = ZombieLogic.PartUpgradeCost(z, s);
            var p = s == Slot.Brain ? z.brain : z.P(s);
            if (Game.State.gold < cost || p.level >= 5) return;
            Game.State.gold -= cost;
            p.level++;
            Sfx.Play("buy");
            Game.Save();
        }

        void Dismantle(Zombie z)
        {
            var s = Game.State;
            foreach (var sl in z.BodySlots()) s.incomingParts.Add(Game.PartFrom(ZombieLogic.LooseType(z, sl), z.P(sl)));
            if (z.HasBrain) s.incomingParts.Add(Game.NewPart(Slot.Brain, z.brain.size, Element.None, false));
            s.zombies.Remove(z);
            gy.RebuildLineup();
            Game.Save();
        }

        void Rebirth()
        {
            int gain = Game.SparksOnPrestige();
            if (gain < 1) return;
            var prev = Game.State;
            prev.sparks += gain; prev.prestiges++;
            var next = Game.NewRun(prev);
            next.started = true;
            Game.State = next;
            selectedArea = "farm";
            Sfx.Play("zap");
            Toast($"Reborn with {gain} sparks!");
            gy.RebuildLineup();
            OpenCamp();
        }
    }
}
