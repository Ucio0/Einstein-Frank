// Entry point: screens, game loop and wiring between graveyard, camp and hunt.
import { AREAS, ABILITIES, UPGRADES, SPARK_UPGRADES, CLASSES, PART_INFO, SLOTS, EXTRA_SLOTS, baseType, SIZE_NAMES, SIZE_COLORS, PASSIVES, MUTATIONS, ELEMENTS, HUMANS } from './data.js';
import * as S from './state.js';
import { state, settings, lvl, slvl } from './state.js';
import { initAudio, applyVolumes, sfx } from './audio.js';
import { Graveyard } from './graveyard.js';
import { Hunt, abilityLevel, abilityCooldown } from './hunt.js';
import { benchQuality, benchProgress, createZombie, zombieStats, displayName, partUpgradeCost, randomName, intelligence, refuseChance, desertChance, xpToLevel } from './zombie.js';

const $ = id => document.getElementById(id);
const show = id => $(id).classList.remove('hidden');
const hide = id => $(id).classList.add('hidden');
const fmt = n => n >= 1e6 ? (n / 1e6).toFixed(2) + 'M' : n >= 1e4 ? (n / 1e3).toFixed(1) + 'k' : String(Math.floor(n));

S.load();

let mode = 'title'; // title | day | night | camp
let modal = false;  // an overlay is blocking the day
let settingsReturn = null;
let selectedArea = 'farm';
let pendingBoot = true;

const toast = (() => {
  let t;
  return msg => { const el = $('toast'); el.textContent = msg; el.classList.add('show'); clearTimeout(t); t = setTimeout(() => el.classList.remove('show'), 3200); };
})();

// ---------- graveyard ----------
const gy = new Graveyard($('world'), {
  toast,
  onHud: updateHud,
  onDayEnd: () => endDay(),
  onStitched: i => openStitch(i),
});
const hunt = new Hunt($('huntCanvas'), { onEnd: showResults });

function updateHud(h) {
  $('timer').textContent = `Day ${state.day}  \u2022  ${Math.ceil(h.time)}s`;
  $('gold').textContent = `${fmt(state.gold)} gold`;
  $('tip').textContent = h.tip;
  const bar = $('stitchBar');
  bar.style.display = h.stitch > 0 ? 'block' : 'none';
  bar.firstElementChild.style.width = `${h.stitch * 100}%`;
  $('carry').innerHTML = `<b>Carrying ${h.carry.length}/${h.capacity}</b>` + h.carry.map(p => `<div>${p.element ? ELEMENTS[p.element].name + ' ' : ''}${PART_INFO[p.type].name}${lvl('lens') ? ' (' + SIZE_NAMES[p.size] + ' ' + p.size + ')' : ''}</div>`).join('');
  $('benchPanel').innerHTML = h.benches.map((b, i) => {
    const n = benchProgress(b).have;
    const q = benchQuality(b);
    return `<div class="slot ${n === 9 ? 'done' : 'todo'}"><span>Mannequin ${i + 1}</span><span>${n}/9${b.parts.brain ? ' +brain' : ''}${n === 9 || b.size ? ' \u2022 ' + Math.round(q * 100) + '%' : ''}</span></div>`;
  }).join('') + '<div class="small">Any part fits. Mismatched sizes only lower quality.</div>';
  $('clickToPlay').classList.toggle('hidden', document.pointerLockElement === $('world') || modal);
}

function setScreen(m) {
  mode = m;
  for (const id of ['title', 'hud', 'pause', 'stitch', 'deploy', 'huntScreen', 'results', 'camp']) hide(id);
  $('world').style.visibility = (m === 'night' || m === 'camp') ? 'hidden' : 'visible';
  if (m === 'title') show('title');
  if (m === 'day') show('hud');
  if (m === 'night') show('huntScreen');
}

// ---------- title / settings ----------
$('btnStart').onclick = () => {
  initAudio(); applyVolumes(); sfx.click();
  if (state.started) {
    if (state.phase === 'camp') openCamp(); else beginDay();
  } else { state.started = true; beginDay(); }
};
$('btnStart').textContent = state.started ? 'Continue' : 'Start';

