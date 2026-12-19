# Einstein Frank

An incremental game about sorting body parts, stitching zombies together, and sending them out to hunt humans for even more body parts.

## How to run

```
npm install
npm run build      # bundles src/ into dist/game.js
npx esbuild src/main.js --bundle --outfile=dist/game.js --servedir=. --serve=8080   # or: npm run dev
```

Then open `index.html` through any static server (the dev script serves it on http://localhost:8080). Progress is saved in your browser's localStorage.

## Unity version

A Unity C# port lives in [`unity/`](unity/). Open that folder in Unity Hub and press Play; see [`unity/README.md`](unity/README.md) for details.

## The loop

1. **Day (60s, first person).** Walk the graveyard, pick up body parts (E), carry them to the mannequin and place them. Any part fits any mannequin, but mismatched sizes make a weaker zombie. You can build on several mannequins at once. A zombie takes exactly two arms and two legs, and they may both be from the same side (clumsier, lower quality). Parts are colored by size so sets are easy to spot: tiny gray, small green, medium blue, large purple, huge orange. Rats you buy also go on hunts and show you their loot at dawn. Hold E at a full mannequin to stitch it to life (watch the needle work), then name it (or not) and pick any of the four classes. Next to your zombie lineup stands a sacrifice altar: lay two body parts on it and press E to trade them for one random new part (R takes them back). Every new day, fresh body parts climb out of the graves.
2. **Night (60s).** Choose a hunting ground and release the horde. Use abilities (keys 1-4) to help, and speed the fight up to x2, x4 or x10. Humans pay gold and sometimes drop body parts. Fallen zombies leave one or two parts behind.
3. **The lab.** Spend gold on upgrades, improve individual body parts, and scout new areas.
4. **Rebirth.** Prestige for sparks that buy permanent upgrades.

Controls: WASD move, mouse look, E pick up / place / pet rats, Q drop, R clear mannequin, Esc pause.

Settings include a volume mixer and a hard reset that asks you to type RESET.
