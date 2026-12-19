// Static game data: body parts, upgrades, passives, humans, areas, abilities.

export const DAY_SECONDS = 60;
export const HUNT_SECONDS = 60;

export const SLOTS = ['head', 'ears', 'eyes', 'mouth', 'torso', 'armL', 'armR', 'legL', 'legR'];
export const ALL_PARTS = [...SLOTS, 'brain'];
// Optional second limbs on the same side: clumsy and weaker, but they still hunt.
export const EXTRA_SLOTS = ['armL2', 'armR2', 'legL2', 'legR2'];
export const BASE_OF = { armL2: 'armL', armR2: 'armR', legL2: 'legL', legR2: 'legR' };
export const EXTRA_OF = { armL: 'armL2', armR: 'armR2', legL: 'legL2', legR: 'legR2' };
export const baseType = slot => BASE_OF[slot] || slot;

export const PART_INFO = {
  head:  { name: 'Head',      group: 'head'  },
  ears:  { name: 'Ears',      group: 'head'  },
  eyes:  { name: 'Eyes',      group: 'head'  },
  mouth: { name: 'Mouth',     group: 'head'  },
  torso: { name: 'Torso',     group: 'torso' },
  armL:  { name: 'Left Arm',  group: 'arms'  },
  armR:  { name: 'Right Arm', group: 'arms'  },
  legL:  { name: 'Left Leg',  group: 'legs'  },
  legR:  { name: 'Right Leg', group: 'legs'  },
  brain: { name: 'Brain',     group: 'brain' },
  armL2: { name: 'Extra Left Arm',  group: 'arms' },
  armR2: { name: 'Extra Right Arm', group: 'arms' },
  legL2: { name: 'Extra Left Leg',  group: 'legs' },
  legR2: { name: 'Extra Right Leg', group: 'legs' },
};

export const SIZE_NAMES = ['', 'Tiny', 'Small', 'Medium', 'Large', 'Huge'];
// Parts of the same size share a color, so sets are easy to spot: tiny gray, small green, medium blue, large purple, huge orange.
export const SIZE_COLORS = ['', '#c9c9d4', '#5fe36a', '#4aa3ff', '#b36bff', '#ff8a3c'];

export const ELEMENTS = {
  fire:   { name: 'Burning', color: '#ff7a1a', desc: 'sets enemies on fire' },
  ice:    { name: 'Frozen',  color: '#7fe8ff', desc: 'chills and sometimes freezes enemies' },
  poison: { name: 'Rotten',  color: '#8cff3a', desc: 'poisons enemies, stacking' },
};

export const CLASSES = {
  brawler: { name: 'Brawler', desc: 'Plain old biter.', hp: 1, atk: 1, range: 0 },
  tank:    { name: 'Tank', desc: 'Draws enemy fire. +60% HP, -30% attack.', hp: 1.6, atk: 0.7, range: 0, taunt: true },
  spitter: { name: 'Spitter', desc: 'Spits acid bile from range. -20% HP and attack.', hp: 0.8, atk: 0.8, range: 140 },
  plague:  { name: 'Plaguebearer', desc: 'Heals nearby undead with the plague. Weak attack.', hp: 1, atk: 0.5, range: 0, heals: true },
};

export const PASSIVES = {
  ferocious: { name: 'Ferocious',   desc: '+10% damage' },
  thickhide: { name: 'Thick Hide',  desc: '+10% defense' },
  volatile:  { name: 'Volatile',    desc: 'Explodes on death, damaging nearby humans' },
  stride:    { name: 'Long Stride', desc: '+15% move speed' },
  glutton:   { name: 'Glutton',     desc: 'Heals 15% HP on each kill' },
  rotcore:   { name: 'Rotten Core', desc: '15% chance on hit to poison' },
  bloodhound:{ name: 'Bloodhound',  desc: '+30% damage against fleeing civilians' },
  matching:  { name: 'Matching Set',desc: '+15% to all stats if every part is the same size' },
  stubborn:  { name: 'Stubborn',    desc: 'Survives one killing blow per hunt with 1 HP' },
  scavenger: { name: 'Scavenger',   desc: 'Always brings back an extra body part' },
};

