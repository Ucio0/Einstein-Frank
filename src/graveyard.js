// Day phase: first-person graveyard where you gather body parts and stitch zombies.
import * as THREE from 'three';
import { SLOTS, EXTRA_SLOTS, EXTRA_OF, baseType, PART_INFO, SIZE_NAMES, ELEMENTS, DAY_SECONDS } from './data.js';
import {
  state, settings, lvl, carryCapacity, walkSpeed, spawnInterval, attuneBias, stitchTime,
  ratCount, ratSpeed, elementChance, benchCount, addGold,
} from './state.js';
import { partMesh, bodyMesh, ratMesh, labelSprite, sizeLabel, sizeScale } from './bodymesh.js';
import { sfx } from './audio.js';
import { displayName, benchQuality, benchProgress, ARM_KEYS, LEG_KEYS } from './zombie.js';

const BOUNDS = 16;
const BENCH = new THREE.Vector3(0, 0, -3);
const benchPos = i => new THREE.Vector3((i - (benchCount() - 1) / 2) * 4.4, 0, BENCH.z);
const RAT_DROP = new THREE.Vector3(-9, 0, 8);
const REACH = 3.2;
const MAX_GROUND = 30;

const rand = (a, b) => a + Math.random() * (b - a);
const pick = arr => arr[Math.floor(Math.random() * arr.length)];

export class Graveyard {
  constructor(canvas, hooks) {
    this.hooks = hooks;
    this.renderer = new THREE.WebGLRenderer({ canvas, antialias: true });
    this.renderer.setPixelRatio(Math.min(2, window.devicePixelRatio));
    this.renderer.outputColorSpace = THREE.SRGBColorSpace;
    this.scene = new THREE.Scene();
    this.camera = new THREE.PerspectiveCamera(70, 1, 0.05, 200);
    this.camera.rotation.order = 'YXZ';
    this.scene.add(this.camera);
    this.keys = {};
    this.yaw = 0; this.pitch = 0;
    this.time = 0;
    this.running = false;
    this.paused = false;
    this.carry = [];
    this.partObjs = new Map(); // part id -> mesh group
    this.rats = [];
    this.flash = 0;
    this.stitchProgress = 0;
    this.buildStatic();
    this.bindInput(canvas);
    this.resize();
    window.addEventListener('resize', () => this.resize());
  }

  resize() {
    const w = window.innerWidth, h = window.innerHeight;
    this.renderer.setSize(w, h, false);
    this.camera.aspect = w / h;
    this.camera.updateProjectionMatrix();
  }

