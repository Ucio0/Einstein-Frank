// All screens, drawn with Unity's immediate-mode GUI (no prefabs or Canvas needed).
// Ported from index.html, styles.css and the render functions in src/main.js.
// Every button queues its action with Do(...) so the layout never changes mid-frame.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace EinsteinFrank
{
    public partial class GameManager
    {
        // The UI is laid out on a virtual 900px-tall screen and scaled to fit.
        float UiScale => Mathf.Clamp(Mathf.Min(Screen.height / 900f, Screen.width / 1280f), 0.55f, 3f);
        float VW => Screen.width / UiScale;
        float VH => Screen.height / UiScale;

        bool stylesReady;
        GUIStyle sPanel, sDim, sBtn, sBig, sDanger, sActive, sLabel, sSmall, sH1, sH2, sH3, sH4, sCard, sCardSel, sField, sHud, sToast, sTimer, sCenter, sTagline, sTip, sGold, sSpark;
        Texture2D texWhite;
        Vector2 campScroll, deployScroll, stitchScroll, resultScroll;

        static readonly Color Ink = GameData.Hex("#e6e2d0");
        const string GoldHex = "#ffd34d", SparkHex = "#8fd8ff", GreenHex = "#9dff5c", WarnHex = "#ffb070", MutHex = "#e0a0ff", PasHex = "#9fd0ff", NameHex = "#d8ffb0";

        // ---------- styles ----------
        void InitStyles()
        {
            if (stylesReady) return;
            stylesReady = true;
            Font font = null;
            if (Application.platform != RuntimePlatform.WebGLPlayer)
                try { font = Font.CreateDynamicFontFromOSFont(new[] { "Georgia", "Times New Roman", "DejaVu Serif", "Arial" }, 16); } catch { }
            texWhite = Look.Solid(Color.white);

            GUIStyle Make(GUIStyle from, int size, Color color, TextAnchor anchor = TextAnchor.UpperLeft, FontStyle fs = FontStyle.Normal)
            {
                var s = new GUIStyle(from) { fontSize = size, alignment = anchor, fontStyle = fs, richText = true, wordWrap = true };
                if (font) s.font = font;
                s.normal.textColor = s.hover.textColor = s.active.textColor = s.focused.textColor = color;
                return s;
            }
            GUIStyle Btn(string bg, string hover, int size = 15)
            {
                var s = Make(GUI.skin.button, size, Ink, TextAnchor.MiddleCenter);
                s.wordWrap = false;
                s.normal.background = Look.Solid(GameData.Hex(bg));
                s.hover.background = Look.Solid(GameData.Hex(hover));
                s.active.background = Look.Solid(GameData.Hex(hover) * 1.2f);
                s.focused.background = s.normal.background;
                s.onNormal.background = s.normal.background;
                s.padding = new RectOffset(14, 14, 7, 7);
                s.margin = new RectOffset(4, 4, 4, 4);
                s.border = new RectOffset(0, 0, 0, 0);
                return s;
            }

            sDim = new GUIStyle { normal = { background = Look.Solid(new Color(0.012f, 0.02f, 0.04f, 0.72f)) } };
            sPanel = new GUIStyle { normal = { background = Look.Solid(new Color(0.08f, 0.1f, 0.07f, 0.97f)) }, padding = new RectOffset(26, 26, 20, 20) };
            sCard = new GUIStyle { normal = { background = Look.Solid(new Color(0, 0, 0, 0.35f)) }, padding = new RectOffset(12, 12, 10, 10), margin = new RectOffset(5, 5, 5, 5) };
            sCardSel = new GUIStyle(sCard) { normal = { background = Look.Solid(new Color(0.22f, 0.35f, 0.14f, 0.85f)) } };
            sHud = new GUIStyle { normal = { background = Look.Solid(new Color(0, 0, 0, 0.55f)) }, padding = new RectOffset(14, 14, 10, 10) };

            sBtn = Btn("#2b3324", "#3d4a31");
            sBig = Btn("#3f5a2a", "#4f6e35", 18); sBig.padding = new RectOffset(22, 22, 10, 10);
            sDanger = Btn("#5a1f1f", "#7a2a2a");
            sActive = Btn("#4f6e35", "#5f8240");

            sLabel = Make(GUI.skin.label, 15, Ink);
            sSmall = Make(GUI.skin.label, 13, new Color(Ink.r, Ink.g, Ink.b, 0.75f));
            sCenter = Make(GUI.skin.label, 15, Ink, TextAnchor.MiddleCenter);
            sH1 = Make(GUI.skin.label, 72, GameData.Hex("#b8ff7a"), TextAnchor.MiddleCenter);
            sH2 = Make(GUI.skin.label, 26, Ink);
            sH3 = Make(GUI.skin.label, 16, GameData.Hex(GreenHex)); sH3.margin.top = 14;
            sH4 = Make(GUI.skin.label, 16, GameData.Hex(NameHex));
            sTagline = Make(GUI.skin.label, 17, new Color(Ink.r, Ink.g, Ink.b, 0.85f), TextAnchor.MiddleCenter, FontStyle.Italic);
            sTimer = Make(GUI.skin.label, 28, Ink, TextAnchor.UpperCenter);
            sTip = Make(GUI.skin.label, 17, Ink, TextAnchor.UpperCenter); sTip.wordWrap = false;
            sGold = Make(GUI.skin.label, 22, GameData.Hex(GoldHex), TextAnchor.UpperRight, FontStyle.Bold);
            sSpark = Make(GUI.skin.label, 18, GameData.Hex(SparkHex), TextAnchor.MiddleLeft, FontStyle.Bold);
            sToast = Make(GUI.skin.box, 15, Ink, TextAnchor.MiddleCenter);
            sToast.normal.background = Look.Solid(new Color(0.04f, 0.055f, 0.03f, 0.9f));
            sToast.padding = new RectOffset(16, 16, 8, 8);
            sField = Make(GUI.skin.textField, 16, Ink);
            sField.wordWrap = false;
            sField.normal.background = sField.focused.background = sField.hover.background = Look.Solid(GameData.Hex("#10140c"));
            sField.padding = new RectOffset(8, 8, 7, 7);
        }

        // ---------- helpers ----------
        bool Btn(string text, GUIStyle st = null, bool enabled = true, params GUILayoutOption[] o)
        {
            bool prev = GUI.enabled;
            GUI.enabled = prev && enabled;
            bool r = GUILayout.Button(text, st ?? sBtn, o);
            GUI.enabled = prev;
            return r;
        }

        void Label(string text, GUIStyle st = null, params GUILayoutOption[] o) => GUILayout.Label(text, st ?? sLabel, o);

        static string C(string hex, string text) => $"<color={hex}>{text}</color>";

        Rect Centered(float w, float h)
        {
            w = Mathf.Min(w, VW * 0.96f); h = Mathf.Min(h, VH * 0.94f);
            return new Rect((VW - w) / 2, (VH - h) / 2, w, h);
        }

        void Dim() => GUI.Box(new Rect(0, 0, VW, VH), GUIContent.none, sDim);

        void BeginPanel(float w, float h, bool dim = true)
        {
            if (dim) Dim();
            GUILayout.BeginArea(Centered(w, h), sPanel);
        }

        void EndPanel() => GUILayout.EndArea();

        // Lays buttons out left to right, wrapping to new rows. Returns the clicked index or -1.
        int Flow(IList<(string text, bool active, bool enabled)> items, float maxW)
        {
            int clicked = -1; float x = 0;
            GUILayout.BeginHorizontal();
            for (int i = 0; i < items.Count; i++)
            {
                var st = items[i].active ? sActive : sBtn;
                float w = st.CalcSize(new GUIContent(items[i].text)).x + st.margin.horizontal;
                if (x + w > maxW && x > 0) { GUILayout.FlexibleSpace(); GUILayout.EndHorizontal(); GUILayout.BeginHorizontal(); x = 0; }
                if (Btn(items[i].text, st, items[i].enabled)) clicked = i;
                x += w;
            }
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            return clicked;
        }

        void Grid<T>(IList<T> items, float innerW, float minCard, Action<T> card)
        {
            int cols = Mathf.Max(1, Mathf.FloorToInt(innerW / (minCard + 10)));
            float cw = innerW / cols - 10;
            for (int i = 0; i < items.Count; i += cols)
            {
                GUILayout.BeginHorizontal();
                for (int j = i; j < Mathf.Min(items.Count, i + cols); j++)
                {
                    GUILayout.BeginVertical(sCard, GUILayout.Width(cw));
                    card(items[j]);
                    GUILayout.EndVertical();
                }
                GUILayout.FlexibleSpace();
                GUILayout.EndHorizontal();
            }
        }

        void Shadowed(Rect r, string text, GUIStyle st)
        {
            var c = st.normal.textColor;
            st.normal.textColor = new Color(0, 0, 0, 0.85f);
            GUI.Label(new Rect(r.x + 1, r.y + 2, r.width, r.height), StripColor(text), st);
            st.normal.textColor = c;
            GUI.Label(r, text, st);
        }

        static string StripColor(string s) => System.Text.RegularExpressions.Regex.Replace(s, "<.*?>", "");

        void Bar(Rect r, float t, Color border, Color fill)
        {
            var c = GUI.color;
            GUI.color = border; GUI.DrawTexture(r, texWhite);
            GUI.color = new Color(0, 0, 0, 0.8f); GUI.DrawTexture(new Rect(r.x + 1, r.y + 1, r.width - 2, r.height - 2), texWhite);
            GUI.color = fill; GUI.DrawTexture(new Rect(r.x + 1, r.y + 1, (r.width - 2) * Mathf.Clamp01(t), r.height - 2), texWhite);
            GUI.color = c;
        }

        // ---------- entry ----------
        void OnGUI()
        {
            if (Game.State == null) return;
            InitStyles();
            GUI.matrix = Matrix4x4.Scale(new Vector3(UiScale, UiScale, 1));
            bool top = !settingsOpen && confirm == null;

            GUI.enabled = top;
            switch (mode)
            {
                case Mode.Title: DrawTitle(); break;
                case Mode.Day: DrawHud(); if (stitchOpen) DrawStitch(); if (pauseOpen) DrawPause(); break;
                case Mode.Night:
                    if (deployOpen) DrawDeploy();
                    else if (resultsOpen) DrawResults();
                    else DrawHuntHud();
                    break;
                case Mode.Camp: DrawCamp(); break;
            }
            GUI.enabled = confirm == null;
            if (settingsOpen) DrawSettings();
            GUI.enabled = true;
            if (confirm != null) DrawConfirm();
            DrawToast();
        }

        void DrawToast()
        {
            if (string.IsNullOrEmpty(toastMsg) || Time.unscaledTime > toastUntil) return;
            float maxW = VW * 0.8f;
            var content = new GUIContent(toastMsg);
            float w = Mathf.Min(maxW, sToast.CalcSize(content).x + 4);
            float h = sToast.CalcHeight(content, w);
            var c = GUI.color;
            GUI.color = new Color(1, 1, 1, Mathf.Clamp01((toastUntil - Time.unscaledTime) / 0.3f));
            GUI.Box(new Rect((VW - w) / 2, VH - 90 - h, w, h), content, sToast);
            GUI.color = c;
        }

        // ---------- title ----------
        void DrawTitle()
        {
            Dim();
            float w = 600, h = 470;
            GUILayout.BeginArea(new Rect((VW - w) / 2, (VH - h) / 2, w, h));
            GUILayout.Label("Einstein Frank", sH1, GUILayout.Height(100));
            Label("Sort the dead. Stitch the dead. Send the dead to fetch more dead.", sTagline);
            GUILayout.Space(24);
            GUILayout.BeginHorizontal(); GUILayout.FlexibleSpace(); GUILayout.BeginVertical(GUILayout.Width(260));
            if (Btn(Game.State.started ? "Continue" : "Start", sBig)) Do(PressStart);
            if (Btn("Settings")) Do(OpenSettings);
            GUILayout.EndVertical(); GUILayout.FlexibleSpace(); GUILayout.EndHorizontal();
            GUILayout.Space(16);
            GUILayout.Label("WASD to walk, mouse to look, E to pick up and place, Q to drop, R to clear the mannequin, Esc to pause.", new GUIStyle(sSmall) { alignment = TextAnchor.MiddleCenter });
            GUILayout.EndArea();
        }

        // ---------- day HUD ----------
        void DrawHud()
        {
            var s = Game.State;
            Shadowed(new Rect(0, 14, VW, 40), $"Day {s.day}  \u2022  {Mathf.CeilToInt(gy.TimeLeft)}s", sTimer);
            Shadowed(new Rect(VW - 340, 18, 320, 30), $"{Game.Fmt(s.gold)} gold", sGold);

            // mannequins
            int n = Game.BenchCount;
            // Parts still needed per mannequin, shown only once building has started.
            var missing = new string[n];
            float mh = 0;
            for (int i = 0; i < n; i++)
            {
                var need = GameData.Slots.Where(sl => !s.benches[i].Has(sl)).ToList();
                if (need.Count == 0 || need.Count == 9) continue;
                missing[i] = C(WarnHex, "Needs: " + string.Join(", ", need.Select(sl => GameData.Parts[sl].Name)));
                mh += sSmall.CalcHeight(new GUIContent(missing[i]), 260 - 28);
            }
            GUILayout.BeginArea(new Rect(16, 60, 260, 46 + n * 22 + mh + 40), sHud);
            for (int i = 0; i < n; i++)
            {
                var b = s.benches[i];
                int filled = GameData.Slots.Count(sl => b.Has(sl));
                float q = ZombieLogic.BenchQuality(b);
                string right = $"{filled}/9{(b.Has(Slot.Brain) ? " +brain" : "")}{(filled == 9 || b.size > 0 ? " \u2022 " + Mathf.RoundToInt(q * 100) + "%" : "")}";
                string col = filled == 9 ? GreenHex : "#e6e2d0";
                GUILayout.BeginHorizontal();
                Label(C(col, $"Mannequin {i + 1}"));
                GUILayout.FlexibleSpace();
                Label(C(col, right), new GUIStyle(sLabel) { alignment = TextAnchor.UpperRight, wordWrap = false });
                GUILayout.EndHorizontal();
                if (missing[i] != null) Label(missing[i], sSmall);
            }
            Label("Any part fits. Mismatched sizes only lower quality.", sSmall);
            GUILayout.EndArea();

            // carried parts
            var carry = gy.Carry;
            float ch = 46 + carry.Count * 21 + carry.Count(p => p.rarity > 0) * 18;
            GUILayout.BeginArea(new Rect(VW - 340, VH - 20 - ch, 320, ch), sHud);
            Label($"<b>Carrying {carry.Count}/{Game.CarryCapacity}</b>");
            foreach (var p in carry)
            {
                string el = p.element != Element.None ? GameData.Elements[p.element].Name + " " : "";
                string sz = Game.Lvl("lens") > 0 ? $" ({GameData.SizeNames[p.size]} {p.size})" : "";
                Label($"{el}{C(GameData.SizeHex[p.size], GameData.Parts[p.type].Name)}{sz}", sSmall);
                if (p.rarity > 0) Label("   " + Game.RarityTag(p.rarity, p.affixes), sSmall);
            }
            GUILayout.EndArea();

            // crosshair, tip, stitch bar
            var cc = GUI.color;
            GUI.color = new Color(0, 0, 0, 0.6f); GUI.DrawTexture(new Rect(VW / 2 - 4, VH / 2 - 4, 8, 8), texWhite);
            GUI.color = Ink; GUI.DrawTexture(new Rect(VW / 2 - 3, VH / 2 - 3, 6, 6), texWhite);
            GUI.color = cc;
            if (!string.IsNullOrEmpty(gy.Tip)) Shadowed(new Rect(0, VH * 0.56f, VW, 30), gy.Tip, sTip);
            if (gy.StitchProgress > 0) Bar(new Rect(VW / 2 - 120, VH * 0.61f, 240, 10), gy.StitchProgress, GameData.Hex(GreenHex), GameData.Hex("#cfe8ff"));

            if (!Modal && gy.Running && Cursor.lockState != CursorLockMode.Locked)
            {
                var content = new GUIContent("Click to look around");
                var st = new GUIStyle(sToast) { fontSize = 22 };
                var size = st.CalcSize(content);
                GUI.Box(new Rect((VW - size.x) / 2, VH * 0.4f, size.x, size.y), content, st);
            }
        }

        // ---------- pause ----------
        void DrawPause()
        {
            BeginPanel(420, 330);
            Label("Paused", sH2);
            GUILayout.Space(8);
            if (Btn("Resume", sBig)) Do(ClosePause);
            if (Btn("End the day early")) Do(() => { ClosePause(); EndDay(); });
            if (Btn("Settings")) Do(OpenSettings);
            if (Btn("Save and quit to title")) Do(() => { ClosePause(); QuitToTitle(); });
            EndPanel();
        }

        // ---------- settings ----------
        void DrawSettings()
        {
            BeginPanel(440, 560);
            var st = Game.Settings;
            Label("Settings", sH2);
            Label("Volume", sH3);
            float Slider(string name, float v, float min, float max)
            {
                Label($"{name}  {C("#aaaaaa", v.ToString("0.00"))}");
                return GUILayout.HorizontalSlider(v, min, max);
            }
            float m = Slider("Master", st.master, 0, 1), mu = Slider("Music", st.music, 0, 1), sf = Slider("Sound effects", st.sfx, 0, 1);
            if (m != st.master || mu != st.music || sf != st.sfx) { st.master = m; st.music = mu; st.sfx = sf; Sfx.ApplyVolumes(); }
            Label("Controls", sH3);
            st.sensitivity = Slider("Mouse sensitivity", st.sensitivity, 0.2f, 3);
            st.invertY = GUILayout.Toggle(st.invertY, " Invert mouse Y", new GUIStyle(GUI.skin.toggle) { fontSize = 15, normal = { textColor = Ink }, onNormal = { textColor = Ink } });
            Label("Danger zone", sH3);
            if (Btn("Hard reset", sDanger)) Do(AskHardReset);
            GUILayout.FlexibleSpace();
            if (Btn("Done", sBig)) Do(() => { CloseSettings(); Sfx.Play("coin"); });
            EndPanel();
        }

        // ---------- confirm ----------
        void DrawConfirm()
        {
            var c = confirm;
            BeginPanel(440, c.type != null ? 330 : 260);
            Label(c.title, sH2);
            Label(c.text);
            bool ok = true;
            if (c.type != null)
            {
                Label($"Type <b>{c.type}</b> to confirm");
                c.typed = GUILayout.TextField(c.typed ?? "", 20, sField);
                ok = c.typed.Trim().ToUpperInvariant() == c.type;
            }
            GUILayout.FlexibleSpace();
            GUILayout.BeginHorizontal(); GUILayout.FlexibleSpace();
            if (Btn("Cancel", sBig)) Do(() => confirm = null);
            if (Btn(c.yes, sDanger, ok)) Do(() => { var a = c.onYes; confirm = null; a?.Invoke(); });
            GUILayout.FlexibleSpace(); GUILayout.EndHorizontal();
            EndPanel();
        }

        // ---------- stitch ----------
        void DrawStitch()
        {
            var b = Game.State.benches[stitchBench];
            var z = ZombieLogic.Create(b, "", stitchClass);
            Game.State.nextZombieId--;
            z.passives = stitchPreview.passives;
            var st = ZombieLogic.Stats(z);
            BeginPanel(660, 640);
            stitchScroll = GUILayout.BeginScrollView(stitchScroll);
            Label("IT'S ALIVE!", sH2);
            var slots = GameData.Slots.Concat(GameData.ExtraSlots.Where(k => b.Has(k)));
            Label(string.Join(" \u2022 ", slots.Select(sl =>
                $"{GameData.Parts[sl].Name}: {C(GameData.SizeHex[b.Get(sl).size], GameData.SizeNames[b.Get(sl).size])}{(b.Get(sl).element != Element.None ? " (" + GameData.Elements[b.Get(sl).element].Name + ")" : "")}{(b.Get(sl).wrongSide ? C(WarnHex, " (wrong side)") : "")}{(b.Get(sl).rarity > 0 ? " " + C(GameData.RarityHex[b.Get(sl).rarity], GameData.Stars(b.Get(sl).rarity)) : "")}")), sSmall);
            var affixes = slots.SelectMany(sl => b.Get(sl).affixes ?? new List<string>()).GroupBy(a => a).ToList();
            if (affixes.Count > 0)
                Label("Affixes: " + string.Join(", ", affixes.Select(g => C("#ffd34d", GameData.Affix(g.Key).Name + (g.Count() > 1 ? " x" + g.Count() : "")) + C("#aaaaaa", " (" + GameData.Affix(g.Key).Desc + ")"))), sSmall);
            int wrongSides = b.parts.Count(p => p.size > 0 && p.wrongSide);
            Label($"Quality: <b>{Mathf.RoundToInt(z.quality * 100)}%</b>{(z.quality < 0.995f ? (wrongSides > 0 ? " (mismatched sizes or same-side limbs)" : " (mismatched sizes)") : "")}");
            if (wrongSides > 0) Label(C(WarnHex, $"{wrongSides} limb{(wrongSides > 1 ? "s" : "")} on the wrong side: clumsier and weaker, but it can still fight."), sSmall);
            if (ZombieLogic.IsGleaming(z)) Label(C(GoldHex, $"\u2605 {GameData.GleamingName}: {GameData.GleamingDesc}"));
            if (z.mutations.Count > 0)
                Label("Mutations: " + string.Join(", ", z.mutations.Select(m => C(MutHex, GameData.Mutation(m).Name) + C("#aaaaaa", " (" + GameData.Mutation(m).Desc + ")"))));
            if (b.Has(Slot.Brain)) Label(C(WarnHex, $"It has a brain (size {b.Get(Slot.Brain).size}). It will think for itself, and may refuse orders."));
            else Label("Brainless: loyal and obedient.", sSmall);

            Label("Name " + C("#999999", "(leave empty to stay nameless and not get attached)"));
            GUILayout.BeginHorizontal();
            GUI.SetNextControlName("zName");
            stitchName = GUILayout.TextField(stitchName ?? "", 20, sField, GUILayout.ExpandWidth(true));
            if (Btn("Random", sBtn, true, GUILayout.Width(100))) Do(() => stitchName = ZombieLogic.RandomName());
            GUILayout.EndHorizontal();

            Label("Class");
            var classes = GameData.Classes.Select(c => (c.Name, c.Id == stitchClass, ClassUnlocked(c.Id))).ToList();
            int pick = Flow(classes, 580);
            if (pick >= 0) { var id = GameData.Classes[pick].Id; Do(() => stitchClass = id); }
            Label(GameData.ClassById(stitchClass).Desc, sSmall);
            Label($"HP {st.hp} \u2022 Attack {st.atk} \u2022 Speed {st.speed}{(st.range > 0 ? " \u2022 Ranged" : "")} \u2022 Passive: {C(PasHex, "rolled at birth")}");
            GUILayout.EndScrollView();
            if (Btn("Rise!", sBig)) Do(Rise);
            EndPanel();
        }

        // ---------- deploy ----------
        void DrawDeploy()
        {
            var s = Game.State;
            float w = Mathf.Min(1000, VW * 0.96f);
            BeginPanel(1000, 700);
            Label("Night falls. Where will your horde hunt?", sH2);
            deployScroll = GUILayout.BeginScrollView(deployScroll);
            Grid(GameData.Areas, w - 80, 170, a =>
            {
                bool owned = s.unlockedAreas.Contains(a.Id);
                Label((a.Id == selectedArea ? C(GreenHex, "\u25B6 ") : "") + C(NameHex, a.Name), sH4);
                Label(string.Join(", ", a.Mix.Select(m => GameData.Human(m.kind).Name)), sSmall);
                int al = s.alert.Get(a.Id);
                if (al > 0) Label(C(WarnHex, $"Alert level {al}: tougher, richer"), sSmall);
                if (owned) { if (Btn(a.Id == selectedArea ? "Selected" : "Choose", a.Id == selectedArea ? sActive : sBtn)) Do(() => selectedArea = a.Id); }
                else if (Btn($"Scout for {Game.Fmt(a.Cost)} gold", sBtn, s.gold >= a.Cost)) Do(() => ScoutArea(a));
            });
            var army = s.zombies;
            if (army.Count == 0) Label("You have no zombies yet. The night passes quietly.");
            else
            {
                Label($"Your horde ({army.Count(z => !z.stay)}/{army.Count} going)", sH3);
                var chips = army.Select(z => { var st = ZombieLogic.Stats(z); return ($"{ZombieLogic.DisplayName(z)} (Lv{z.level}, {st.hp}hp, {st.atk}atk)", !z.stay, true); }).ToList();
                int i = Flow(chips, w - 90);
                if (i >= 0) { var z = army[i]; Do(() => z.stay = !z.stay); }

                Label("Formation", sH3);
                var forms = GameData.Formations.Select(f => (f.Name, f.Id == s.formation, true)).ToList();
                int fp = Flow(forms, w - 90);
                if (fp >= 0) { var id = GameData.Formations[fp].Id; Do(() => { s.formation = id; Sfx.Play("click"); }); }
                Label(GameData.Formation(s.formation).Desc, sSmall);
                var brainy = army.Where(z => !z.stay && z.HasBrain).ToList();
                if (s.formation != "swarm" && brainy.Count > 0)
                    Label(C(WarnHex, "Zombies with brains may ignore the formation and do their own thing: " + string.Join(", ", brainy.Select(z => $"{ZombieLogic.DisplayName(z)} ({Mathf.RoundToInt(ZombieLogic.FormationRefuseChance(z) * 100)}%)"))), sSmall);
            }
            GUILayout.EndScrollView();
            GUILayout.BeginHorizontal(); GUILayout.FlexibleSpace();
            if (Btn("Release the horde!", sBig, army.Any(z => !z.stay))) Do(StartHunt);
            if (Btn("Skip the hunt")) Do(SkipNight);
            GUILayout.FlexibleSpace(); GUILayout.EndHorizontal();
            EndPanel();
        }

        // ---------- hunt HUD ----------
        void DrawHuntHud()
        {
            if (hunt.Area == null) return;
            GUI.Box(new Rect(0, 0, VW, 56), GUIContent.none, sHud);
            GUILayout.BeginArea(new Rect(20, 6, VW - 40, 50));
            GUILayout.BeginHorizontal();
            var big = new GUIStyle(sLabel) { fontSize = 20, wordWrap = false, alignment = TextAnchor.MiddleLeft };
            Label(hunt.Area.Name, big, GUILayout.Height(40)); GUILayout.Space(30);
            Label($"{Mathf.Max(0, Mathf.CeilToInt(hunt.TimeLeft))}s", big, GUILayout.Height(40)); GUILayout.Space(30);
            Label(C(GoldHex, $"<b>+{Game.Fmt(hunt.Result.gold)} gold</b>"), big, GUILayout.Height(40));
            GUILayout.FlexibleSpace();
            if (Btn($"Speed x{hunt.Speed}")) Do(() => hunt.Speed = hunt.Speed == 1 ? 2 : hunt.Speed == 2 ? 4 : hunt.Speed == 4 ? 10 : 1);
            GUILayout.EndHorizontal();
            GUILayout.EndArea();

            // ability bar
            float bw = 230, bh = 78, gap = 8, total = GameData.Abilities.Length * (bw + gap) - gap;
            float x = (VW - total) / 2, y = VH - bh - 10;
            foreach (var ab in GameData.Abilities)
            {
                var r = new Rect(x, y, bw, bh);
                int lv = Hunt.AbilityLevel(ab.Id);
                float cd = hunt.Cooldowns.TryGetValue(ab.Id, out var v) ? v : 0, max = Hunt.AbilityCooldown(ab.Id);
                string status = lv == 0 ? "Locked" : cd > 0 ? $"{cd:0.0}s" : hunt.Armed == ab.Id ? "Click the map" : "Ready";
                bool prev = GUI.enabled; GUI.enabled = prev && lv > 0;
                var style = new GUIStyle(hunt.Armed == ab.Id ? sActive : sBtn) { wordWrap = true };
                if (GUI.Button(r, new GUIContent($"<b>[{ab.Key}] {ab.Name}</b>\n<size=13>{status}</size>", ab.Desc), style)) { var id = ab.Id; Do(() => hunt.UseAbility(id)); }
                GUI.enabled = prev;
                if (cd > 0 && max > 0)
                {
                    var c = GUI.color; GUI.color = new Color(0, 0, 0, 0.45f);
                    GUI.DrawTexture(new Rect(r.x, r.y, r.width * cd / max, r.height), texWhite);
                    GUI.color = c;
                }
                x += bw + gap;
            }
        }

        // ---------- results ----------
        void DrawResults()
        {
            var r = lastResult; var s = Game.State;
            BeginPanel(660, 600);
            Label("Dawn", sH2);
            resultScroll = GUILayout.BeginScrollView(resultScroll);
            Label(r.area, sH3);
            Label($"Humans eaten: <b>{r.kills}</b> \u2022 Escaped: {r.escaped} \u2022 Gold earned: {C(GoldHex, "<b>" + Game.Fmt(r.gold) + "</b>")}");
            Label($"Survivors: {r.survivors} \u2022 Fallen: {r.lost.Count}{(r.lost.Count > 0 ? " (" + string.Join(", ", r.lost) + ")" : "")}");
            Label($"Body parts recovered: <b>{r.parts}</b> (they will be waiting in the graveyard at dawn)");
            if (s.ratLoot.Count > 0)
            {
                string found = (r.ratGold > 0 ? Game.Fmt(r.ratGold) + " gold" : "") + (r.ratGold > 0 && r.ratParts > 0 ? " and " : "") + (r.ratParts > 0 ? r.ratParts + " body part" + (r.ratParts > 1 ? "s" : "") : "");
                Label($"Your rats found {found}. They will show you at dawn. Pet them!");
            }
            if (r.brokeFormation.Count > 0) Label(C(WarnHex, $"Ignored the {GameData.Formation(r.formation).Name.ToLowerInvariant()}: {string.Join(", ", r.brokeFormation)}. Brains think they know better."));
            if (r.refused.Count > 0) Label(C(WarnHex, $"Refused to fight: {string.Join(", ", r.refused)}. Too smart for your own good."));
            if (r.deserted.Count > 0) Label(C(WarnHex, $"Walked away and never came back: {string.Join(", ", r.deserted)}"));
            if (r.levelUps.Count > 0) { Label("Level ups", sH3); foreach (var l in r.levelUps) Label(l); }
            foreach (var up in r.partUpgrades) DrawPartUpgrade(up);
            GUILayout.EndScrollView();
            if (Btn("Back to the lab", sBig)) Do(() => { resultsOpen = false; OpenCamp(); });
            EndPanel();
        }

        // A veteran came back stronger: list its body, with the improved part pulsing in its new rarity color.
        void DrawPartUpgrade(PartUpgrade up)
        {
            var z = up.zombie; var np = z.P(up.slot);
            var rc = GameData.Hex(GameData.RarityHex[Mathf.Clamp(np.rarity, 0, 4)]);
            var glow = new GUIStyle(sCard) { normal = { background = texWhite } };
            Label(C(GreenHex, $"{ZombieLogic.DisplayName(z)} came back stronger!"), sH3);
            GUILayout.BeginVertical(sCard);
            foreach (var sl in GameData.Slots.Concat(GameData.ExtraSlots.Where(k => z.Has(k))))
            {
                var p = z.P(sl);
                string line = $"{GameData.Parts[sl].Name}: {C(GameData.SizeHex[Mathf.Clamp(p.size, 1, 5)], GameData.SizeNames[Mathf.Clamp(p.size, 1, 5)])}{(p.rarity > 0 ? " " + Game.RarityTag(p.rarity, p.affixes) : "")}";
                if (sl != up.slot) { Label(line, sSmall); continue; }
                var bg = GUI.backgroundColor;
                GUI.backgroundColor = new Color(rc.r, rc.g, rc.b, 0.25f + 0.25f * Mathf.PingPong(Time.unscaledTime * 1.5f, 1));
                GUILayout.BeginHorizontal(glow);
                GUI.backgroundColor = bg;
                Label($"<b>{line}</b>  {C(GameData.ToHex(rc), "\u25B2 upgraded!")}");
                GUILayout.EndHorizontal();
            }
            if (ZombieLogic.IsGleaming(z)) Label(C(GoldHex, $"{GameData.GleamingName}: {GameData.GleamingDesc}"), sSmall);
            GUILayout.EndVertical();
        }

        // ---------- camp ----------
        void DrawCamp()
        {
            var s = Game.State;
            float w = Mathf.Min(1200, VW * 0.97f);
            BeginPanel(1200, VH * 0.94f);
            GUILayout.BeginHorizontal();
            Label($"The Lab \u2022 Day {s.day}", new GUIStyle(sH2) { wordWrap = false });
            GUILayout.Space(20);
            Label(C(GoldHex, $"<b>{Game.Fmt(s.gold)} gold</b>"), new GUIStyle(sLabel) { fontSize = 18, wordWrap = false, alignment = TextAnchor.MiddleLeft }, GUILayout.Height(36));
            GUILayout.Space(16);
            Label($"{s.sparks} sparks", sSpark, GUILayout.Height(36));
            GUILayout.FlexibleSpace();
            if (Btn("Settings")) Do(OpenSettings);
            if (Btn("Begin the day", sBig)) Do(BeginDay);
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            foreach (var (id, name) in new[] { ("army", "Army"), ("upgrades", "Upgrades"), ("prestige", "Prestige"), ("stats", "Stats") })
                if (Btn(name, campTab == id ? sActive : sBtn)) Do(() => { campTab = id; renamingId = -1; });
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();

            campScroll = GUILayout.BeginScrollView(campScroll);
            float inner = w - 52 - 24;
            if (campTab == "army") DrawArmy(inner);
            else if (campTab == "upgrades") DrawUpgrades(inner);
            else if (campTab == "prestige") DrawPrestige(inner);
            else DrawStats();
            GUILayout.EndScrollView();
            EndPanel();
        }

        void DrawArmy(float inner)
        {
            var s = Game.State;
            if (s.zombies.Count == 0) { Label("No zombies yet. Go and stitch some together."); return; }
            Grid(s.zombies.ToList(), inner, 340, z =>
            {
                var st = ZombieLogic.Stats(z);
                int refuse = Mathf.RoundToInt(ZombieLogic.RefuseChance(z) * 100), desert = Mathf.RoundToInt(ZombieLogic.DesertChance(z) * 100);
                if (renamingId == z.id)
                {
                    GUILayout.BeginHorizontal();
                    renameText = GUILayout.TextField(renameText ?? "", 20, sField);
                    if (Btn("Save", sActive)) Do(() => { z.name = ZombieLogic.Trim(renameText); renamingId = -1; gy.RebuildLineup(); Game.Save(); });
                    GUILayout.EndHorizontal();
                }
                else Label($"{C(NameHex, ZombieLogic.DisplayName(z))} {C("#aaaaaa", $"Lv{z.level} {GameData.ClassById(z.cls).Name}")}", sH4);
                Label($"HP {st.hp} \u2022 ATK {st.atk} \u2022 SPD {st.speed}{(z.quality < 0.995f ? " \u2022 " + C(WarnHex, $"Quality {Mathf.RoundToInt(z.quality * 100)}%") : "")}");
                Label($"XP {z.xp:0.0}/{ZombieLogic.XpToLevel(z)} \u2022 {z.hunts} hunts \u2022 {z.kills} kills", sSmall);
                var tags = (ZombieLogic.IsGleaming(z) ? new[] { C(GoldHex, GameData.GleamingName) } : new string[0])
                    .Concat(z.mutations.Select(m => C(MutHex, GameData.Mutation(m).Name)))
                    .Concat(z.passives.Select(p => C(PasHex, $"{GameData.Passive(p).Name}: {GameData.Passive(p).Desc}")))
                    .Concat(st.elements.Select(e => C(GameData.ToHex(GameData.Elements[e.type].Color), GameData.Elements[e.type].Name)));
                Label(string.Join("  \u2022  ", tags), sSmall);
                if (z.HasBrain) Label(C(WarnHex, $"Brain lv{z.brain.level}: smart {st.intel}. {refuse}% refuse orders{(desert > 0 ? ", " + desert + "% desert" : "")}"), sSmall);

                var slots = GameData.Slots.Concat(GameData.ExtraSlots.Where(k => z.Has(k))).ToList();
                if (z.HasBrain) slots.Add(Slot.Brain);
                foreach (var sl in slots)
                {
                    var p = sl == Slot.Brain ? z.brain : z.P(sl);
                    double cost = ZombieLogic.PartUpgradeCost(z, sl);
                    GUILayout.BeginHorizontal();
                    Label($"{GameData.Parts[sl].Name}: {C(GameData.SizeHex[Mathf.Clamp(p.size, 1, 5)], GameData.SizeNames[Mathf.Clamp(p.size, 1, 5)])} +{p.level}{(p.wrongSide ? C(WarnHex, " (wrong side)") : "")}{(p.rarity > 0 ? " " + Game.RarityTag(p.rarity, p.affixes) : "")}", sSmall);
                    GUILayout.FlexibleSpace();
                    if (Btn(p.level >= 5 ? "Max" : $"{Game.Fmt(cost)}g", sBtn, p.level < 5 && s.gold >= cost, GUILayout.Width(90))) { var slot = sl; Do(() => UpgradePart(z, slot)); }
                    GUILayout.EndHorizontal();
                }
                GUILayout.BeginHorizontal();
                if (Btn("Rename")) Do(() => { renamingId = z.id; renameText = z.name; });
                if (Btn("Dismantle", sDanger)) Do(() => Confirm($"Dismantle {ZombieLogic.DisplayName(z)}?", "Its body parts go back into the graveyard.", "Dismantle", () => Dismantle(z)));
                GUILayout.FlexibleSpace();
                GUILayout.EndHorizontal();
            });
        }

        void DrawUpgrades(float inner)
        {
            var s = Game.State;
            GUILayout.BeginHorizontal();
            if (Btn("+10,000 gold (testing)")) Do(CheatGold);
            Label("Free gold for testing. It does not count toward rebirth sparks.", sSmall);
            GUILayout.EndHorizontal();
            foreach (var cat in GameData.Upgrades.Select(u => u.Cat).Distinct().ToList())
            {
                Label(cat, sH3);
                var list = GameData.Upgrades.Where(u => u.Cat == cat).ToList();
                Grid(list, inner, 260, u =>
                {
                    int l = Game.Lvl(u.Id);
                    bool maxed = l >= u.Max;
                    BeginIconRow(u);
                    Label($"{C(NameHex, u.Name)} {C("#aaaaaa", $"{l}/{u.Max}")}", sH4);
                    Label(maxed ? "Maxed out." : u.Desc(l), sSmall);
                    EndIconRow();
                    if (!maxed)
                    {
                        double cost = Game.UpgradeCost(u.Id);
                        if (Btn($"Buy {Game.Fmt(cost)}g", sBtn, s.gold >= cost)) Do(() => Buy(u));
                    }
                });
            }
        }

        // An upgrade's icon on the left, its name and description stacked on the right.
        void BeginIconRow(UpgradeInfo u)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(Icons.Get(u), GUIStyle.none, GUILayout.Width(52), GUILayout.Height(52));
            GUILayout.Space(8);
            GUILayout.BeginVertical();
        }

        void EndIconRow() { GUILayout.EndVertical(); GUILayout.EndHorizontal(); }

        void DrawPrestige(float inner)
        {
            var s = Game.State;
            int gain = Game.SparksOnPrestige();
            GUILayout.BeginVertical(sCard);
            Label("Galvanic Rebirth", sH4);
            Label($"Burn down the lab and start again with nothing but your sparks. You earn sparks from the gold you collected this run ({Game.Fmt(s.runGold)}). Right now a rebirth gives {C(SparkHex, $"<b>{gain} sparks</b>")}. Sparks buy permanent upgrades. Gold, zombies and normal upgrades are lost.", sSmall);
            GUILayout.BeginHorizontal();
            if (Btn(gain > 0 ? $"Rebirth for {gain} sparks" : "Need at least 2,000 run gold", sBig, gain >= 1))
                Do(() => Confirm("Galvanic Rebirth", $"Reset this run and gain {gain} sparks? Gold, zombies, normal upgrades and unlocked areas are lost. Sparks and spark upgrades stay forever.", "Rebirth", Rebirth));
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            GUILayout.EndVertical();
            Label($"Permanent upgrades ({s.sparks} sparks available)", sH3);
            Grid(GameData.SparkUpgrades, inner, 260, u =>
            {
                int l = Game.SLvl(u.Id);
                bool maxed = l >= u.Max;
                BeginIconRow(u);
                Label($"{C(NameHex, u.Name)} {C("#aaaaaa", $"{l}/{u.Max}")}", sH4);
                Label(maxed ? "Maxed out." : u.Desc(l), sSmall);
                EndIconRow();
                if (!maxed)
                {
                    int cost = Game.SparkCost(u.Id);
                    if (Btn($"Buy {cost} sparks", sBtn, s.sparks >= cost)) Do(() => BuySpark(u));
                }
            });
        }

        void DrawStats()
        {
            var s = Game.State;
            var rows = new (string, string)[]
            {
                ("Day", s.day.ToString()), ("Zombies stitched", s.stats.zombiesMade.ToString()), ("Zombies lost", s.stats.zombiesLost.ToString()),
                ("Humans eaten", s.stats.humansEaten.ToString()), ("Gold this run", Game.Fmt(s.runGold)), ("Gold all time", Game.Fmt(s.totalGold)),
                ("Rebirths", s.prestiges.ToString()), ("Sparks", s.sparks.ToString()),
            };
            foreach (var (a, b) in rows)
            {
                GUILayout.BeginHorizontal(GUILayout.Width(420));
                Label(a); GUILayout.FlexibleSpace(); Label($"<b>{b}</b>", new GUIStyle(sLabel) { wordWrap = false });
                GUILayout.EndHorizontal();
            }
        }
    }
}
