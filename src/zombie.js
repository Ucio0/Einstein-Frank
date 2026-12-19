// Zombie creation and stat calculation.
import { SLOTS, EXTRA_SLOTS, PASSIVES, CLASSES, MUTATIONS, NAMES } from './data.js';
import { state, lvl, statMult, mismatchPenalty } from './state.js';

const pick = arr => arr[Math.floor(Math.random() * arr.length)];

export const ARM_KEYS = ['armL', 'armR', 'armL2', 'armR2'];
export const LEG_KEYS = ['legL', 'legR', 'legL2', 'legR2'];
const present = (parts, keys) => keys.filter(k => parts[k]);
const avgSize = (parts, keys) => { const ks = present(parts, keys); return ks.reduce((a, k) => a + parts[k].size, 0) / (ks.length || 1); };
const spread = (parts, keys) => { const sizes = present(parts, keys).map(k => parts[k].size); return Math.max(...sizes) - Math.min(...sizes); };

// How many of the 9 required slots a mannequin has filled. A zombie needs exactly two arms
// and two legs, and it does not matter which side they are from.
export function benchProgress(bench) {
  const p = bench.parts;
  let have = ['head', 'ears', 'eyes', 'mouth', 'torso'].filter(k => p[k]).length;
  have += Math.min(2, present(p, ARM_KEYS).length) + Math.min(2, present(p, LEG_KEYS).length);
  return { have, total: 9, full: have === 9 };
}

export function detectMutations(parts) {
  const sz = k => parts[k].size;
  const T = sz('torso');
  const legs = avgSize(parts, LEG_KEYS);
  const arms = avgSize(parts, ARM_KEYS);
  const out = [];
  if (legs >= T + 1) out.push('tall');
  if (legs <= T - 1) out.push('stubby');
  if (T >= Math.max(arms, legs) + 1) out.push('fat');
  if (arms >= T + 1) out.push('brute');
  if (sz('head') >= T + 1) out.push('bobble');
  if (spread(parts, LEG_KEYS) >= 1 || spread(parts, ARM_KEYS) >= 1) out.push('lopsided');
  return out;
}

// Mismatched sizes make a clumsy, weaker zombie. Quality scales every stat.
export function qualityOf(sizes) {
  const t = sizes.torso;
  let diff = 0, extras = 0;
  for (const k of [...SLOTS, ...EXTRA_SLOTS]) if (sizes[k]) diff += Math.abs(sizes[k] - t);
  for (const k of EXTRA_SLOTS) if (sizes[k]) extras++;
  return Math.max(0.35, 1 - mismatchPenalty() * diff - 0.15 * extras);
}
export function benchQuality(bench) {
  if (!bench.size) return 1;
  const sizes = {};
  for (const k of [...SLOTS, ...EXTRA_SLOTS]) if (bench.parts[k]) sizes[k] = bench.parts[k].size;
  sizes.torso = bench.parts.torso ? bench.parts.torso.size : bench.size;
  return qualityOf(sizes);
}

export function createZombie(bench, name, cls) {
  const parts = {};
  for (const k of [...SLOTS, ...EXTRA_SLOTS]) {
    const p = bench.parts[k];
    if (p) parts[k] = { size: p.size, element: p.element || null, level: 0 };
  }
  const brain = bench.parts.brain ? { size: bench.parts.brain.size, level: 0 } : null;
  const z = {
    id: state.nextZombieId++,
    name: (name || '').trim().slice(0, 20),
    cls: cls || 'brawler',
    parts,
    brain,
    mutations: detectMutations(parts),
    quality: qualityOf(Object.fromEntries(Object.keys(parts).map(k => [k, parts[k].size]))),
    passives: [pick(Object.keys(PASSIVES))],
    level: 1,
    xp: 0,
    hunts: 0,
    kills: 0,
    born: state.day,
  };
  return z;
}

export function randomName() { return pick(NAMES); }