  buildStatic() {
    const s = this.scene;
    s.background = new THREE.Color(0x0b1020);
    s.fog = new THREE.Fog(0x0b1020, 8, 45);
    this.ambient = new THREE.HemisphereLight(0x6070a0, 0x101810, 0.7);
    s.add(this.ambient);
    this.moon = new THREE.DirectionalLight(0xaabbee, 0.9);
    this.moon.position.set(-10, 20, 5);
    s.add(this.moon);
    const moonBall = new THREE.Mesh(new THREE.SphereGeometry(3, 16, 12), new THREE.MeshBasicMaterial({ color: 0xf4f0d0, fog: false }));
    moonBall.position.set(-60, 45, -90); s.add(moonBall);

    const ground = new THREE.Mesh(new THREE.PlaneGeometry(120, 120, 40, 40), new THREE.MeshStandardMaterial({ color: 0x24301c, roughness: 1, flatShading: true }));
    const pos = ground.geometry.attributes.position;
    for (let i = 0; i < pos.count; i++) pos.setZ(i, (Math.random() - 0.5) * 0.15);
    ground.geometry.computeVertexNormals();
    ground.rotation.x = -Math.PI / 2;
    s.add(ground);

    // Tombstones and crosses
    this.tombs = [];
    const stone = new THREE.MeshStandardMaterial({ color: 0x6b6f75, roughness: 1, flatShading: true });
    const dirt = new THREE.MeshStandardMaterial({ color: 0x3a2a1c, roughness: 1 });
    for (let i = 0; i < 32; i++) {
      let x, z;
      do { x = rand(-BOUNDS + 2, BOUNDS - 2); z = rand(-BOUNDS + 2, BOUNDS - 2); } while ((Math.abs(x - BENCH.x) < 13 && Math.abs(z - BENCH.z) < 4.5) || Math.hypot(x, z - 3) < 3 || Math.hypot(x - RAT_DROP.x, z - RAT_DROP.z) < 3);
      const t = new THREE.Group();
      if (Math.random() < 0.7) {
        const slab = new THREE.Mesh(new THREE.BoxGeometry(0.8, rand(0.9, 1.4), 0.2), stone);
        slab.position.y = 0.5; t.add(slab);
        const top = new THREE.Mesh(new THREE.CylinderGeometry(0.4, 0.4, 0.2, 10, 1, false, 0, Math.PI), stone);
        top.rotation.z = Math.PI / 2; top.rotation.y = Math.PI / 2; top.position.y = slab.position.y + slab.geometry.parameters.height / 2; t.add(top);
      } else {
        const v = new THREE.Mesh(new THREE.BoxGeometry(0.15, 1.4, 0.15), stone); v.position.y = 0.7;
        const h = new THREE.Mesh(new THREE.BoxGeometry(0.7, 0.15, 0.15), stone); h.position.y = 1.0;
        t.add(v, h);
      }
      const mound = new THREE.Mesh(new THREE.BoxGeometry(0.9, 0.15, 1.8), dirt); mound.position.set(0, 0.05, 1.1); t.add(mound);
      t.position.set(x, 0, z);
      t.rotation.y = rand(-0.15, 0.15);
      t.rotation.z = rand(-0.08, 0.08);
      s.add(t);
      this.tombs.push({ x, z });
    }
    // Fence
    const iron = new THREE.MeshStandardMaterial({ color: 0x1a1a1f, metalness: 0.6, roughness: 0.5 });
    const barGeo = new THREE.CylinderGeometry(0.04, 0.04, 2, 5);
    for (let i = -BOUNDS; i <= BOUNDS; i += 1) {
      for (const [x, z] of [[i, -BOUNDS - 1], [i, BOUNDS + 1], [-BOUNDS - 1, i], [BOUNDS + 1, i]]) {
        const b = new THREE.Mesh(barGeo, iron); b.position.set(x, 1, z); s.add(b);
      }
    }
    // Dead trees
    const bark = new THREE.MeshStandardMaterial({ color: 0x2a2018, roughness: 1, flatShading: true });
    for (let i = 0; i < 9; i++) {
      const tree = new THREE.Group();
      const trunk = new THREE.Mesh(new THREE.CylinderGeometry(0.12, 0.3, 5, 6), bark); trunk.position.y = 2.5; tree.add(trunk);
      for (let j = 0; j < 4; j++) {
        const br = new THREE.Mesh(new THREE.CylinderGeometry(0.04, 0.1, 2, 5), bark);
        br.position.set(0, 3 + j * 0.5, 0); br.rotation.z = rand(0.6, 1.2) * (j % 2 ? 1 : -1); br.rotation.y = rand(0, 6);
        tree.add(br);
      }
      const a = rand(0, Math.PI * 2), r = rand(BOUNDS - 3, BOUNDS);
      tree.position.set(Math.cos(a) * r, 0, Math.sin(a) * r);
      s.add(tree);
    }

    // Workbenches are built per run in buildBenches(); shared lights live here.
    this.wood = new THREE.MeshStandardMaterial({ color: 0x5a3b22, roughness: 0.9, flatShading: true });
    this.benchGroup = new THREE.Group(); s.add(this.benchGroup);
    this.lantern = new THREE.PointLight(0xffb060, 24, 22, 1.4);
    this.lantern.position.set(0, 2.4, BENCH.z + 1.2);
    s.add(this.lantern);
    const rod = new THREE.Mesh(new THREE.CylinderGeometry(0.04, 0.04, 6, 6), iron);
    rod.position.set(0, 3, BENCH.z - 2.5); s.add(rod);
    this.zapLight = new THREE.PointLight(0xa0d0ff, 0, 30);
    this.zapLight.position.set(BENCH.x, 4, BENCH.z); s.add(this.zapLight);
    this.mannequins = [];

    // Rat burrow
    const burrow = new THREE.Mesh(new THREE.CircleGeometry(0.5, 12), new THREE.MeshBasicMaterial({ color: 0x050505 }));
    burrow.rotation.x = -Math.PI / 2; burrow.position.set(RAT_DROP.x + 1, 0.02, RAT_DROP.z); s.add(burrow);

    // Lineup of finished zombies
    this.lineup = new THREE.Group(); s.add(this.lineup);
    // Held parts view model
    this.hand = new THREE.Group(); this.hand.position.set(0.35, -0.32, -0.6); this.camera.add(this.hand);
    // Bolt line
    this.bolt = new THREE.Line(new THREE.BufferGeometry(), new THREE.LineBasicMaterial({ color: 0xcfe8ff }));
    this.bolt.visible = false; s.add(this.bolt);
  }

