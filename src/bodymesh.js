// Procedural low-poly meshes for body parts, zombies, rats and labels.
import * as THREE from 'three';
import { ELEMENTS, SIZE_COLORS, EXTRA_SLOTS, baseType } from './data.js';

export const sizeScale = s => 0.7 + 0.15 * s;

const FLESH = [0x8fa37a, 0x9aa886, 0x7f9a6e, 0xa3a07f, 0x889c8a];
// Size set colors (tiny gray, small green, medium blue, large purple, huge orange)
const SIZE_HEX = [0x8fa37a, 0x9a9aa8, 0x46b04f, 0x3a82d6, 0x8a52d6, 0xe0762a];
const geo = {
  torso: new THREE.BoxGeometry(0.6, 0.8, 0.35),
  head: new THREE.SphereGeometry(0.25, 12, 10),
  ear: new THREE.SphereGeometry(0.08, 8, 6),
  eye: new THREE.SphereGeometry(0.06, 8, 6),
  pupil: new THREE.SphereGeometry(0.03, 6, 5),
  mouth: new THREE.BoxGeometry(0.2, 0.06, 0.06),
  tooth: new THREE.BoxGeometry(0.03, 0.04, 0.02),
  arm: new THREE.CylinderGeometry(0.08, 0.07, 0.75, 8),
  hand: new THREE.SphereGeometry(0.09, 8, 6),
  leg: new THREE.CylinderGeometry(0.12, 0.09, 0.85, 8),
  foot: new THREE.BoxGeometry(0.16, 0.08, 0.26),
  brain: new THREE.IcosahedronGeometry(0.2, 1),
  stitch: new THREE.BoxGeometry(0.62, 0.02, 0.02),
};
const matCache = new Map();
function mat(color, emissive = 0, ghost = false) {
  const key = `${color}-${emissive}-${ghost}`;
  if (!matCache.has(key)) {
    matCache.set(key, ghost
      ? new THREE.MeshBasicMaterial({ color: 0x9ff7ff, transparent: true, opacity: 0.18, wireframe: true })
      : new THREE.MeshStandardMaterial({ color, emissive, emissiveIntensity: emissive ? 0.8 : 0, roughness: 0.9, flatShading: true }));
  }
  return matCache.get(key);
}
const fleshFor = seed => FLESH[Math.abs(seed | 0) % FLESH.length];
const elementEmissive = el => el ? new THREE.Color(ELEMENTS[el].color).getHex() : 0;

function mesh(g, m, x = 0, y = 0, z = 0) {
  const o = new THREE.Mesh(g, m); o.position.set(x, y, z); return o;
}

// Builds one part centered at the origin, in its "worn" orientation.
export function partMesh(slot, { seed = 0, element = null, ghost = false, size = 0 } = {}) {
  const type = baseType(slot);
  const flesh = mat(size ? SIZE_HEX[size] : fleshFor(seed), 0, ghost);
  const g = new THREE.Group();
  switch (type) {
    case 'torso':
      g.add(mesh(geo.torso, flesh));
      if (!ghost) { const s = mesh(geo.stitch, mat(0x222222)); s.position.set(0, 0.1, 0.18); g.add(s); }
      break;
    case 'head': g.add(mesh(geo.head, flesh)); break;
    case 'ears': g.add(mesh(geo.ear, flesh, -0.26, 0, 0), mesh(geo.ear, flesh, 0.26, 0, 0)); g.children.forEach(c => c.scale.set(0.6, 1.2, 1)); break;
    case 'eyes': {
      const white = mat(0xf2f0e0, 0, ghost), black = mat(0x111111, 0, ghost);
      g.add(mesh(geo.eye, white, -0.09, 0, 0), mesh(geo.eye, white, 0.09, 0, 0));
      g.add(mesh(geo.pupil, black, -0.09, 0, 0.05), mesh(geo.pupil, black, 0.1, 0.01, 0.05));
      break;
    }
    case 'mouth': {
      g.add(mesh(geo.mouth, mat(0x6b1f1f, 0, ghost)));
      if (!ghost) for (let i = -2; i <= 2; i++) g.add(mesh(geo.tooth, mat(0xe8e0b0), i * 0.04, 0.03, 0.03));
      break;
    }
    case 'armL': case 'armR': {
      const em = elementEmissive(element);
      const m = em ? mat(em, em, ghost) : flesh;
      g.add(mesh(geo.arm, flesh), mesh(geo.hand, m, 0, -0.42, 0));
      break;
    }
    case 'legL': case 'legR':
      g.add(mesh(geo.leg, flesh), mesh(geo.foot, mat(0x2a2420, 0, ghost), 0, -0.44, 0.05));
      break;
    case 'brain': g.add(mesh(geo.brain, mat(0xf2a0b8, 0x401020, ghost))); break;
  }
  return g;
}

// Where each part sits on a body (unit scale).
const LAYOUT = {
  torso: [0, 1.3, 0], head: [0, 1.95, 0], ears: [0, 1.97, 0], eyes: [0, 2.0, 0.22], mouth: [0, 1.86, 0.22],
  armL: [-0.42, 1.32, 0], armR: [0.42, 1.32, 0], legL: [-0.17, 0.45, 0], legR: [0.17, 0.45, 0], brain: [0, 2.22, 0],
  armL2: [-0.62, 1.25, 0.12], armR2: [0.62, 1.25, 0.12], legL2: [-0.32, 0.45, 0.14], legR2: [0.32, 0.45, 0.14],
};

// parts: { slot: {size, element, seed} }. ghostSize: draw empty slots as wireframe at this size.
export function bodyMesh(parts, { ghostSize = 0, seed = 0, wide = 1 } = {}) {
  const g = new THREE.Group();
  for (const slot of Object.keys(LAYOUT)) {
    const p = parts[slot];
    if (!p && (!ghostSize || slot === 'brain' || EXTRA_SLOTS.includes(slot))) continue;
    const size = p ? p.size : ghostSize;
    const m = partMesh(slot, { seed: seed + slot.length, element: p && p.element, ghost: !p, size: p ? p.size : 0 });
    const s = sizeScale(size);
    m.scale.setScalar(s);
    const [x, y, z] = LAYOUT[slot];
    m.position.set(x * wide, y, z);
    if (slot === 'torso') m.scale.x *= wide;
    if (EXTRA_SLOTS.includes(slot)) m.scale.multiplyScalar(0.9);
    g.add(m);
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
