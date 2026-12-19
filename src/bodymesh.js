// Procedural low-poly meshes for body parts, zombies, rats and labels.
import * as THREE from 'three';
import { ELEMENTS, SIZE_COLORS, EXTRA_SLOTS, baseType } from './data.js';

export const sizeScale = s => 0.7 + 0.15 * s;

// Ghoul style: gaunt, hunched, rotten flesh with ribs, claws and glowing red eyes.
// Skin is tinted toward the part's size color and rags are dyed in it, so size sets stay easy to spot.
const SKIN = 0x6f7d66;
// Size set colors (tiny gray, small green, medium blue, large purple, huge orange)
const SIZE_HEX = [0x8fa37a, 0x9a9aa8, 0x46b04f, 0x3a82d6, 0x8a52d6, 0xe0762a];
const V = (x, y, z) => new THREE.Vector3(x, y, z);

const matCache = new Map();
function cached(key, make) { if (!matCache.has(key)) matCache.set(key, make()); return matCache.get(key); }
const GHOST = () => cached('ghost', () => new THREE.MeshBasicMaterial({ color: 0x9ff7ff, transparent: true, opacity: 0.18, wireframe: true }));
const std = (color, o = {}) => cached(`std-${color}-${JSON.stringify(o)}`, () => new THREE.MeshStandardMaterial({ color, roughness: 0.95, flatShading: true, ...o }));
const basic = color => cached(`basic-${color}`, () => new THREE.MeshBasicMaterial({ color }));
function skinMat(size, k = 0.2) { return std(new THREE.Color(SKIN).lerp(new THREE.Color(SIZE_HEX[size]), k).getHex()); }
function ragMat(size) { return std(new THREE.Color(SIZE_HEX[size]).multiplyScalar(0.75).getHex(), { roughness: 1, side: THREE.DoubleSide }); }
const BONE = () => std(0xd8d0b0, { roughness: 0.6, flatShading: false });
const WOUND = () => std(0x5a1414, { roughness: 0.4, emissive: 0x200000, flatShading: false });
const DARK = () => std(0x0a0806);
const CLAW = () => std(0x1e1a14);

// Lumpy geometry, cached so rebuilding bodies stays cheap.
const geoCache = new Map();
function lumpy(key, make, amt, seed) {
  if (!geoCache.has(key)) {
    const g = make(); const p = g.attributes.position;
    let s = seed; const r = () => (s = (s * 16807) % 2147483647) / 2147483647 - 0.5;
    // Jitter shared vertices identically so the surface stays closed.
    const seen = new Map();
    for (let i = 0; i < p.count; i++) {
      const k = `${p.getX(i).toFixed(4)},${p.getY(i).toFixed(4)},${p.getZ(i).toFixed(4)}`;
      if (!seen.has(k)) seen.set(k, [r() * amt, r() * amt, r() * amt]);
      const [dx, dy, dz] = seen.get(k);
      p.setXYZ(i, p.getX(i) + dx, p.getY(i) + dy, p.getZ(i) + dz);
    }
    g.computeVertexNormals(); geoCache.set(key, g);
  }
  return geoCache.get(key);
}
const geo = (key, make) => cached('geo-' + key, make);

function mesh(g, m, x = 0, y = 0, z = 0) { const o = new THREE.Mesh(g, m); o.position.set(x, y, z); return o; }
function ball(r, m, p, sx = 1, sy = 1, sz = 1, ws = 10) {
  const o = mesh(geo(`ball${r}-${ws}`, () => new THREE.SphereGeometry(r, ws, Math.round(ws * 0.75))), m);
  o.position.copy(p); o.scale.set(sx, sy, sz); return o;
}
// A tapered limb segment between two points.
function seg(a, b, r1, r2, m, radial = 7) {
  const len = a.distanceTo(b);
  const o = new THREE.Mesh(geo(`seg${r1}-${r2}-${len.toFixed(3)}-${radial}`, () => new THREE.CylinderGeometry(r2, r1, len, radial, 1)), m);
  o.position.copy(a).add(b).multiplyScalar(0.5);
  o.quaternion.setFromUnitVectors(V(0, 1, 0), b.clone().sub(a).normalize());
  return o;
}
function rag(key, rTop, rBot, h, m, seed) {
  return mesh(lumpy(`rag-${key}`, () => new THREE.CylinderGeometry(rTop, rBot, h, 7, 2, true), 0.06, seed), m);
}
const elementHex = el => el ? new THREE.Color(ELEMENTS[el].color).getHex() : 0;