  bindInput(canvas) {
    this.canvas = canvas;
    canvas.addEventListener('click', () => { if (this.running && !this.paused) canvas.requestPointerLock?.(); });
    document.addEventListener('mousemove', e => {
      if (document.pointerLockElement !== canvas || this.paused) return;
      const k = 0.0022 * settings.sensitivity;
      this.yaw -= e.movementX * k;
      this.pitch -= e.movementY * k * (settings.invertY ? -1 : 1);
      this.pitch = Math.max(-1.4, Math.min(1.4, this.pitch));
    });
    window.addEventListener('keydown', e => {
      if (!this.running || this.paused) return;
      const k = e.key.toLowerCase();
      this.keys[k] = true;
      if (k === 'e' && !e.repeat) this.interact();
      if (k === 'q' && !e.repeat) this.dropPart();
      if (k === 'r' && !e.repeat) this.clearBench();
    });
    window.addEventListener('keyup', e => { this.keys[e.key.toLowerCase()] = false; });
    canvas.addEventListener('mousedown', e => {
      if (document.pointerLockElement === canvas && e.button === 0) { this.keys.e = true; this.interact(); }
    });
    window.addEventListener('mouseup', e => { if (e.button === 0) this.keys.e = false; });
  }

  // ---------- day lifecycle ----------
  start() {
    this.running = true; this.paused = false;
    this.time = DAY_SECONDS;
    this.carry = [];
    this.spawnTimer = 0;
    this.stitchProgress = 0;
    this.camera.position.set(0, 1.7, 3);
    this.yaw = 0; this.pitch = -0.15;
    for (const obj of this.partObjs.values()) this.scene.remove(obj);
    this.partObjs.clear();
    for (const p of state.groundParts) { p.x = Math.max(-BOUNDS + 1, Math.min(BOUNDS - 1, p.x)); p.z = Math.max(-BOUNDS + 1, Math.min(BOUNDS - 1, p.z)); }
    // Fresh random pieces surface in the graveyard every dawn.
    if (state.scatteredDay !== state.day) {
      state.scatteredDay = state.day;
      const n = state.day === 1 ? 12 : 8;
      for (let i = 0; i < n; i++) state.groundParts.push(this.makePart(true));
    }
    this.ensureFullSet(false);
    for (const p of state.incomingParts) { this.placeNear(p); state.groundParts.push(p); }
    state.incomingParts = [];
    for (const p of state.groundParts) this.addPartObj(p);
    this.buildBenches();
    this.rebuildLineup();
    this.rebuildRats();
    this.rebuildHand();
  }

  stop() {
    this.running = false;
    // Anything still carried is dropped at the bench so it is not lost.
    for (const p of this.carry) { p.x = rand(-4, 4); p.z = BENCH.z + rand(1.5, 2.5); state.groundParts.push(p); }
    this.carry = [];
    for (const r of this.rats) if (r.loot) this.claimLoot(r, true);
    for (const r of this.rats) if (r.part) { r.part.x = r.obj.position.x; r.part.z = r.obj.position.z; state.groundParts.push(r.part); r.part = null; }
    if (document.pointerLockElement) document.exitPointerLock();
  }

  // Slots (of the nine every zombie needs) that no part anywhere in the world can fill.
  missingSlots() {
    const have = {};
    const add = t => { have[t] = (have[t] || 0) + 1; };
    for (const p of state.groundParts) add(p.type);
    for (const p of this.carry) add(p.type);
    for (const p of state.incomingParts) add(p.type);
    for (const l of state.ratLoot || []) if (l.kind === 'part') add(l.part.type);
    for (const r of this.rats || []) { if (r.part) add(r.part.type); if (r.loot && r.loot.kind === 'part') add(r.loot.part.type); }
    for (const b of state.benches.slice(0, benchCount())) for (const k of Object.keys(b.parts)) add(baseType(k));
    const missing = ['head', 'ears', 'eyes', 'mouth', 'torso'].filter(t => !have[t]);
    // two arms and two legs, of any side (prefer one of each side)
    for (const [l, r] of [['armL', 'armR'], ['legL', 'legR']]) {
      let need = 2 - ((have[l] || 0) + (have[r] || 0));
      if (need > 0 && !have[l]) { missing.push(l); need--; }
      if (need > 0 && !have[r]) { missing.push(r); need--; }
      while (need-- > 0) missing.push(l);
    }
    return missing;
  }

  // Always keep enough parts around for at least one full zombie to be built.
  ensureFullSet(addToScene = false) {
    for (const type of this.missingSlots()) {
      const p = this.makePart(true, type);
      state.groundParts.push(p);
      if (addToScene && this.running) this.addPartObj(p, true);
    }
  }

  makePart(nearTomb = true, forceType = null) {
    const benches = state.benches.slice(0, benchCount());
    const missing = SLOTS.filter(s => benches.some(b => !b.parts[s]));
    let type, size;
    if (forceType) type = forceType;
    else if (Math.random() < 0.06) type = 'brain';
    else if (missing.length && Math.random() < attuneBias()) type = pick(missing);
    else type = pick(SLOTS);
    const sized = benches.filter(b => b.size);
    if (sized.length && Math.random() < attuneBias()) size = pick(sized).size;
    else {
      const w = [30, 27, 22, 14, 7]; let r = Math.random() * 100; size = 1;
      for (let i = 0; i < 5; i++) { if ((r -= w[i]) < 0) { size = i + 1; break; } }
    }
    let element = null;
    if ((type === 'armL' || type === 'armR') && Math.random() < elementChance()) element = pick(Object.keys(ELEMENTS));
    const p = { id: state.nextPartId++, type, size, element, seed: Math.floor(Math.random() * 1000), x: 0, z: 0, rot: rand(0, 6.28) };
    if (nearTomb) this.placeNear(p);
    return p;
  }