function openSettings(from) {
  settingsReturn = from;
  $('volMaster').value = settings.master; $('volMusic').value = settings.music; $('volSfx').value = settings.sfx;
  $('sens').value = settings.sensitivity; $('invertY').checked = settings.invertY;
  show('settings');
}
$('btnSettingsTitle').onclick = () => { initAudio(); openSettings('title'); };
$('btnSettingsPause').onclick = () => openSettings('pause');
$('btnSettingsCamp').onclick = () => openSettings('camp');
$('btnCloseSettings').onclick = () => { hide('settings'); S.saveSettings(); };
for (const [id, key] of [['volMaster', 'master'], ['volMusic', 'music'], ['volSfx', 'sfx'], ['sens', 'sensitivity']]) {
  $(id).oninput = e => { settings[key] = parseFloat(e.target.value); applyVolumes(); };
  $(id).onchange = () => { S.saveSettings(); if (key === 'sfx') sfx.coin(); };
}
$('invertY').onchange = e => { settings.invertY = e.target.checked; S.saveSettings(); };

// Generic confirm dialog
function confirmDialog({ title, text, type, yes = 'Confirm' }) {
  return new Promise(resolve => {
    $('confirmTitle').textContent = title; $('confirmText').textContent = text;
    $('confirmType').value = '';
    $('confirmTypeWrap').style.display = type ? 'block' : 'none';
    $('btnConfirmYes').textContent = yes;
    $('btnConfirmYes').disabled = !!type;
    $('confirmType').oninput = e => { $('btnConfirmYes').disabled = type && e.target.value.trim().toUpperCase() !== type; };
    const done = v => { hide('confirm'); resolve(v); };
    $('btnConfirmNo').onclick = () => done(false);
    $('btnConfirmYes').onclick = () => done(true);
    show('confirm');
  });
}

$('btnHardReset').onclick = async () => {
  const ok = await confirmDialog({
    title: 'Hard reset?',
    text: 'This erases EVERYTHING: your zombies, upgrades, gold, prestige sparks and settings. There is no undo.',
    type: 'RESET', yes: 'Erase everything',
  });
  if (!ok) return;
  S.hardReset();
  location.reload();
};

// ---------- day ----------
function beginDay() {
  state.phase = 'day';
  setScreen('day');
  gy.start();
  modal = false;
  S.save();
}

function endDay() {
  gy.stop();
  sfx.bell();
  S.save();
  openDeploy();
}

function openPause() {
  if (mode !== 'day' || modal) return;
  modal = true; gy.paused = true; show('pause');
}
function closePause() { modal = false; gy.paused = false; hide('pause'); }
$('btnResume').onclick = closePause;
$('btnEndDay').onclick = () => { closePause(); endDay(); };
$('btnQuit').onclick = () => { gy.stop(); S.save(); closePause(); $('btnStart').textContent = 'Continue'; setScreen('title'); };
document.addEventListener('pointerlockchange', () => {
  if (document.pointerLockElement !== $('world') && mode === 'day' && !modal && gy.running) openPause();
});
window.addEventListener('keydown', e => {
  if (e.key === 'Escape' && mode === 'day') { if (modal && !$('stitch').classList.contains('hidden')) return; if (modal && !$('settings').classList.contains('hidden')) { $('btnCloseSettings').click(); return; } modal ? closePause() : openPause(); }
});