export const MUTATIONS = {
  tall:     { name: 'Tall',     desc: 'Long legs: +50% speed' },
  fat:      { name: 'Fat',      desc: 'Twice as wide: x2 HP, draws fire' },
  brute:    { name: 'Brute',    desc: 'Huge arms: +50% attack' },
  bobble:   { name: 'Bobblehead', desc: 'Giant head: +15% crit chance' },
  lopsided: { name: 'Lopsided', desc: 'Mismatched sides: -15% speed, +25% attack' },
  stubby:   { name: 'Stubby',   desc: 'Tiny legs: -25% speed, +20% defense' },
};

// Humans in hunting grounds.
export const HUMANS = {
  civilian: { name: 'Civilian', hp: 20,  atk: 0,  range: 0,   speed: 55, gold: 2,  color: '#e8d9b0', flees: true },
  farmer:   { name: 'Farmer',   hp: 45,  atk: 4,  range: 0,   speed: 45, gold: 5,  color: '#c99a5b' },
  knife:    { name: 'Knifer',   hp: 55,  atk: 8,  range: 0,   speed: 60, gold: 9,  color: '#b8c4cc' },
  gunner:   { name: 'Gunner',   hp: 60,  atk: 9,  range: 170, speed: 40, gold: 16, color: '#6f86ff' },
  soldier:  { name: 'Soldier',  hp: 130, atk: 14, range: 190, speed: 45, gold: 35, color: '#5f8f4a' },
  hunter:   { name: 'Monster Hunter', hp: 280, atk: 24, range: 150, speed: 50, gold: 90, color: '#d14a4a' },
};

export const AREAS = [
  { id: 'farm',    name: 'Sleepy Farm',     cost: 0,     ground: '#2b3a1f', mix: { civilian: 8, farmer: 2 } },
  { id: 'village', name: 'Foggy Village',   cost: 250,   ground: '#2d2f26', mix: { civilian: 8, farmer: 3, knife: 3 } },
  { id: 'town',    name: 'Market Town',     cost: 1500,  ground: '#2c2a30', mix: { civilian: 8, knife: 4, gunner: 4 } },
  { id: 'outpost', name: 'Army Outpost',    cost: 8000,  ground: '#262d24', mix: { civilian: 3, gunner: 5, soldier: 5 } },
  { id: 'citadel', name: 'Hunters\' Citadel', cost: 40000, ground: '#2a1f22', mix: { gunner: 4, soldier: 6, hunter: 3 } },
];

export const ABILITIES = {
  burst: { name: 'Plague Burst', key: '1', cd: 12, radius: 75,  targeted: true,  desc: 'Small explosion of plague that damages humans in an area.' },
  grip:  { name: 'Grave Grip',   key: '2', cd: 16, radius: 60,  targeted: true,  desc: 'Hands burst from the ground and stun humans for 2.5s.' },
  miasma:{ name: 'Miasma',       key: '3', cd: 14, radius: 100, targeted: true,  desc: 'A choking cloud slows humans by 50% for 5s.' },
  frenzy:{ name: 'Frenzy',       key: '4', cd: 25, radius: 0,   targeted: false, desc: 'All zombies get +50% attack and speed for 6s.' },
};