// Builds one part at unit scale, centered at the origin, in its "worn" orientation.
export function partMesh(slot, { element = null, ghost = false, size = 0 } = {}) {
  const type = baseType(slot);
  const sz = size || 3;
  const G = ghost ? GHOST() : null;
  const skin = G || skinMat(sz), headSkin = G || skinMat(sz, 0.35), cloth = G || ragMat(sz);
  const bone = G || BONE(), wound = G || WOUND(), dark = G || DARK();
  const g = new THREE.Group();
  switch (type) {
    case 'torso': {
      const t = mesh(lumpy('torso', () => new THREE.CylinderGeometry(0.24, 0.17, 0.75, 10, 4), 0.03, 21), skin);
      t.scale.set(1.05, 1, 0.7); g.add(t);
      if (!ghost) {
        for (let i = 0; i < 4; i++) {
          const r = mesh(geo('rib', () => new THREE.TorusGeometry(0.2, 0.014, 5, 14, Math.PI * 0.9)), bone, 0.02, 0.17 - i * 0.09, 0.06);
          r.rotation.set(Math.PI / 2, 0, Math.PI * 0.55); r.scale.set(1.1, 0.72, 1); g.add(r);
        }
        for (let i = 0; i < 5; i++) g.add(ball(0.035, bone, V(0, 0.3 - i * 0.13, -0.14), 1, 0.7, 1, 6));
        g.add(ball(0.09, wound, V(0.07, 0.0, 0.12), 1.1, 1.6, 0.5, 8));
        g.add(rag('torso', 0.22, 0.3, 0.4, cloth, 9).translateY(-0.35));
      }
      break;
    }
    case 'head': {
      const h = mesh(lumpy('head', () => new THREE.SphereGeometry(0.22, 10, 8), 0.035, 31), headSkin);
      h.scale.set(0.95, 1.15, 1); g.add(h);
      if (!ghost) {
        g.add(ball(0.05, headSkin, V(0, 0.09, 0.15), 2.4, 0.5, 0.6, 8));
        for (let i = 0; i < 5; i++) { const s = mesh(geo('hair', () => new THREE.BoxGeometry(0.012, 0.22, 0.012)), std(0x202018), -0.1 + i * 0.05, 0.17, -0.08); s.rotation.set(-0.6, 0, (i - 2) * 0.25); g.add(s); }
        const band = mesh(lumpy('band', () => new THREE.CylinderGeometry(0.215, 0.215, 0.06, 10, 1, true), 0.02, 33), cloth, 0, 0.1, -0.01);
        band.rotation.x = -0.35; band.scale.set(1, 1, 1.05); g.add(band);
      }
      break;
    }
    case 'ears':
      g.add(ball(0.06, headSkin, V(-0.22, 0, 0), 0.4, 1.4, 0.9, 8));
      g.add(ball(0.055, ghost ? G : skinMat(sz, 0.5), V(0.21, 0, 0), 0.4, 1.0, 0.8, 6));
      if (!ghost) g.add(ball(0.03, wound, V(0.225, 0.02, 0), 0.5, 1, 1, 6));
      break;
    case 'eyes':
      for (const sx of [-1, 1]) {
        g.add(ball(0.055, dark, V(sx * 0.08, 0, 0), 1.1, 0.9, 0.6));
        g.add(ball(0.022, G || basic(0xff3a1a), V(sx * 0.08, 0, 0.03)));
      }
      // A ring of skin in the size color around the sockets, so loose eyes show their size.
      if (!ghost) for (const sx of [-1, 1]) g.add(ball(0.07, headSkin, V(sx * 0.08, 0, -0.025), 1.1, 0.95, 0.4, 10));
      break;
    case 'mouth': {
      g.add(mesh(geo('gap', () => new THREE.BoxGeometry(0.15, 0.06, 0.05)), dark));
      const jaw = new THREE.Group(); jaw.position.set(0, -0.03, -0.1); jaw.rotation.x = 0.35; g.add(jaw);
      jaw.add(mesh(geo('jaw', () => new THREE.BoxGeometry(0.17, 0.05, 0.17)), headSkin, 0, -0.03, 0.06));
      if (!ghost) for (let i = -3; i <= 3; i++) {
        const t = mesh(geo('tooth', () => new THREE.ConeGeometry(0.012, 0.05, 4)), bone, i * 0.02, 0.025, 0.012); t.rotation.x = Math.PI; g.add(t);
        jaw.add(mesh(geo('tooth2', () => new THREE.ConeGeometry(0.01, 0.04, 4)), bone, i * 0.021, 0.0, 0.135));
      }
      break;
    }
    case 'armL': case 'armR': {
      // Long arm hanging from the shoulder (y = +0.45) down to clawed fingers.
      const sx = type === 'armL' ? -1 : 1;
      const sh = V(0, 0.45, 0), el = V(sx * 0.1, 0.02, 0.05), wr = V(sx * 0.08, -0.4, 0.2 + sx * 0.08);
      g.add(seg(sh, el, 0.06, 0.045, skin), ball(0.055, bone, el, 1, 1, 1, 8), seg(el, wr, 0.045, 0.035, skin));
      if (!ghost) g.add(rag(`sleeve${sx}`, 0.075, 0.09, 0.2, cloth, sx + 50).translateY(0.37));
      const em = elementHex(element);
      const nail = G || (em ? std(em, { emissive: em, emissiveIntensity: 0.9 }) : CLAW());
      for (let f = -1.5; f <= 1.5; f++) {
        const tip = wr.clone().add(V(f * 0.03, -0.16, 0.04));
        g.add(seg(wr, tip, 0.014, 0.012, skin, 5));
        const c = mesh(geo('claw', () => new THREE.ConeGeometry(0.012, 0.06, 4)), nail, tip.x, tip.y - 0.025, tip.z); c.rotation.x = Math.PI; g.add(c);
      }
      if (em) g.add(ball(0.05, nail, wr, 1, 0.8, 1, 8));
      break;
    }
    case 'legL': case 'legR': {
      const sx = type === 'legL' ? -1 : 1;
      const hip = V(0, 0.45, 0), kn = V(sx * 0.05, -0.02, 0.12), an = V(sx * 0.02, -0.42, sx < 0 ? -0.06 : 0.04);
      g.add(seg(hip, kn, 0.08, 0.06, skin), ball(0.06, bone, kn, 1, 1, 1, 8), seg(kn, an, 0.06, 0.04, skin));
      if (!ghost) g.add(rag(`shorts${sx}`, 0.1, 0.13, 0.32, cloth, sx * 3 + 70).translateY(0.3));
      g.add(mesh(lumpy('foot', () => new THREE.BoxGeometry(0.1, 0.05, 0.22, 2, 1, 2), 0.015, 90), skin, an.x, an.y - 0.04, an.z + 0.06));
      break;
    }
    case 'brain': {
      const b = mesh(lumpy('brain', () => new THREE.IcosahedronGeometry(0.15, 2), 0.035, 41), G || std(0xc7748c, { roughness: 0.35, emissive: 0x401020, flatShading: false }));
      b.scale.set(1, 0.65, 1.2); g.add(b);
      break;
    }
  }
  return g;
}