// ---------- stitching ----------
let stitchClass = 'brawler';
let stitchBench = 0;
function openStitch(i) {
  modal = true; gy.paused = true;
  stitchBench = i;
  const b = state.benches[i];
  stitchClass = 'brawler';
  const preview = createZombie(b, '', stitchClass);
  const hasBrain = !!b.parts.brain;
  $('zName').value = '';
  const parts = [...SLOTS, ...EXTRA_SLOTS].filter(k => b.parts[k]).map(s => `${PART_INFO[s].name}: ${SIZE_NAMES[b.parts[s].size]}${b.parts[s].element ? ' (' + ELEMENTS[b.parts[s].element].name + ')' : ''}`).join(' \u2022 ');
  $('stitchInfo').innerHTML = `<p class="small">${parts}</p>` +
    `<p>Quality: <b>${Math.round(preview.quality * 100)}%</b>${preview.quality < 0.995 ? ' (mismatched sizes)' : ''}</p>` + (preview.mutations.length ? `<p>Mutations: ${preview.mutations.map(m => `<span class="tag mut" title="${MUTATIONS[m].desc}">${MUTATIONS[m].name}</span>`).join('')}</p>` : '') +
    (hasBrain ? `<p class="tag warn">It has a brain (size ${b.parts.brain.size}). It will think for itself, and may refuse orders.</p>` : '<p class="small">Brainless: loyal and obedient.</p>');
  renderClassPick();
  show('stitch');
}
function renderClassPick() {
  const unlocked = { brawler: true, tank: !!lvl('tank'), spitter: !!lvl('spitter'), plague: !!lvl('plague') };
  $('classPick').innerHTML = '';
  for (const [id, c] of Object.entries(CLASSES)) {
    const key = id === 'plague' ? 'plague' : id;
    const btn = document.createElement('button');
    btn.textContent = c.name; btn.title = c.desc;
    btn.disabled = !unlocked[key];
    if (id === stitchClass) btn.classList.add('active');
    btn.onclick = () => { stitchClass = id; renderClassPick(); };
    $('classPick').appendChild(btn);
  }
  const z = createZombie(state.benches[stitchBench], '', stitchClass);
  const st = zombieStats(z);
  $('stitchStats').innerHTML = `<p class="small">${CLASSES[stitchClass].desc}</p><p>HP ${st.hp} \u2022 Attack ${st.atk} \u2022 Speed ${st.speed}${st.range ? ' \u2022 Ranged' : ''} \u2022 Passive: <span class="tag pas" title="${PASSIVES[z.passives[0]].desc}">pending</span></p>`;
  $('stitchStats').dataset.preview = '1';
}
$('btnRandName').onclick = () => { $('zName').value = randomName(); };
$('btnRise').onclick = () => {
  const z = createZombie(state.benches[stitchBench], $('zName').value, stitchClass);
  state.zombies.push(z);
  state.stats.zombiesMade++;
  state.benches[stitchBench] = { size: 0, parts: {} };
  hide('stitch');
  gy.rebuildMannequin(); gy.rebuildLineup();
  modal = false; gy.paused = false;
  const st = zombieStats(z);
  toast(`${displayName(z)} rises! HP ${st.hp}, attack ${st.atk}. Passive: ${PASSIVES[z.passives[0]].name}.`);
  S.save();
};

// ---------- night ----------
function openDeploy() {
  setScreen('night'); hide('huntScreen');
  state.phase = 'deploy';
  show('deploy');
  renderDeploy();
}
function renderDeploy() {
  const list = $('areaList'); list.innerHTML = '';
  for (const a of AREAS) {
    const owned = state.unlockedAreas.includes(a.id);
    const d = document.createElement('div');
    d.className = 'card' + (a.id === selectedArea ? ' selected' : '') + (owned ? '' : ' locked');
    const mix = Object.entries(a.mix).map(([k, n]) => `${HUMANS[k].name}`).join(', ');
    const al = state.alert[a.id] || 0;
    d.innerHTML = `<h4>${a.name}</h4><div class="desc">${mix}</div>` + (al ? `<div class="tag warn">Alert level ${al}: tougher, richer</div>` : '');
    if (owned) d.onclick = () => { selectedArea = a.id; renderDeploy(); };
    else {
      const b = document.createElement('button');
      b.textContent = `Scout for ${fmt(a.cost)} gold`; b.disabled = state.gold < a.cost;
      b.onclick = e => { e.stopPropagation(); state.gold -= a.cost; state.unlockedAreas.push(a.id); selectedArea = a.id; sfx.buy(); renderDeploy(); };
      d.appendChild(b);
    }
    list.appendChild(d);
  }
  const army = state.zombies;
  $('deployArmy').innerHTML = army.length
    ? `<h3>Your horde (${army.filter(z => !z.stay).length}/${army.length} going)</h3><div class="row wrap" id="armyChips"></div>`
    : '<p>You have no zombies yet. The night passes quietly.</p>';
  const chips = $('armyChips');
  if (chips) for (const z of army) {
    const st = zombieStats(z);
    const b = document.createElement('button');
    b.className = z.stay ? '' : 'active';
    b.textContent = `${displayName(z)} (Lv${z.level}, ${st.hp}hp, ${st.atk}atk)`;
    b.onclick = () => { z.stay = !z.stay; renderDeploy(); };
    chips.appendChild(b);
  }
  $('btnHunt').disabled = !army.some(z => !z.stay);
}
$('btnSkipNight').onclick = () => { hide('deploy'); state.day++; openCamp(); };
$('btnHunt').onclick = () => {
  initAudio();
  const area = AREAS.find(a => a.id === selectedArea);
  hide('deploy'); show('huntScreen');
  state.phase = 'hunt';
  hunt.speed = 1; $('btnSpeed').textContent = 'Speed x1';
  hunt.start(area, state.zombies.filter(z => !z.stay));
  buildAbilityBar();
  lastT = performance.now();
};
$('btnSpeed').onclick = () => { hunt.speed = hunt.speed === 1 ? 2 : hunt.speed === 2 ? 4 : 1; $('btnSpeed').textContent = `Speed x${hunt.speed}`; };