  placeNear(p) {
    const t = pick(this.tombs);
    p.x = t.x + rand(-0.7, 0.7); p.z = t.z + rand(0.6, 2.2); p.rot = rand(0, 6.28);
  }

  addPartObj(p, rise = false) {
    const g = new THREE.Group();
    const m = partMesh(p.type, { seed: p.seed, element: p.element, size: p.size });
    m.scale.setScalar(sizeScale(p.size));
    if (p.type !== 'head' && p.type !== 'brain' && p.type !== 'eyes' && p.type !== 'ears' && p.type !== 'mouth') m.rotation.z = Math.PI / 2;
    g.add(m);
    if (lvl('lens')) { const l = sizeLabel(p.size); l.position.y = 0.6; g.add(l); }
    if (p.element) {
      const glow = new THREE.PointLight(new THREE.Color(ELEMENTS[p.element].color), 2, 3);
      glow.position.y = 0.4; g.add(glow);
    }
    g.position.set(p.x, rise ? -0.6 : 0.15, p.z);
    g.rotation.y = p.rot;
    g.userData.part = p;
    g.userData.rise = rise;
    this.scene.add(g);
    this.partObjs.set(p.id, g);
  }

  removePartObj(p) {
    const g = this.partObjs.get(p.id);
    if (g) { this.scene.remove(g); this.partObjs.delete(p.id); }
  }

  buildBenches() {
    this.benchGroup.clear();
    this.mannequins = [];
    const n = benchCount();
    for (let i = 0; i < n; i++) {
      const pos = benchPos(i);
      const bench = new THREE.Group();
      const top = new THREE.Mesh(new THREE.BoxGeometry(3, 0.15, 1.4), this.wood); top.position.y = 0.9; bench.add(top);
      for (const [x, z] of [[-1.35, -0.6], [1.35, -0.6], [-1.35, 0.6], [1.35, 0.6]]) {
        const leg = new THREE.Mesh(new THREE.BoxGeometry(0.15, 0.9, 0.15), this.wood); leg.position.set(x, 0.45, z); bench.add(leg);
      }
      bench.position.copy(pos);
      this.benchGroup.add(bench);
      const root = new THREE.Group();
      root.position.set(pos.x, 0.97, pos.z);
      root.scale.setScalar(0.62);
      this.benchGroup.add(root);
      this.mannequins.push(root);
    }
    this.rebuildMannequin();
  }

  rebuildMannequin() {
    this.mannequins.forEach((root, i) => {
      root.clear();
      const b = state.benches[i];
      const body = bodyMesh(b.parts, { ghostSize: b.size || 3, seed: 7 + i });
      root.add(body);
      const q = benchQuality(b);
      if (b.size) {
        const l = labelSprite(q < 0.995 ? `Quality ${Math.round(q * 100)}%` : 'Perfect fit', q < 0.995 ? '#ffd27a' : '#bff', 1.2);
        l.position.y = 3.1; root.add(l);
      }
    });
  }

  rebuildLineup() {
    this.lineup.clear();
    const zs = state.zombies.slice(-16);
    zs.forEach((z, i) => {
      const wide = z.mutations.includes('fat') ? 1.8 : 1;
      const body = bodyMesh(z.parts, { seed: z.id * 13, wide });
      const tall = z.mutations.includes('tall') ? 1.25 : 1;
      body.scale.set(1, tall, 1);
      const row = Math.floor(i / 8), col = i % 8;
      body.position.set(-7 + col * 2, 0, -9 - row * 2.2);
      body.userData.phase = Math.random() * 6;
      if (z.name) { const l = labelSprite(z.name, '#d8ffb0', 0.9); l.position.y = 2.7 * tall; body.add(l); }
      this.lineup.add(body);
    });
  }

