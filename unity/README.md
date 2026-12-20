# Einstein Frank (Unity port)

A Unity C# port of the web version in the repository root (`src/`). Gameplay, balance numbers and save data fields are the same as the web version, so both play alike.

## How to open it

You need Unity 2021.3 LTS or newer (Unity 6 works too). Pick one of these:

**Option A: open this folder directly.**
1. In Unity Hub, click **Add > Add project from disk** and pick this `unity` folder.
2. Open it with any installed editor version. Unity creates `ProjectSettings/` and `Library/` the first time, which takes a few minutes.
3. Press **Play**. The scene can be empty: the game builds its own cameras, lights, world and UI at startup.

**Option B: drop it into a project you already have.**
1. Create a new project in Unity Hub from the **3D (Built-In Render Pipeline)** or **Universal 3D** template.
2. Copy `Assets/EinsteinFrank` into that project's `Assets` folder.
3. Press **Play** in any scene. The game switches off the scene's default camera and light and uses its own.

Both input systems work. The scripts use the new Input System package if the project has it enabled, and the old Input Manager otherwise.

## Controls

Same as the web version: WASD to walk, mouse to look (click the game view to grab the mouse), E or left click to pick up, place and pet rats, hold E at a full mannequin to stitch, Q to drop, R to clear a mannequin (or take parts back off the sacrifice altar), Esc to pause. During the hunt, keys 1 to 4 use abilities, and you click the field to aim them.

## How the code is organised

Everything lives in `Assets/EinsteinFrank/Scripts`, one file per web module:

| Unity script | Web source | What it does |
| --- | --- | --- |
| `GameData.cs` | `src/data.js` | Body parts, sizes, elements, classes, passives, mutations, humans, areas, abilities, upgrades |
| `GameState.cs` | `src/state.js` | Save data, PlayerPrefs save and load, derived values such as carry capacity and spawn rate |
| `ZombieLogic.cs` | `src/zombie.js` | Stitching quality, mutations, zombie stats |
| `Graveyard.cs` | `src/graveyard.js` | The first-person day: graveyard, parts, mannequins, rats, stitching needle, sacrifice altar |
| `Hunt.cs` | `src/hunt.js` | The night battle simulation, shown as a lit 3D night scene like the graveyard |
| `HuntArt.cs` | (none) | Procedural art for the hunt: splatted noise ground, worn houses, fractal trees, Poisson placement, particles |
| `GameManager.cs` | `src/main.js` | Game flow between title, day, night and the lab |
| `GameUI.cs` | `index.html`, `styles.css` | Every screen, drawn with Unity's immediate-mode GUI |
| `Look.cs` | `src/bodymesh.js` | Procedural meshes for parts, zombies and rats, labels, sprites, materials |
| `Icons.cs` | (new) | Upgrade icons, painted in code on round badges |
| `Sfx.cs` | `src/audio.js` | Generated sound effects and gloomy music, plus the volume mixer |
| `Inp.cs` | (new) | Works with both Unity input systems |

The whole game is built from code on purpose, so the project has no scenes, prefabs or binary assets to merge. Saves go to `PlayerPrefs` under the same key names as the web version's localStorage.

## Differences from the web version

- Empty mannequin slots are drawn as see-through cyan shapes instead of wireframes.
- The stitch screen says the passive is "rolled at birth" (the web version says "pending"). It is still random.
- Renaming a zombie in the lab uses an inline text box instead of a browser prompt.
- The ground is flat instead of slightly bumpy.
- A zombie is capped at 2 arms, 2 legs and one head, torso, pair of ears, pair of eyes, mouth and brain. The two arms (or legs) can be from the same side, such as two left arms. Each limb on the wrong side costs 12% quality, and wrong-side arms hit 10% softer and wrong-side legs walk 15% slower, but the zombie still fights.
- The graveyard always holds at least one part for every slot the most finished mannequin still needs, so one full zombie can always be built.

## Natural next steps

- Swap `Look.cs` builders for real models and prefabs one at a time (rats, body parts, tombstones).
- Move the immediate-mode GUI in `GameUI.cs` to uGUI or UI Toolkit for nicer menus and controller support.
- Replace the generated audio clips in `Sfx.cs` with recorded sounds.
- Add a WebGL build to GitHub Pages next to the web version.