function buildAbilityBar() {
  const bar = $('abilityBar'); bar.innerHTML = '';
  for (const [id, ab] of Object.entries(ABILITIES)) {
    const b = document.createElement('button');
    b.className = 'ability'; b.id = 'ab_' + id;
    b.innerHTML = `<b>[${ab.key}] ${ab.name}</b><br><span class="small">${abilityLevel(id) ? 'Ready' : 'Locked'}</span><div class="cd"></div>`;
    b.title = ab.desc;
    b.onclick = () => hunt.useAbility(id);
    b.disabled = !abilityLevel(id);
    bar.appendChild(b);
  }
}
function updateHuntHud() {
  $('huntArea').textContent = hunt.area.name;
  $('huntTimer').textContent = `${Math.max(0, Math.ceil(hunt.time))}s`;
  $('huntGold').textContent = `+${fmt(hunt.result.gold)} gold`;
  for (const id of Object.keys(ABILITIES)) {
    const b = $('ab_' + id); if (!b) continue;
    const cd = hunt.cooldowns[id] || 0, max = abilityCooldown(id);
    b.querySelector('.cd').style.width = cd > 0 ? `${(cd / max) * 100}%` : '0';
    b.classList.toggle('armed', hunt.armed === id);
    b.querySelector('.small').textContent = abilityLevel(id) ? (cd > 0 ? `${cd.toFixed(1)}s` : (hunt.armed === id ? 'Click the map' : 'Ready')) : 'Locked';
  }
}

function showResults(r) {
  state.phase = 'results';
  hide('huntScreen');
  const lines = [
    `<h3>${r.area}</h3>`,
    `<p>Humans eaten: <b>${r.kills}</b> \u2022 Escaped: ${r.escaped} \u2022 Gold earned: <b class="goldbox">${fmt(r.gold)}</b></p>`,
    `<p>Survivors: ${r.survivors} \u2022 Fallen: ${r.lost.length}${r.lost.length ? ' (' + r.lost.join(', ') + ')' : ''}</p>`,
    `<p>Body parts recovered: <b>${r.parts}</b> (they will be waiting in the graveyard at dawn)</p>`,
    ...(state.ratLoot.length ? [`<p>\u{1F400} Your rats found ${r.ratGold ? fmt(r.ratGold) + ' gold' : ''}${r.ratGold && r.ratParts ? ' and ' : ''}${r.ratParts ? r.ratParts + ' body part' + (r.ratParts > 1 ? 's' : '') : ''}. They will show you at dawn. Pet them!</p>`] : []),
  ];
  if (r.refused.length) lines.push(`<p class="tag warn">Refused to fight: ${r.refused.join(', ')}. Too smart for your own good.</p>`);
  if (r.deserted.length) lines.push(`<p class="tag warn">Walked away and never came back: ${r.deserted.join(', ')}</p>`);
  if (r.levelUps.length) lines.push('<h3>Level ups</h3>' + r.levelUps.map(l => `<div>${l}</div>`).join(''));
  $('resultBody').innerHTML = lines.join('');
  state.day++;
  S.save();
  show('results');
}
$('btnToCamp').onclick = () => { hide('results'); openCamp(); };

// ---------- camp ----------
let campTab = 'army';
function openCamp() {
  setScreen('camp');
  state.phase = 'camp';
  show('camp');
  renderCamp();
  S.save();
}
document.querySelectorAll('.tabs button').forEach(b => b.onclick = () => { campTab = b.dataset.tab; renderCamp(); });
$('btnBeginDay').onclick = () => { initAudio(); beginDay(); };

function renderCamp() {
  $('campTitle').textContent = `The Lab \u2022 Day ${state.day}`;
  $('campGold').textContent = `${fmt(state.gold)} gold`;
  $('campSparks').textContent = `${state.sparks} sparks`;
  document.querySelectorAll('.tabs button').forEach(b => b.classList.toggle('active', b.dataset.tab === campTab));
  const body = $('tabBody'); body.innerHTML = '';
  if (campTab === 'army') renderArmy(body);
  if (campTab === 'upgrades') renderUpgrades(body);
  if (campTab === 'prestige') renderPrestige(body);
  if (campTab === 'stats') renderStats(body);
}