  rebuildRats() {
    for (const r of this.rats) this.scene.remove(r.obj);
    this.rats = [];
    for (let i = 0; i < ratCount(); i++) {
      const obj = ratMesh();
      obj.position.set(RAT_DROP.x + 1 + rand(-0.5, 0.5), 0, RAT_DROP.z + rand(-0.5, 0.5));
      this.scene.add(obj);
      this.rats.push({ obj, state: 'seek', part: null, target: null, wait: 0, happy: 0, hearts: [], wander: null, loot: null });
    }
    // Rats that went hunting with the horde come back to proudly show off their loot.
    const loot = state.ratLoot || [];
    state.ratLoot = [];
    loot.forEach((item, i) => {
      const r = this.rats[i]; if (!r) { this.applyLoot(item); return; }
      r.obj.position.set((i - (Math.min(loot.length, this.rats.length) - 1) / 2) * 1.1, 0, 1.0);
      r.loot = item; r.state = 'show';
      const disp = new THREE.Group();
      if (item.kind === 'gold') {
        const coin = new THREE.Mesh(new THREE.CylinderGeometry(0.12, 0.12, 0.03, 14), new THREE.MeshStandardMaterial({ color: 0xffd34d, emissive: 0x6a4a00, metalness: 0.8, roughness: 0.3 }));
        coin.rotation.x = Math.PI / 2; disp.add(coin);
        const l = labelSprite(`+${item.amount}g`, '#ffd34d', 0.8); l.position.y = 0.3; disp.add(l);
      } else {
        const m = partMesh(item.part.type, { seed: item.part.seed, element: item.part.element, size: item.part.size });
        m.scale.setScalar(sizeScale(item.part.size) * 0.4); disp.add(m);
      }
      disp.position.set(0, 0.62, 0.15);
      r.obj.add(disp); r.disp = disp;
    });
  }

  applyLoot(item, r) {
    if (item.kind === 'gold') { addGold(item.amount); this.hooks.toast(`The rat proudly drops ${item.amount} gold at your feet!`); sfx.coin(); }
    else {
      const p = item.part;
      const pos = r ? r.obj.position : this.camera.position;
      p.x = pos.x + rand(-0.3, 0.3); p.z = pos.z + rand(0.4, 0.8); p.rot = rand(0, 6.28);
      state.groundParts.push(p);
      if (this.running) this.addPartObj(p);
      this.hooks.toast('The rat proudly presents a body part!');
    }
  }

  claimLoot(r, silent) {
    const item = r.loot; if (!item) return;
    r.loot = null;
    if (r.disp) { r.obj.remove(r.disp); r.disp = null; }
    if (r.state === 'show') r.state = 'seek';
    if (silent) { if (item.kind === 'gold') addGold(item.amount); else { item.part.x = r.obj.position.x; item.part.z = r.obj.position.z; state.groundParts.push(item.part); } }
    else this.applyLoot(item, r);
  }

  rebuildHand() {
    this.hand.clear();
    this.carry.forEach((p, i) => {
      const m = partMesh(p.type, { seed: p.seed, element: p.element, size: p.size });
      m.scale.setScalar(sizeScale(p.size) * 0.35);
      m.position.set(-i * 0.12, i * 0.08, 0);
      this.hand.add(m);
    });
  }

  // ---------- interaction ----------
  lookTarget() {
    const cam = this.camera.position;
    const dir = new THREE.Vector3(0, 0, -1).applyEuler(this.camera.rotation);
    let best = null, bestScore = -Infinity;
    const consider = (kind, obj, pos, reach = REACH, minCos = 0.9) => {
      const v = new THREE.Vector3().subVectors(pos, cam);
      const d = v.length();
      if (d > reach) return;
      const c = v.normalize().dot(dir);
      if (c < minCos) return;
      const score = c * 2 - d * 0.1;
      if (score > bestScore) { bestScore = score; best = { kind, obj }; }
    };
    for (let i = 0; i < benchCount(); i++) { const bp = benchPos(i); consider('bench', i, new THREE.Vector3(bp.x, 1.2, bp.z), 3.4, 0.8); }
    for (const g of this.partObjs.values()) if (!g.userData.rise) consider('part', g, g.position);
    for (const r of this.rats) consider('rat', r, new THREE.Vector3(r.obj.position.x, 0.25, r.obj.position.z), REACH, 0.92);
    return best;
  }

  interact() {
    const t = this.lookTarget();
    if (!t) return;
    if (t.kind === 'part') this.pickUp(t.obj.userData.part);
    else if (t.kind === 'rat') this.petRat(t.obj);
    else if (t.kind === 'bench') {
      if (this.carry.length) this.deposit(t.obj);
      else if (this.benchFull(t.obj)) { /* stitching is handled in update while E is held */ }
      else this.hooks.toast('The mannequin is waiting for body parts.');
    }
  }

  pickUp(p) {
    if (this.carry.length >= carryCapacity()) { this.hooks.toast(`Your hands are full (${carryCapacity()}). Bring parts to the bench or drop one with Q.`); sfx.wrong(); return; }
    this.carry.push(p);
    state.groundParts = state.groundParts.filter(g => g.id !== p.id);
    this.removePartObj(p);
    for (const r of this.rats) if (r.target === p) { r.target = null; r.state = 'seek'; }
    this.rebuildHand();
    sfx.pickup();
  }