export function intelligence(z) {
  if (!z.brain) return 0;
  return 8 * z.brain.size + 12 * z.brain.level;
}

export function refuseChance(z) {
  return Math.max(0, Math.min(0.5, (intelligence(z) - 25) / 150));
}
export function desertChance(z) {
  const i = intelligence(z);
  return i >= 90 ? Math.min(0.4, (i - 80) / 300) : 0;
}

export function xpToLevel(z) { return 2 + z.level * 2; }

export function isMatching(z) {
  const s = z.parts.torso.size;
  return Object.keys(z.parts).every(k => z.parts[k].size === s);
}

export function zombieStats(z) {
  const p = k => z.parts[k].size * (1 + 0.25 * z.parts[k].level);
  const has = k => !!z.parts[k];
  const armKeys = present(z.parts, ARM_KEYS), legKeys = present(z.parts, LEG_KEYS);
  let hp = 4 * legKeys.reduce((a, k) => a + p(k), 0) + 14 * p('torso') + 5 * p('head');
  let atk = 2.5 * armKeys.reduce((a, k) => a + p(k), 0) + 1.5 * p('mouth');
  let speed = 30 + 5 * legKeys.reduce((a, k) => a + p(k), 0) / (legKeys.length || 1);
  // Two limbs from the same side make the zombie clumsy (qualityOf adds the quality penalty).
  const extras = EXTRA_SLOTS.filter(has).length;
  speed *= Math.pow(0.92, extras);
  let crit = 0.03 * p('eyes');
  let dodge = 0.015 * p('ears') * Math.pow(0.5, extras);
  let defense = 0;
  const int = intelligence(z);
  const brainMult = 1 + int / 100;
  hp *= brainMult; atk *= brainMult;

  const c = CLASSES[z.cls] || CLASSES.brawler;
  hp *= c.hp; atk *= c.atk;
  const muts = z.mutations;
  if (muts.includes('tall')) speed *= 1.5;
  if (muts.includes('fat')) hp *= 2;
  if (muts.includes('brute')) atk *= 1.5;
  if (muts.includes('bobble')) crit += 0.15;
  if (muts.includes('lopsided')) { speed *= 0.85; atk *= 1.25; }
  if (muts.includes('stubby')) { speed *= 0.75; defense += 0.2; }

  const pas = z.passives;
  if (pas.includes('ferocious')) atk *= 1.1;
  if (pas.includes('thickhide')) defense += 0.1;
  if (pas.includes('stride')) speed *= 1.15;
  if (pas.includes('matching') && isMatching(z)) { hp *= 1.15; atk *= 1.15; speed *= 1.15; }

  const q = z.quality == null ? 1 : z.quality;
  hp *= q; atk *= q; speed *= 0.5 + 0.5 * q;
  const levelMult = 1 + 0.1 * (z.level - 1);
  hp *= levelMult * (1 + 0.1 * lvl('hp')) * statMult();
  atk *= levelMult * (1 + 0.1 * lvl('atk')) * statMult();

  const elements = [];
  for (const k of ['armL', 'armR', 'armL2', 'armR2']) if (z.parts[k] && z.parts[k].element) elements.push({ type: z.parts[k].element, power: p(k) });

  return {
    hp: Math.round(hp), atk: Math.round(atk * 10) / 10, speed: Math.round(speed),
    crit: Math.min(0.75, crit), dodge: Math.min(0.5, dodge), defense: Math.min(0.6, defense),
    range: c.range, taunt: !!c.taunt || muts.includes('fat'), heals: !!c.heals,
    int, elements,
  };
}

export function partUpgradeCost(z, slot) {
  const part = slot === 'brain' ? z.brain : z.parts[slot];
  return Math.ceil(25 * part.size * Math.pow(part.level + 1, 2.2));
}

export function displayName(z) { return z.name || `Nameless #${z.id}`; }

export function mutationNames(z) { return z.mutations.map(m => MUTATIONS[m].name); }