function el(tag, cls, html) { const e = document.createElement(tag); if (cls) e.className = cls; if (html != null) e.innerHTML = html; return e; }

function renderArmy(body) {
  if (!state.zombies.length) { body.innerHTML = '<p>No zombies yet. Go and stitch some together.</p>'; return; }
  const grid = el('div', 'cards'); body.appendChild(grid);
  for (const z of state.zombies) {
    const st = zombieStats(z);
    const c = el('div', 'card zcard');
    const refuse = Math.round(refuseChance(z) * 100), desert = Math.round(desertChance(z) * 100);
    c.innerHTML = `<h4>${displayName(z)} <span class="small">Lv${z.level} ${CLASSES[z.cls].name}</span></h4>` +
      `<div>HP ${st.hp} \u2022 ATK ${st.atk} \u2022 SPD ${st.speed}${z.quality < 0.995 ? ` \u2022 <span class="tag warn">Quality ${Math.round(z.quality * 100)}%</span>` : ''}</div>` +
      `<div class="small">XP ${z.xp.toFixed(1)}/${xpToLevel(z)} \u2022 ${z.hunts} hunts \u2022 ${z.kills} kills</div>` +
      z.mutations.map(m => `<span class="tag mut" title="${MUTATIONS[m].desc}">${MUTATIONS[m].name}</span>`).join('') +
      z.passives.map(p => `<span class="tag pas" title="${PASSIVES[p].desc}">${PASSIVES[p].name}: ${PASSIVES[p].desc}</span>`).join('') +
      st.elements.map(e => `<span class="tag" style="color:${ELEMENTS[e.type].color}">${ELEMENTS[e.type].name}</span>`).join('') +
      (z.brain ? `<div class="tag warn">Brain lv${z.brain.level}: smart ${st.int}. ${refuse}% refuse orders${desert ? ', ' + desert + '% desert' : ''}</div>` : '');
    const parts = el('div', 'parts');
    for (const s of [...SLOTS, ...EXTRA_SLOTS, ...(z.brain ? ['brain'] : [])].filter(k => k === 'brain' ? z.brain : z.parts[k])) {
      const p = s === 'brain' ? z.brain : z.parts[s];
      const cost = partUpgradeCost(z, s);
      parts.appendChild(el('span', '', `${PART_INFO[s].name}: <span style="color:${SIZE_COLORS[p.size]}">${SIZE_NAMES[p.size]}</span> +${p.level}`));
      const b = el('button', '', p.level >= 5 ? 'Max' : `${fmt(cost)}g`);
      b.disabled = p.level >= 5 || state.gold < cost;
      b.onclick = () => { state.gold -= cost; p.level++; sfx.buy(); renderCamp(); S.save(); };
      if (s === 'brain') b.title = 'Smarter zombies hit harder but may refuse orders or walk away.';
      parts.appendChild(b);
    }
    c.appendChild(parts);
    const row = el('div', 'row wrap');
    const rn = el('button', '', 'Rename'); rn.onclick = () => { const n = prompt('Name (empty for nameless)', z.name); if (n !== null) { z.name = n.trim().slice(0, 20); renderCamp(); S.save(); } };
    const rel = el('button', 'danger', 'Dismantle'); rel.title = 'Returns all its body parts to the graveyard.';
    rel.onclick = async () => {
      if (!await confirmDialog({ title: `Dismantle ${displayName(z)}?`, text: 'Its body parts go back into the graveyard.', yes: 'Dismantle' })) return;
      for (const s of Object.keys(z.parts)) state.incomingParts.push({ id: state.nextPartId++, type: baseType(s), size: z.parts[s].size, element: z.parts[s].element, seed: Math.floor(Math.random() * 1000), x: 0, z: 0, rot: 0 });
      if (z.brain) state.incomingParts.push({ id: state.nextPartId++, type: 'brain', size: z.brain.size, element: null, seed: 1, x: 0, z: 0, rot: 0 });
      state.zombies = state.zombies.filter(o => o !== z); renderCamp(); S.save();
    };
    row.append(rn, rel); c.appendChild(row);
    grid.appendChild(c);
  }
}