// Where each part sits on a body (unit scale). Upper body slots hang off a hunched spine,
// and head slots off a neck that tilts the face back up.
const LOWER = {
  legL: [-0.15, 0.5, 0], legR: [0.15, 0.5, 0], legL2: [-0.3, 0.5, 0.12], legR2: [0.3, 0.5, 0.12],
};
const SPINE = { // relative to the hips (0, 0.95, 0)
  torso: [0, 0.38, 0], armL: [-0.33, 0.25, 0.02], armR: [0.33, 0.25, 0.02], armL2: [-0.45, 0.15, 0.12], armR2: [0.45, 0.15, 0.12],
};
const HEAD = { // relative to the neck (0, 0.78, 0) on the spine
  head: [0, 0.22, 0.04], ears: [0, 0.24, 0.02], eyes: [0, 0.25, 0.22], mouth: [0, 0.11, 0.2], brain: [0.03, 0.45, 0],
};
const ROOTS = { ...LOWER, ...SPINE, ...HEAD };
const HUNCH = 0.3, NECK = -0.35;

// parts: { slot: {size, element, seed} }. ghostSize: draw empty slots as wireframe at this size.
export function bodyMesh(parts, { ghostSize = 0, wide = 1 } = {}) {
  const g = new THREE.Group();
  const spine = new THREE.Group(); spine.position.set(0, 0.95, 0); spine.rotation.x = HUNCH; g.add(spine);
  const neck = new THREE.Group(); neck.position.set(0, 0.78, 0.02); neck.rotation.x = NECK; spine.add(neck);
  const headK = sizeScale(parts.head ? parts.head.size : ghostSize || 3);
  for (const slot of Object.keys(ROOTS)) {
    const p = parts[slot];
    if (!p && (!ghostSize || slot === 'brain' || EXTRA_SLOTS.includes(slot))) continue;
    const size = p ? p.size : ghostSize;
    const m = partMesh(slot, { element: p && p.element, ghost: !p, size });
    m.scale.setScalar(sizeScale(size));
    let [x, y, z] = ROOTS[slot];
    const parent = slot in LOWER ? g : slot in SPINE ? spine : neck;
    if (parent === neck && slot !== 'head') { y = 0.22 + (y - 0.22) * headK / sizeScale(3); z *= headK / sizeScale(3); x *= headK / sizeScale(3); }
    m.position.set(x * wide, y, z);
    if (slot === 'torso') m.scale.x *= wide;
    if (EXTRA_SLOTS.includes(slot)) m.scale.multiplyScalar(0.9);
    parent.add(m);
  }
  return g;
}