  dropPart() {
    const p = this.carry.pop();
    if (!p) return;
    const dir = new THREE.Vector3(0, 0, -1.2).applyAxisAngle(new THREE.Vector3(0, 1, 0), this.yaw);
    p.x = this.camera.position.x + dir.x; p.z = this.camera.position.z + dir.z;
    state.groundParts.push(p);
    this.addPartObj(p);
    this.rebuildHand();
    sfx.drop();
  }

  fitReason(p, b) {
    if (p.type === 'brain') return b.parts.brain ? 'This mannequin already has a brain.' : null;
    const group = p.type.startsWith('arm') ? ARM_KEYS : p.type.startsWith('leg') ? LEG_KEYS : null;
    if (group) {
      if (group.filter(k => b.parts[k]).length >= 2) return `This mannequin already has two ${p.type.startsWith('arm') ? 'arms' : 'legs'}.`;
      return null; // a second limb from the same side is allowed: clumsy and lower quality
    }
    if (b.parts[p.type]) return `This mannequin already has ${PART_INFO[p.type].name.toLowerCase()}.`;
    return null;
  }

  anyBenchFits(p) {
    for (let i = 0; i < benchCount(); i++) if (!this.fitReason(p, state.benches[i])) return true;
    return false;
  }

  deposit(i) {
    const b = state.benches[i];
    let placed = 0, reason = null;
    const keep = [];
    for (const p of this.carry) {
      const r = this.fitReason(p, b);
      if (r) { keep.push(p); reason = r; continue; }
      if (p.type === 'torso' || (!b.size && p.type !== 'brain')) b.size = p.size;
      const slot = (b.parts[p.type] && EXTRA_OF[p.type]) ? EXTRA_OF[p.type] : p.type;
      b.parts[slot] = { size: p.size, element: p.element, seed: p.seed };
      placed++;
    }
    this.carry = keep;
    this.rebuildHand();
    if (placed) { this.rebuildMannequin(); sfx.deposit(); }
    if (reason) { this.hooks.toast(reason); if (!placed) sfx.wrong(); }
    if (this.benchFull(i) && placed) {
      const q = benchQuality(b);
      this.hooks.toast(q < 0.995 ? `All parts in place. Mismatched sizes make it ${Math.round((1 - q) * 100)}% weaker. Hold E to stitch it anyway.` : 'A perfect fit! Hold E at the bench to stitch and zap it to life.');
    }
  }

  clearBench() {
    const t = this.lookTarget();
    if (!t || t.kind !== 'bench') return;
    const i = t.obj, b = state.benches[i], bp0 = benchPos(i);
    const keys = Object.keys(b.parts);
    if (!keys.length) return;
    for (const k of keys) {
      const bp = b.parts[k];
      const p = { id: state.nextPartId++, type: baseType(k), size: bp.size, element: bp.element, seed: bp.seed, x: bp0.x + rand(-1.5, 1.5), z: bp0.z + rand(1.3, 2.6), rot: rand(0, 6.28) };
      state.groundParts.push(p); this.addPartObj(p);
    }
    state.benches[i] = { size: 0, parts: {} };
    this.rebuildMannequin();
    sfx.drop();
    this.hooks.toast('You pulled every part off the mannequin.');
  }

  benchFull(i) { return benchProgress(state.benches[i]).full; }

  completeStitch(i) {
    this.stitchProgress = 0;
    const bp0 = benchPos(i);
    this.flash = 1;
    sfx.zap();
    setTimeout(() => sfx.groan(), 500);
    // lightning bolt points
    const pts = [];
    let x = bp0.x + 1.8, y = 6, z = bp0.z - 0.8;
    pts.push(new THREE.Vector3(x, 25, z));
    for (let i = 0; i < 10; i++) { pts.push(new THREE.Vector3(x + rand(-1, 1), 25 - i * 2.2, z + rand(-1, 1))); }
    pts.push(new THREE.Vector3(bp0.x, 1.8, bp0.z));
    this.bolt.geometry.dispose();
    this.bolt.geometry = new THREE.BufferGeometry().setFromPoints(pts);
    this.bolt.visible = true;
    if (document.pointerLockElement) document.exitPointerLock();
    this.hooks.onStitched(i);
  }

  petRat(r) {
    if (r.happy > 0 && r.pets > 4) return;
    r.happy = 20; r.pets = (r.pets || 0) + 1;
    sfx.squeak();
    for (let i = 0; i < 3; i++) {
      const h = labelSprite('\u2665', '#ff6b9a', 0.8);
      h.material = h.material.clone();
      h.position.set(rand(-0.2, 0.2), 0.6, rand(-0.2, 0.2));
      h.userData.life = 1.2 + i * 0.2;
      r.obj.add(h); r.hearts.push(h);
    }
    if (r.state === 'wait') r.wait = 0;
    if (r.loot) this.claimLoot(r);
    else this.hooks.toast('The rat squeaks happily. It runs faster for a while!');
  }

