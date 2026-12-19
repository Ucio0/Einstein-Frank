// Game state, persistence and derived values.
import { UPGRADES, SPARK_UPGRADES, AREAS } from './data.js';

const SAVE_KEY = 'einsteinFrank.save.v1';
const SETTINGS_KEY = 'einsteinFrank.settings.v1';

export function defaultSettings() {
  return { master: 0.8, music: 0.5, sfx: 0.8, sensitivity: 1, invertY: false };
}

export function newRun(prev) {
  const sparks = prev ? prev.sparks : 0;
  const sparkUp = prev ? { ...prev.sparkUp } : {};
  const s = {
    version: 1,
    day: 1,
    gold: 100 * (sparkUp.nest || 0),
    runGold: 0,
    totalGold: prev ? prev.totalGold : 0,
    sparks,
    sparkUp,
    prestiges: prev ? prev.prestiges : 0,
    up: {},
    zombies: [],
    nextZombieId: 1,
    nextPartId: 1,
    groundParts: [],   // parts lying in the graveyard
    incomingParts: [], // parts returned from hunts, placed at dawn
    ratLoot: [],       // what the rats found during the hunt, shown off at dawn
    scatteredDay: 0,   // last day random pieces were scattered
    altar: [],         // up to two parts waiting to be sacrificed
    benches: Array.from({ length: 6 }, () => ({ size: 0, parts: {} })), // mannequins: placed parts
    unlockedAreas: ['farm'],
    alert: {}, // area id -> alert level
    stats: { zombiesMade: 0, humansEaten: 0, zombiesLost: 0 },
    phase: 'day',
    started: false,
  };
  return s;
}

export let state = null;
export let settings = defaultSettings();

export function setState(s) { state = s; }

export function load() {
  try {
    const raw = localStorage.getItem(SAVE_KEY);
    state = raw ? Object.assign(newRun(), JSON.parse(raw)) : newRun();
    delete state.bench;
    if (!Array.isArray(state.altar)) state.altar = [];
    if (!Array.isArray(state.benches) || state.benches.length < 6) state.benches = newRun().benches;
  } catch (e) {
    console.warn('Save could not be read, starting fresh', e);
    state = newRun();
  }
  try {
    const raw = localStorage.getItem(SETTINGS_KEY);
    if (raw) settings = Object.assign(defaultSettings(), JSON.parse(raw));
  } catch (e) { /* keep defaults */ }
}

export function save() {
  try {
    localStorage.setItem(SAVE_KEY, JSON.stringify(state));
  } catch (e) { console.warn('Save failed', e); }
}

export function saveSettings() {
  try { localStorage.setItem(SETTINGS_KEY, JSON.stringify(settings)); } catch (e) { /* ignore */ }
}

export function hasSave() {
  return !!localStorage.getItem(SAVE_KEY);
}

export function hardReset() {
  localStorage.removeItem(SAVE_KEY);
  localStorage.removeItem(SETTINGS_KEY);
  state = newRun();
  settings = defaultSettings();
}

export const lvl = id => state.up[id] || 0;
export const slvl = id => state.sparkUp[id] || 0;

export function upgradeCost(id) {
  const u = UPGRADES.find(u => u.id === id);
  return Math.ceil(u.cost(lvl(id)));
}
export function sparkCost(id) {
  const u = SPARK_UPGRADES.find(u => u.id === id);
  return Math.ceil(u.cost(slvl(id)));
}

// Derived gameplay values
export const carryCapacity = () => 1 + lvl('carry') + slvl('hands');
export const walkSpeed = () => 6 * (1 + 0.12 * lvl('speed'));
export const spawnInterval = () => 3.2 * Math.pow(0.85, lvl('spawn'));
export const attuneBias = () => 0.45 + 0.08 * lvl('attune');
export const stitchTime = () => 3 * Math.pow(0.8, lvl('stitch'));
export const ratCount = () => lvl('rats') + slvl('ratking');
export const ratSpeed = () => 3.2 * (1 + 0.2 * lvl('cheese'));
export const elementChance = () => 0.04 + 0.03 * lvl('cursed') + 0.03 * slvl('static');
export const benchCount = () => 2 + lvl('benches');
export const mismatchPenalty = () => 0.07 * Math.pow(0.7, lvl('mutation'));
export const goldMult = () => 1 + 0.25 * slvl('profit');
export const statMult = () => 1 + 0.15 * slvl('bones');
export const xpMult = () => 1 + 0.5 * slvl('learner');

export function sparksOnPrestige() {
  return Math.floor(Math.sqrt(state.runGold / 2000));
}

export function addGold(n) {
  state.gold += n;
  state.runGold += n;
  state.totalGold += n;
}

export function areaById(id) { return AREAS.find(a => a.id === id); }