// A rat with big eyes and a wiggly tail.
export function ratMesh() {
  const g = new THREE.Group();
  const fur = new THREE.MeshStandardMaterial({ color: 0x6d6470, roughness: 1, flatShading: true });
  const pink = new THREE.MeshStandardMaterial({ color: 0xf0a0b0, roughness: 1 });
  const body = new THREE.Mesh(new THREE.SphereGeometry(0.22, 10, 8), fur); body.scale.set(0.8, 0.7, 1.3); body.position.y = 0.17;
  const head = new THREE.Mesh(new THREE.SphereGeometry(0.15, 10, 8), fur); head.position.set(0, 0.22, 0.3);
  const nose = new THREE.Mesh(new THREE.SphereGeometry(0.035, 6, 5), pink); nose.position.set(0, 0.2, 0.45);
  const eyeW = new THREE.MeshStandardMaterial({ color: 0xffffff, roughness: 0.3 });
  const eyeB = new THREE.MeshBasicMaterial({ color: 0x050505 });
  for (const sx of [-1, 1]) {
    const e = new THREE.Mesh(new THREE.SphereGeometry(0.075, 10, 8), eyeW); e.position.set(0.07 * sx, 0.28, 0.4);
    const p = new THREE.Mesh(new THREE.SphereGeometry(0.045, 8, 6), eyeB); p.position.set(0.075 * sx, 0.29, 0.46);
    const shine = new THREE.Mesh(new THREE.SphereGeometry(0.015, 5, 4), new THREE.MeshBasicMaterial({ color: 0xffffff })); shine.position.set(0.085 * sx, 0.31, 0.5);
    const ear = new THREE.Mesh(new THREE.SphereGeometry(0.08, 8, 6), pink); ear.scale.set(1, 1, 0.3); ear.position.set(0.12 * sx, 0.38, 0.25);
    g.add(e, p, shine, ear);
  }
  const tail = new THREE.Group(); tail.position.set(0, 0.14, -0.27);
  let parent = tail;
  for (let i = 0; i < 4; i++) {
    const seg = new THREE.Group(); seg.position.z = i === 0 ? 0 : -0.14;
    const c = new THREE.Mesh(new THREE.CylinderGeometry(0.02 - i * 0.003, 0.025 - i * 0.003, 0.15, 5), pink);
    c.rotation.x = Math.PI / 2; c.position.z = -0.07;
    seg.add(c); parent.add(seg); parent = seg;
  }
  g.add(body, head, nose, tail);
  g.userData.tail = tail;
  return g;
}

export function labelSprite(text, color = '#ffffff', scale = 1) {
  const c = document.createElement('canvas');
  const ctx = c.getContext('2d');
  ctx.font = 'bold 44px Georgia, serif';
  const w = Math.ceil(ctx.measureText(text).width) + 24;
  c.width = w; c.height = 64;
  ctx.font = 'bold 44px Georgia, serif';
  ctx.fillStyle = 'rgba(0,0,0,0.55)';
  ctx.fillRect(0, 0, w, 64);
  ctx.fillStyle = color; ctx.textBaseline = 'middle'; ctx.textAlign = 'center';
  ctx.fillText(text, w / 2, 34);
  const tex = new THREE.CanvasTexture(c);
  tex.colorSpace = THREE.SRGBColorSpace;
  const s = new THREE.Sprite(new THREE.SpriteMaterial({ map: tex, depthTest: false, transparent: true }));
  s.scale.set(0.4 * scale * w / 64, 0.4 * scale, 1);
  s.renderOrder = 10;
  return s;
}

export function sizeLabel(size) { return labelSprite(String(size), SIZE_COLORS[size], 0.6); }