function renderUpgrades(body) {
  let cat = null; let grid = null;
  for (const u of UPGRADES) {
    if (u.cat !== cat) { cat = u.cat; body.appendChild(el('h3', 'cat-title', cat)); grid = el('div', 'cards'); body.appendChild(grid); }
    const l = lvl(u.id);
    if (u.id === 'plague' && !lvl('tank')) continue;
    const c = el('div', 'card');
    const maxed = l >= u.max;
    c.innerHTML = `<h4>${u.name} <span class="small">${l}/${u.max}</span></h4><div class="desc">${maxed ? 'Maxed out.' : u.desc(l)}</div>`;
    if (!maxed) {
      const cost = S.upgradeCost(u.id);
      const b = el('button', '', `Buy ${fmt(cost)}g`); b.disabled = state.gold < cost;
      b.onclick = () => { state.gold -= cost; state.up[u.id] = l + 1; sfx.buy(); renderCamp(); S.save(); };
      c.appendChild(b);
    }
    grid.appendChild(c);
  }
}

function renderPrestige(body) {
  const gain = S.sparksOnPrestige();
  const box = el('div', 'card');
  box.innerHTML = `<h4>Galvanic Rebirth</h4><div class="desc">Burn down the lab and start again with nothing but your sparks. You earn sparks from the gold you collected this run (${fmt(state.runGold)}). Right now a rebirth gives <b class="sparkbox">${gain} sparks</b>. Sparks buy permanent upgrades. Gold, zombies and normal upgrades are lost.</div>`;
  const b = el('button', 'big', gain > 0 ? `Rebirth for ${gain} sparks` : 'Need at least 2,000 run gold'); b.disabled = gain < 1;
  b.onclick = async () => {
    if (!await confirmDialog({ title: 'Galvanic Rebirth', text: `Reset this run and gain ${gain} sparks? Gold, zombies, normal upgrades and unlocked areas are lost. Sparks and spark upgrades stay forever.`, yes: 'Rebirth' })) return;
    const next = S.newRun({ ...state, sparks: state.sparks + gain, prestiges: state.prestiges + 1 });
    next.started = true;
    S.setState(next);
    selectedArea = 'farm';
    sfx.zap();
    toast(`Reborn with ${gain} sparks!`);
    openCamp();
    S.save();
  };
  box.appendChild(b);
  body.appendChild(box);
  body.appendChild(el('h3', 'cat-title', `Permanent upgrades (${state.sparks} sparks available)`));
  const grid = el('div', 'cards'); body.appendChild(grid);
  for (const u of SPARK_UPGRADES) {
    const l = slvl(u.id), c = el('div', 'card');
    const maxed = l >= u.max;
    c.innerHTML = `<h4>${u.name} <span class="small">${l}/${u.max}</span></h4><div class="desc">${maxed ? 'Maxed out.' : u.desc()}</div>`;
    if (!maxed) {
      const cost = S.sparkCost(u.id);
      const b2 = el('button', '', `Buy ${cost} sparks`); b2.disabled = state.sparks < cost;
      b2.onclick = () => { state.sparks -= cost; state.sparkUp[u.id] = l + 1; sfx.buy(); renderCamp(); S.save(); };
      c.appendChild(b2);
    }
    grid.appendChild(c);
  }
}

function renderStats(body) {
  const rows = [
    ['Day', state.day], ['Zombies stitched', state.stats.zombiesMade], ['Zombies lost', state.stats.zombiesLost], ['Humans eaten', state.stats.humansEaten],
    ['Gold this run', fmt(state.runGold)], ['Gold all time', fmt(state.totalGold)], ['Rebirths', state.prestiges], ['Sparks', state.sparks],
  ];
  body.innerHTML = '<div class="statgrid">' + rows.map(([a, b]) => `<span>${a}</span><b>${b}</b>`).join('') + '</div>';
}

// ---------- main loop ----------
let lastT = performance.now();
function frame(now) {
  const dt = Math.min(0.1, (now - lastT) / 1000); lastT = now;
  if (mode === 'day') gy.update(dt);
  else if (mode === 'title' || mode === 'camp') gy.renderer.render(gy.scene, gy.camera);
  if (mode === 'night' && hunt.running) { hunt.update(dt); updateHuntHud(); }
  requestAnimationFrame(frame);
}
requestAnimationFrame(frame);
setInterval(() => { if (mode === 'day' && !modal) S.save(); }, 15000);
window.addEventListener('beforeunload', () => S.save());

// Idle camera sway behind the title screen
gy.camera.position.set(0, 1.7, 3);

// Test hooks (used by automated playtests)
window.__ef = { state: () => S.state, gy, hunt, beginDay, endDay, openCamp, openStitch, S };
setScreen('title');