// Gold upgrades. cost(level) returns gold cost for the next level.
export const UPGRADES = [
  // Building
  { id: 'carry',    cat: 'Graveyard', name: 'Bigger Sack',        max: 5, cost: l => 40 * Math.pow(3, l),  desc: l => `Carry ${l + 2} body parts at once.` },
  { id: 'speed',    cat: 'Graveyard', name: 'Grave Boots',        max: 5, cost: l => 30 * Math.pow(2.2, l), desc: () => '+12% walking speed.' },
  { id: 'spawn',    cat: 'Graveyard', name: 'Fresh Graves',       max: 8, cost: l => 35 * Math.pow(2, l),  desc: () => 'Body parts surface 15% faster.' },
  { id: 'attune',   cat: 'Graveyard', name: 'Mannequin Attunement', max: 5, cost: l => 60 * Math.pow(2.4, l), desc: () => 'More of the parts that surface fit the mannequin.' },
  { id: 'benches', cat: 'Graveyard', name: 'Extra Mannequins', max: 4, cost: l => 80 * Math.pow(2.6, l), desc: l => `Build ${l + 3} zombies at once.` },
  { id: 'lens',     cat: 'Graveyard', name: 'Size Lens',          max: 1, cost: () => 120,                  desc: () => 'Shows the exact size number of every body part.' },
  { id: 'stitch',   cat: 'Graveyard', name: 'Quick Stitch',       max: 5, cost: l => 50 * Math.pow(2.2, l), desc: () => 'Stitching a zombie is 20% faster.' },
  { id: 'rats',     cat: 'Graveyard', name: 'Rat Burrow',         max: 8, cost: l => 150 * Math.pow(2.3, l), desc: () => 'One more rat drags body parts to your bench.' },
  { id: 'cheese',   cat: 'Graveyard', name: 'Cheese Rations',     max: 5, cost: l => 120 * Math.pow(2.2, l), desc: () => 'Rats run 20% faster.' },
  { id: 'cursed',   cat: 'Graveyard', name: 'Cursed Soil',        max: 5, cost: l => 200 * Math.pow(2.5, l), desc: () => 'Elemental arms (fire, ice, rot) surface more often.' },
  // Mad science
  { id: 'mutation', cat: 'Mad Science', name: 'Mutation Lab',     max: 3, cost: l => [300, 1500, 7000][l], desc: () => 'Better stitching: size-mismatch penalty is 30% smaller.' },
  { id: 'tank',     cat: 'Mad Science', name: 'Tank Blueprints',  max: 1, cost: () => 400,  desc: () => 'Unlocks the Tank class.' },
  { id: 'spitter',  cat: 'Mad Science', name: 'Bile Glands',      max: 1, cost: () => 900,  desc: () => 'Unlocks the ranged Spitter class.' },
  { id: 'plague',   cat: 'Mad Science', name: 'Plague Vials',     max: 1, cost: () => 1800, desc: () => 'Unlocks the Plaguebearer, an undead healer.' },
  { id: 'hp',       cat: 'Mad Science', name: 'Reinforced Stitching', max: 20, cost: l => 60 * Math.pow(1.7, l), desc: () => '+10% zombie health.' },
  { id: 'atk',      cat: 'Mad Science', name: 'Sharpened Bones',  max: 20, cost: l => 60 * Math.pow(1.7, l), desc: () => '+10% zombie attack.' },
  // Abilities
  { id: 'ab_burst', cat: 'Abilities', name: 'Plague Burst',  max: 5, cost: l => 100 * Math.pow(2.5, l), desc: l => l === 0 ? 'Unlock: damage humans in an area (key 1).' : '+30% burst damage.' },
  { id: 'ab_grip',  cat: 'Abilities', name: 'Grave Grip',    max: 5, cost: l => 250 * Math.pow(2.5, l), desc: l => l === 0 ? 'Unlock: stun humans in an area (key 2).' : '-10% cooldown.' },
  { id: 'ab_miasma',cat: 'Abilities', name: 'Miasma',        max: 5, cost: l => 400 * Math.pow(2.5, l), desc: l => l === 0 ? 'Unlock: slow humans in an area (key 3).' : '-10% cooldown.' },
  { id: 'ab_frenzy',cat: 'Abilities', name: 'Frenzy',        max: 5, cost: l => 800 * Math.pow(2.5, l), desc: l => l === 0 ? 'Unlock: buff all zombies (key 4).' : '-10% cooldown.' },
];

// Prestige (Sparks) upgrades, permanent across resets.
export const SPARK_UPGRADES = [
  { id: 'profit', name: 'Galvanic Profit', max: 50, cost: l => l + 1,        desc: () => '+25% gold from hunts.' },
  { id: 'hands',  name: 'Charged Hands',   max: 3,  cost: l => 3 * (l + 1),  desc: () => 'Carry +1 body part.' },
  { id: 'ratking',name: 'Rat King',        max: 4,  cost: l => 2 * (l + 1),  desc: () => 'Start every run with one more rat.' },
  { id: 'static', name: 'Static Soil',     max: 5,  cost: l => 2 * (l + 1),  desc: () => '+3% chance for elemental arms.' },
  { id: 'bones',  name: 'Old Bones',       max: 30, cost: l => l + 1,        desc: () => '+15% zombie health and attack.' },
  { id: 'learner',name: 'Quick Learners',  max: 5,  cost: l => 2 * (l + 1),  desc: () => '+50% zombie experience.' },
  { id: 'nest',   name: 'Nest Egg',        max: 10, cost: l => l + 1,        desc: () => 'Start each run with 100 more gold.' },
];

export const NAMES = ['Gerald', 'Mortimer', 'Stitches', 'Bob', 'Lefty', 'Grub', 'Nibbles', 'Otto', 'Doris', 'Igor', 'Moldy Pete', 'Gristle', 'Patches', 'Sir Limps', 'Brenda', 'Chompers', 'Wendell', 'Rotney', 'Clyde', 'Mabel'];