  // ---------- simulation ----------
  update(dt) {
    if (!this.running) return;
    const t = performance.now() / 1000;
    if (!this.paused) {
      this.time -= dt;
      this.movePlayer(dt);
      this.spawnTimer += dt;
      if (this.spawnTimer >= spawnInterval()) {
        this.spawnTimer = 0;
        this.ensureFullSet(true);
        if (state.groundParts.length < MAX_GROUND) {
          const p = this.makePart(true); state.groundParts.push(p); this.addPartObj(p, true);
        }
      }
      this.updateRats(dt, t);
      // stitching
      const target = this.lookTarget();
      if (this.keys.e && target && target.kind === 'bench' && this.benchFull(target.obj) && !this.carry.length) {
        this.stitchProgress += dt / stitchTime();
        if (this.stitchProgress >= 1) { this.keys.e = false; this.completeStitch(target.obj); }
      } else this.stitchProgress = Math.max(0, this.stitchProgress - dt);
      this.hud(target);
      if (this.time <= 0) { this.time = 0; this.hooks.onDayEnd(); }
    }
    // animations
    for (const g of this.partObjs.values()) {
      if (g.userData.rise) { g.position.y += dt * 1.2; if (g.position.y >= 0.15) { g.position.y = 0.15; g.userData.rise = false; } }
    }
    this.lineup.children.forEach(b => { b.rotation.z = Math.sin(t * 1.3 + b.userData.phase) * 0.05; });
    if (this.flash > 0) {
      this.flash = Math.max(0, this.flash - dt * 1.5);
      this.zapLight.intensity = this.flash * 400 * (Math.random() < 0.5 ? 1 : 0.3);
      this.bolt.visible = this.flash > 0.4;
    }
    // sky: the day dims to dusk as time runs out
    const f = Math.max(0, this.time / DAY_SECONDS);
    const sky = new THREE.Color(0x0b1020).lerp(new THREE.Color(0x2a3550), f * 0.8).lerp(new THREE.Color(0x40203a), (1 - f) * 0.4);
    this.scene.background.copy(sky); this.scene.fog.color.copy(sky);
    this.lantern.intensity = 16 + Math.sin(t * 9) * 1.5 + Math.random();
    this.hand.position.y = -0.32 + Math.sin(t * 2) * 0.01;
    this.renderer.render(this.scene, this.camera);
  }

  movePlayer(dt) {
    const k = this.keys;
    const fwd = (k.w || k.arrowup ? 1 : 0) - (k.s || k.arrowdown ? 1 : 0);
    const side = (k.d || k.arrowright ? 1 : 0) - (k.a || k.arrowleft ? 1 : 0);
    const speed = walkSpeed() * (k.shift ? 1.35 : 1);
    const cos = Math.cos(this.yaw), sin = Math.sin(this.yaw);
    let dx = (-sin * fwd + cos * side), dz = (-cos * fwd - sin * side);
    const len = Math.hypot(dx, dz);
    const p = this.camera.position;
    if (len > 0) {
      p.x += dx / len * speed * dt; p.z += dz / len * speed * dt;
      p.y = 1.7 + Math.abs(Math.sin(performance.now() / 160)) * 0.05;
    }
    p.x = Math.max(-BOUNDS, Math.min(BOUNDS, p.x));
    p.z = Math.max(-BOUNDS, Math.min(BOUNDS, p.z));
    // bench collision (box)
    for (let i = 0; i < benchCount(); i++) {
      const bc = benchPos(i), bx = p.x - bc.x, bz = p.z - bc.z;
      if (Math.abs(bx) < 1.9 && Math.abs(bz) < 1.1) {
        if (1.9 - Math.abs(bx) < 1.1 - Math.abs(bz)) p.x = bc.x + Math.sign(bx || 1) * 1.9;
        else p.z = bc.z + Math.sign(bz || 1) * 1.1;
      }
    }
    for (const t of this.tombs) {
      const ddx = p.x - t.x, ddz = p.z - t.z, d = Math.hypot(ddx, ddz);
      if (d < 0.65 && d > 0) { p.x = t.x + ddx / d * 0.65; p.z = t.z + ddz / d * 0.65; }
    }
    this.camera.rotation.set(this.pitch, this.yaw, 0);
  }

  updateRats(dt, t) {
    const claimed = new Set(this.rats.map(r => r.target && r.target.id));
    for (const r of this.rats) {
      const o = r.obj;
      if (r.happy > 0) r.happy -= dt;
      const spd = ratSpeed() * (r.happy > 0 ? 1.5 : 1);
      let goal = null, wiggle = 6;
      if (r.state === 'seek') {
        if (!r.target || !this.partObjs.has(r.target.id)) {
          // prefer parts that fit the mannequin, far from the bench
          let best = null, bestD = Infinity;
          for (const p of state.groundParts) {
            if (claimed.has(p.id)) continue;
            if (Math.abs(p.x - BENCH.x) < benchCount() * 2.4 + 2 && Math.abs(p.z - BENCH.z) < 5) continue;
            let d = Math.hypot(p.x - o.position.x, p.z - o.position.z);
            if (this.anyBenchFits(p)) d *= 0.4;
            if (d < bestD) { bestD = d; best = p; }
          }
          r.target = best;
          if (best) claimed.add(best.id);
        }
        if (r.target) {
          goal = new THREE.Vector3(r.target.x, 0, r.target.z);
          if (o.position.distanceTo(goal) < 0.4) {
            const p = r.target;
            state.groundParts = state.groundParts.filter(g => g.id !== p.id);
            const g = this.partObjs.get(p.id);
            this.partObjs.delete(p.id);
            this.scene.remove(g);
            g.position.set(0, 0.1, -0.5); g.rotation.set(0, 0, 0); g.scale.setScalar(0.7);
            o.add(g);
            r.carried = g; r.part = p; r.target = null; r.state = 'drag';
          }
        } else {
          if (!r.wander || o.position.distanceTo(r.wander) < 0.5) r.wander = new THREE.Vector3(RAT_DROP.x + rand(-4, 4), 0, RAT_DROP.z + rand(-4, 4));
          goal = r.wander;
        }
      } else if (r.state === 'drag') {
        wiggle = 14;
        goal = RAT_DROP.clone().add(new THREE.Vector3(Math.sin(r.obj.id) * 1.2, 0, Math.cos(r.obj.id) * 1.2));
        if (o.position.distanceTo(goal) < 0.4) {
          const p = r.part;
          o.remove(r.carried); r.carried = null; r.part = null;
          p.x = o.position.x + rand(-0.4, 0.4); p.z = o.position.z + rand(0.2, 0.6); p.rot = rand(0, 6.28);
          state.groundParts.push(p); this.addPartObj(p);
          r.state = 'wait'; r.wait = 2.5;
        }
      } else if (r.state === 'show') {
        wiggle = 20;
        const cp = this.camera.position;
        o.rotation.y = Math.atan2(cp.x - o.position.x, cp.z - o.position.z);
      } else if (r.state === 'wait') {
        wiggle = 20;
        r.wait -= dt;
        // look at the player hopefully
        const cp = this.camera.position;
        o.rotation.y = Math.atan2(cp.x - o.position.x, cp.z - o.position.z);
        if (r.wait <= 0) r.state = 'seek';
      }
      if (goal) {
        const dx = goal.x - o.position.x, dz = goal.z - o.position.z, d = Math.hypot(dx, dz);
        if (d > 0.05) {
          const step = Math.min(d, spd * dt * (r.state === 'drag' ? 0.7 : 1));
          o.position.x += dx / d * step; o.position.z += dz / d * step;
          o.rotation.y = Math.atan2(dx, dz);
        }
        o.position.y = Math.abs(Math.sin(t * 14 + o.id)) * 0.04;
      }
      // tail wiggle
      let seg = o.userData.tail, i = 0;
      while (seg) { seg.rotation.y = Math.sin(t * wiggle + i * 0.8) * 0.35; seg = seg.children.find(c => c.isGroup); i++; }
      // hearts
      r.hearts = r.hearts.filter(h => {
        h.userData.life -= dt; h.position.y += dt * 0.6;
        h.material.opacity = Math.max(0, Math.min(1, h.userData.life));
        if (h.userData.life <= 0) { o.remove(h); return false; }
        return true;
      });
    }
  }

  hud(target) {
    let tip = '';
    if (target) {
      if (target.kind === 'part') {
        const p = target.obj.userData.part;
        const sz = lvl('lens') ? `${SIZE_NAMES[p.size]} (${p.size})` : 'size unknown';
        const el = p.element ? `${ELEMENTS[p.element].name} ` : '';
        const fit = !this.anyBenchFits(p);
        tip = `[E] Pick up ${el}${PART_INFO[p.type].name}, ${sz}${fit ? '  (every mannequin has this slot filled)' : ''}`;
      } else if (target.kind === 'rat') tip = '[E] Pet the rat';
      else if (target.kind === 'bench') {
        const bb = state.benches[target.obj];
        if (this.carry.length) tip = '[E] Place parts on this mannequin';
        else if (this.benchFull(target.obj)) tip = `[Hold E] Stitch it (quality ${Math.round(benchQuality(bb) * 100)}%)`;
        else tip = Object.keys(bb.parts).length ? '[R] Pull all parts off this mannequin' : 'Mannequin: bring it any body parts';
      }
    }
    this.hooks.onHud({
      time: this.time,
      carry: this.carry,
      capacity: carryCapacity(),
      benches: state.benches.slice(0, benchCount()),
      tip,
      stitch: this.stitchProgress,
    });
  }
}

export { displayName };
