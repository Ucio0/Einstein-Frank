// Night phase: zombies raid a human settlement on a 2D battlefield.
import { HUMANS, ABILITIES, HUNT_SECONDS, SLOTS, AREAS, baseType, SIZE_COLORS } from './data.js';
import { state, lvl, goldMult, xpMult, addGold, ratCount } from './state.js';
import { zombieStats, refuseChance, desertChance, xpToLevel, displayName, intelligence } from './zombie.js';
import { sfx } from './audio.js';

export const W = 960, H = 540;
const rand = (a, b) => a + Math.random() * (b - a);
const pick = arr => arr[Math.floor(Math.random() * arr.length)];
const dist = (a, b) => Math.hypot(a.x - b.x, a.y - b.y);

export function abilityLevel(id) { return lvl('ab_' + id); }
export function abilityCooldown(id) { return ABILITIES[id].cd * (id === 'burst' ? 1 : Math.pow(0.9, Math.max(0, abilityLevel(id) - 1))); }

export class Hunt {
  constructor(canvas, hooks) {
    this.canvas = canvas;
    this.ctx = canvas.getContext('2d');
    canvas.width = W; canvas.height = H;
    this.hooks = hooks;
    this.running = false;
    this.mouse = { x: W / 2, y: H / 2 };
    this.armed = null; // ability waiting for a click
    this.speed = 1;
    canvas.addEventListener('mousemove', e => { this.mouse = this.toLocal(e); });
    canvas.addEventListener('click', e => { this.mouse = this.toLocal(e); if (this.armed) this.cast(this.armed, this.mouse); });
    canvas.addEventListener('contextmenu', e => { e.preventDefault(); this.armed = null; });
    window.addEventListener('keydown', e => {
      if (!this.running) return;
      const ab = Object.keys(ABILITIES).find(k => ABILITIES[k].key === e.key);
      if (ab) this.useAbility(ab);
      if (e.key === 'Escape') this.armed = null;
    });
  }

  toLocal(e) {
    const r = this.canvas.getBoundingClientRect();
    return { x: (e.clientX - r.left) / r.width * W, y: (e.clientY - r.top) / r.height * H };
  }

  start(area, zombies) {
    this.area = area;
    this.time = HUNT_SECONDS;
    this.fx = []; this.shots = []; this.texts = [];
    this.result = { gold: 0, kills: 0, escaped: 0, lost: [], refused: [], deserted: [], levelUps: [], parts: 0, survivors: 0, area: area.name };
    this.cooldowns = {};
    for (const k of Object.keys(ABILITIES)) this.cooldowns[k] = 0;
    this.frenzy = 0;
    this.armed = null;
    const alert = state.alert[area.id] || 0;
    this.alert = alert;
    const hScale = 1 + 0.2 * alert;

    // Deploy zombies (some may refuse, some may desert for good)
    const deployed = [];
    for (const z of zombies) {
      if (Math.random() < desertChance(z)) { this.result.deserted.push(displayName(z)); z.deserted = true; continue; }
      if (Math.random() < refuseChance(z)) { this.result.refused.push(displayName(z)); continue; }
      deployed.push(z);
    }
    state.zombies = state.zombies.filter(z => !z.deserted);
    const strategists = deployed.filter(z => intelligence(z) >= 15).length;
    this.strategy = Math.min(0.4, strategists * 0.04);

    this.zombies = deployed.map((z, i) => {
      const s = zombieStats(z);
      return {
        team: 'z', ref: z, name: z.name, x: rand(30, 140), y: 60 + (i * 97) % (H - 120) + rand(-15, 15),
        hp: s.hp, maxHp: s.hp, atk: s.atk * (1 + this.strategy), range: s.range || 22, ranged: !!s.range, speed: s.speed,
        crit: s.crit, dodge: s.dodge, defense: s.defense, taunt: s.taunt, heals: s.heals, elements: s.elements,
        passives: z.passives, wide: z.mutations.includes('fat') ? 1.7 : 1, tall: z.mutations.includes('tall') ? 1.3 : 1,
        cd: rand(0, 1), healCd: 3, status: {}, kills: 0, stubborn: z.passives.includes('stubborn'), dead: false, r: 11,
      };
    });

    // Spawn humans: more humans for bigger armies
    const count = Math.min(5, 0.5 + 0.22 * Math.max(1, deployed.length));
    this.humans = [];
    for (const [kind, n] of Object.entries(area.mix)) {
      const total = Math.max(kind === 'civilian' ? 1 : 0, Math.round(n * count));
      for (let i = 0; i < total; i++) {
        const h = HUMANS[kind];
        this.humans.push({
          team: 'h', kind, x: rand(430, W - 40), y: rand(40, H - 40), hp: h.hp * hScale, maxHp: h.hp * hScale,
          atk: h.atk * hScale, range: h.range || 20, ranged: !!h.range, speed: h.speed, flees: !!h.flees,
          gold: h.gold * (1 + 0.25 * alert), color: h.color, cd: rand(0, 1.5), status: {}, dead: false, aggro: false,
          wander: null, r: kind === 'hunter' ? 12 : 9,
        });
      }
    }
    this.decor = this.makeDecor();
    this.running = true;
    if (!deployed.length) this.time = 0.01;
  }

  makeDecor() {
    const d = [];
    const n = 10;
    for (let i = 0; i < n; i++) d.push({ kind: Math.random() < 0.5 ? 'house' : 'tree', x: rand(360, W - 30), y: rand(20, H - 20), s: rand(0.8, 1.3) });
    return d;
  }

  // ---------- abilities ----------
  useAbility(id) {
    if (!abilityLevel(id)) return;
    if (this.cooldowns[id] > 0) return;
    if (ABILITIES[id].targeted) { this.armed = this.armed === id ? null : id; return; }
    this.cast(id, null);
  }

  cast(id, pos) {
    if (!abilityLevel(id) || this.cooldowns[id] > 0) { this.armed = null; return; }
    const ab = ABILITIES[id];
    const lv = abilityLevel(id);
    this.cooldowns[id] = abilityCooldown(id);
    this.armed = null;
    sfx.ability();
    if (id === 'frenzy') { this.frenzy = 6; this.texts.push({ x: W / 2, y: 40, t: 'FRENZY!', c: '#ff5c5c', life: 1.5 }); return; }
    const targets = this.humans.filter(h => !h.dead && Math.hypot(h.x - pos.x, h.y - pos.y) <= ab.radius);
    const color = { burst: '#9dff5c', grip: '#c9a27a', miasma: '#8a6bbf' }[id];
    this.fx.push({ type: 'ring', x: pos.x, y: pos.y, r: ab.radius, life: id === 'miasma' ? 5 : 0.6, max: id === 'miasma' ? 5 : 0.6, color });
    for (const h of targets) {
      if (id === 'burst') this.damage(h, 25 * Math.pow(1.3, lv - 1) * (1 + 0.1 * lvl('atk')), null, '#9dff5c');
      if (id === 'grip') h.status.stun = 2.5;
      if (id === 'miasma') h.status.slow = { t: 5, f: 0.5 };
    }
    if (id === 'burst') sfx.boom();
  }

  // ---------- combat ----------
  damage(target, amount, source, color) {
    if (target.dead) return;
    if (target.team === 'z') {
      if (Math.random() < target.dodge) { this.texts.push({ x: target.x, y: target.y - 18, t: 'dodge', c: '#aaa', life: 0.6 }); return; }
      amount *= 1 - target.defense;
    }
    target.hp -= amount;
    this.texts.push({ x: target.x + rand(-6, 6), y: target.y - 16, t: Math.round(amount), c: color || (target.team === 'h' ? '#ffe27a' : '#ff6b6b'), life: 0.7 });
    if (target.hp <= 0) {
      if (target.stubborn) { target.stubborn = false; target.hp = 1; this.texts.push({ x: target.x, y: target.y - 26, t: 'Stubborn!', c: '#fff', life: 1 }); return; }
      this.kill(target, source);
    }
  }

  kill(t, source) {
    t.dead = true;
    if (t.team === 'h') {
      const g = Math.round(t.gold * goldMult());
      this.result.gold += g; this.result.kills++;
      addGold(g);
      state.stats.humansEaten++;
      this.texts.push({ x: t.x, y: t.y - 24, t: `+${g}g`, c: '#ffd34d', life: 1.1 });
      sfx.coin();
      if (Math.random() < 0.3) { this.lootPart(HUMANS[t.kind].flees ? 3 : 5); }
      if (source && source.team === 'z') {
        source.kills++;
        if (source.passives.includes('glutton')) source.hp = Math.min(source.maxHp, source.hp + source.maxHp * 0.15);
      }
    } else {
      sfx.death();
      this.result.lost.push(displayName(t.ref));
      if (t.passives.includes('volatile')) {
        sfx.boom();
        this.fx.push({ type: 'ring', x: t.x, y: t.y, r: 70, life: 0.5, max: 0.5, color: '#ff9a3c' });
        for (const h of this.humans) if (!h.dead && dist(h, t) < 70) this.damage(h, t.maxHp * 0.3, null, '#ff9a3c');
      }
    }
  }

  lootPart(maxSize) {
    const type = Math.random() < 0.05 ? 'brain' : pick(SLOTS);
    const size = 1 + Math.floor(Math.random() * maxSize);
    state.incomingParts.push({ id: state.nextPartId++, type, size, element: null, seed: Math.floor(Math.random() * 1000), x: 0, z: 0, rot: 0 });
    this.result.parts++;
  }

  attack(a, b) {
    if (a.ranged) {
      this.shots.push({ x: a.x, y: a.y, tx: b, src: a, speed: a.team === 'z' ? 280 : 520, color: a.team === 'z' ? '#9dff5c' : '#fff6a0' });
      a.team === 'z' ? sfx.spit() : sfx.gun();
    } else this.hit(a, b);
  }

  hit(a, b) {
    if (a.dead && a.team === 'h') return;
    let dmg = a.atk;
    if (a.team === 'z') {
      if (this.frenzy > 0) dmg *= 1.5;
      if (a.passives.includes('bloodhound') && b.flees) dmg *= 1.3;
      const crit = Math.random() < a.crit;
      if (crit) dmg *= 2;
      for (const el of a.elements) {
        if (el.type === 'fire') b.status.burn = { t: 3, dps: el.power * 1.5 };
        if (el.type === 'ice') { b.status.slow = { t: 2, f: 0.5 }; if (Math.random() < 0.2) b.status.stun = 1; }
        if (el.type === 'poison') { const p = b.status.poison || { t: 0, dps: 0 }; b.status.poison = { t: 5, dps: Math.min(p.dps + el.power * 0.8, el.power * 4) }; }
      }
      if (a.passives.includes('rotcore') && Math.random() < 0.15) { const p = b.status.poison || { dps: 0 }; b.status.poison = { t: 5, dps: p.dps + 2 }; }
      this.damage(b, dmg, a, crit ? '#ff4df0' : null);
    } else this.damage(b, dmg, a);
    sfx.hit();
  }

  nearest(from, list, filter) {
    let best = null, bd = Infinity;
    for (const o of list) {
      if (o.dead || (filter && !filter(o))) continue;
      const d = dist(from, o);
      if (d < bd) { bd = d; best = o; }
    }
    return best;
  }

  moveToward(e, tx, ty, dt, speedMult = 1) {
    const dx = tx - e.x, dy = ty - e.y, d = Math.hypot(dx, dy);
    if (d < 1) return;
    let sp = e.speed * speedMult;
    if (e.status.slow) sp *= e.status.slow.f;
    e.x += dx / d * Math.min(d, sp * dt); e.y += dy / d * Math.min(d, sp * dt);
  }

  tickStatus(e, dt) {
    const s = e.status;
    if (s.stun) { s.stun -= dt; if (s.stun <= 0) delete s.stun; }
    if (s.slow) { s.slow.t -= dt; if (s.slow.t <= 0) delete s.slow; }
    if (s.burn) { s.burn.t -= dt; this.dot(e, s.burn.dps * dt); if (s.burn && s.burn.t <= 0) delete s.burn; }
    if (s.poison) { s.poison.t -= dt; this.dot(e, s.poison.dps * dt); if (s.poison && s.poison.t <= 0) delete s.poison; }
  }

  dot(e, amt) {
    if (e.dead) return;
    e.hp -= amt;
    if (e.hp <= 0) this.kill(e, null);
  }

  // Fast speeds run several small simulation steps per frame, so x10 plays like x1, just faster.
  update(dtReal) {
    if (!this.running) return;
    const total = Math.min(0.05, dtReal) * this.speed;
    const steps = Math.max(1, Math.ceil(total / 0.05));
    for (let i = 0; i < steps && this.running; i++) this.step(total / steps);
    this.render();
  }

  step(dt) {
    this.time -= dt;
    this.frenzy = Math.max(0, this.frenzy - dt);
    for (const k in this.cooldowns) this.cooldowns[k] = Math.max(0, this.cooldowns[k] - dt);
    const fz = this.frenzy > 0 ? 1.5 : 1;

    for (const z of this.zombies) {
      if (z.dead) continue;
      this.tickStatus(z, dt);
      if (z.dead || z.status.stun) continue;
      z.cd -= dt;
      if (z.heals) {
        z.healCd -= dt;
        if (z.healCd <= 0) {
          z.healCd = 3;
          for (const o of this.zombies) if (!o.dead && dist(o, z) < 90) o.hp = Math.min(o.maxHp, o.hp + o.maxHp * 0.08 + z.atk);
          this.fx.push({ type: 'ring', x: z.x, y: z.y, r: 90, life: 0.6, max: 0.6, color: '#7dff6b' });
        }
      }
      const target = this.nearest(z, this.humans);
      if (!target) continue;
      const d = dist(z, target);
      if (d > z.range) this.moveToward(z, target.x, target.y, dt, fz);
      else if (z.cd <= 0) { z.cd = 1 / fz; this.attack(z, target); }
    }

    for (const h of this.humans) {
      if (h.dead) continue;
      this.tickStatus(h, dt);
      if (h.dead || h.status.stun) continue;
      h.cd -= dt;
      const near = this.nearest(h, this.zombies);
      if (near && dist(h, near) < 260) h.aggro = true;
      if (h.flees) {
        if (near && dist(h, near) < 140) {
          // run away from the closest zombie, toward the nearest edge
          const dx = h.x - near.x, dy = h.y - near.y, d = Math.hypot(dx, dy) || 1;
          this.moveToward(h, h.x + dx / d * 50 + 20, h.y + dy / d * 50, dt);
          if (h.x > W - 6 || h.y < 6 || h.y > H - 6) { h.dead = true; h.escaped = true; this.result.escaped++; this.texts.push({ x: h.x - 20, y: h.y, t: 'escaped', c: '#ccc', life: 1 }); }
        } else this.wander(h, dt);
        continue;
      }
      if (!h.aggro || !near) { this.wander(h, dt); continue; }
      // armed humans prefer taunting zombies nearby
      const taunter = this.nearest(h, this.zombies, z => z.taunt && dist(h, z) < 220);
      const target = taunter || near;
      const d = dist(h, target);
      if (d > h.range) this.moveToward(h, target.x, target.y, dt);
      else if (h.cd <= 0) { h.cd = h.kind === 'knife' ? 0.7 : 1.1; this.attack(h, target); }
    }

    // separation so units don't stack
    const all = this.zombies.concat(this.humans).filter(e => !e.dead);
    for (let i = 0; i < all.length; i++) for (let j = i + 1; j < all.length; j++) {
      const a = all[i], b = all[j];
      const dx = b.x - a.x, dy = b.y - a.y, d = Math.hypot(dx, dy), min = a.r * (a.wide || 1) + b.r * (b.wide || 1) - 4;
      if (d < min && d > 0) { const push = (min - d) / 2; a.x -= dx / d * push; a.y -= dy / d * push; b.x += dx / d * push; b.y += dy / d * push; }
    }
    for (const e of all) { e.x = Math.max(5, Math.min(W - 5, e.x)); e.y = Math.max(5, Math.min(H - 5, e.y)); }

    this.shots = this.shots.filter(s => {
      const t = s.tx;
      if (t.dead) return false;
      const dx = t.x - s.x, dy = t.y - s.y, d = Math.hypot(dx, dy);
      if (d < 8) { this.hit(s.src, t); return false; }
      s.x += dx / d * s.speed * dt; s.y += dy / d * s.speed * dt;
      return true;
    });
    this.fx = this.fx.filter(f => (f.life -= dt) > 0);
    this.texts = this.texts.filter(t => { t.y -= 22 * dt; return (t.life -= dt) > 0; });

    // miasma keeps slowing inside the cloud
    for (const f of this.fx) if (f.color === '#8a6bbf') for (const h of this.humans) if (!h.dead && Math.hypot(h.x - f.x, h.y - f.y) < f.r) h.status.slow = { t: 0.3, f: 0.5 };

    const humansLeft = this.humans.some(h => !h.dead);
    const zombiesLeft = this.zombies.some(z => !z.dead);
    if (this.time <= 0 || !humansLeft || !zombiesLeft) this.finish();
  }

  wander(h, dt) {
    if (!h.wander || dist(h, h.wander) < 5) h.wander = { x: Math.max(360, Math.min(W - 20, h.x + rand(-80, 80))), y: Math.max(20, Math.min(H - 20, h.y + rand(-80, 80))) };
    this.moveToward(h, h.wander.x, h.wander.y, dt, 0.35);
  }

  finish() {
    this.running = false;
    const r = this.result;
    for (const z of this.zombies) {
      const ref = z.ref;
      ref.hunts++;
      ref.kills += z.kills;
      if (z.dead) {
        // the fallen leave one or two body parts behind for you
        let n = 1 + (Math.random() < 0.5 ? 1 : 0) + (ref.passives.includes('scavenger') ? 1 : 0);
        const slots = Object.keys(ref.parts).sort(() => Math.random() - 0.5).slice(0, n);
        for (const s of slots) state.incomingParts.push({ id: state.nextPartId++, type: baseType(s), size: ref.parts[s].size, element: ref.parts[s].element, seed: Math.floor(Math.random() * 1000), x: 0, z: 0, rot: 0 });
        r.parts += slots.length;
        state.stats.zombiesLost++;
      } else {
        r.survivors++;
        if (ref.passives.includes('scavenger')) this.lootPart(4);
        ref.xp += (1 + z.kills * 0.25) * xpMult();
        while (ref.xp >= xpToLevel(ref)) {
          ref.xp -= xpToLevel(ref); ref.level++;
          r.levelUps.push(`${displayName(ref)} reached level ${ref.level}`);
          if (ref.level === 5 && ref.passives.length < 2) {
            const options = ['ferocious', 'thickhide', 'volatile', 'stride', 'glutton', 'rotcore', 'bloodhound', 'stubborn', 'scavenger'].filter(p => !ref.passives.includes(p));
            ref.passives.push(pick(options));
            r.levelUps.push(`${displayName(ref)} learned a second passive!`);
          }
        }
      }
    }
    // Rats scurry around the battlefield and bring back loot: waiting for pets at dawn.
    state.ratLoot = [];
    const tier = Math.max(0, AREAS.findIndex(a => a.id === this.area.id));
    for (let i = 0; i < ratCount(); i++) {
      if (Math.random() < 0.6) {
        const amount = Math.max(2, Math.round(4 * Math.pow(3, tier) * (0.7 + Math.random() * 0.8) * goldMult()));
        state.ratLoot.push({ kind: 'gold', amount });
        r.ratGold = (r.ratGold || 0) + amount;
      } else {
        const type = Math.random() < 0.05 ? 'brain' : pick(SLOTS);
        const size = 1 + Math.floor(Math.random() * Math.min(5, 2 + tier));
        state.ratLoot.push({ kind: 'part', part: { id: state.nextPartId++, type, size, element: null, seed: Math.floor(Math.random() * 1000), x: 0, z: 0, rot: 0 } });
        r.ratParts = (r.ratParts || 0) + 1;
      }
    }
    const deadIds = new Set(this.zombies.filter(z => z.dead).map(z => z.ref.id));
    state.zombies = state.zombies.filter(z => !deadIds.has(z.id));
    // the raided area grows more alert, others calm down
    for (const a of Object.keys(state.alert)) state.alert[a] = Math.max(0, state.alert[a] - 1);
    state.alert[this.area.id] = (state.alert[this.area.id] || 0) + 2;
    this.hooks.onEnd(r);
  }

  // ---------- drawing ----------
  render() {
    const c = this.ctx;
    c.fillStyle = this.area.ground; c.fillRect(0, 0, W, H);
    // moonlit vignette
    const g = c.createRadialGradient(W / 2, H / 2, 100, W / 2, H / 2, 600);
    g.addColorStop(0, 'rgba(0,0,0,0)'); g.addColorStop(1, 'rgba(0,0,10,0.55)');
    // graveyard side
    c.fillStyle = 'rgba(0,0,0,0.25)'; c.fillRect(0, 0, 170, H);
    for (const d of this.decor) {
      if (d.kind === 'house') {
        c.fillStyle = '#3d3530'; c.fillRect(d.x - 22 * d.s, d.y - 14 * d.s, 44 * d.s, 28 * d.s);
        c.fillStyle = '#5a2e26'; c.beginPath(); c.moveTo(d.x - 26 * d.s, d.y - 14 * d.s); c.lineTo(d.x, d.y - 30 * d.s); c.lineTo(d.x + 26 * d.s, d.y - 14 * d.s); c.fill();
        c.fillStyle = '#f2c86a'; c.fillRect(d.x - 6 * d.s, d.y - 6 * d.s, 8 * d.s, 8 * d.s);
      } else {
        c.fillStyle = '#1c2a18'; c.beginPath(); c.arc(d.x, d.y, 16 * d.s, 0, Math.PI * 2); c.fill();
      }
    }
    for (const f of this.fx) {
      c.globalAlpha = Math.min(1, f.life / f.max) * 0.6;
      c.fillStyle = f.color; c.beginPath(); c.arc(f.x, f.y, f.r * (f.max < 1 ? 1 - f.life / f.max * 0.3 : 1), 0, Math.PI * 2); c.fill();
      c.globalAlpha = 1;
    }
    for (const h of this.humans) if (!h.dead) this.drawHuman(h);
    for (const z of this.zombies) if (!z.dead) this.drawZombie(z);
    for (const s of this.shots) { c.fillStyle = s.color; c.beginPath(); c.arc(s.x, s.y, 3, 0, Math.PI * 2); c.fill(); }
    c.textAlign = 'center';
    for (const t of this.texts) { c.globalAlpha = Math.min(1, t.life * 2); c.fillStyle = t.c; c.font = 'bold 14px sans-serif'; c.fillText(t.t, t.x, t.y); }
    c.globalAlpha = 1;
    c.fillStyle = g; c.fillRect(0, 0, W, H);
    if (this.armed) {
      const ab = ABILITIES[this.armed];
      c.strokeStyle = '#fff'; c.setLineDash([6, 4]); c.beginPath(); c.arc(this.mouse.x, this.mouse.y, ab.radius, 0, Math.PI * 2); c.stroke(); c.setLineDash([]);
    }
  }

  drawStatus(e) {
    const c = this.ctx, s = e.status;
    const ring = (col) => { c.strokeStyle = col; c.lineWidth = 3; c.beginPath(); c.arc(e.x, e.y, e.r + 4, 0, Math.PI * 2); c.stroke(); c.lineWidth = 1; };
    if (s.burn) ring('#ff7a1a');
    if (s.poison) ring('#8cff3a');
    if (s.slow) ring('#7fe8ff');
    if (s.stun) { c.fillStyle = '#fff'; c.font = '12px sans-serif'; c.fillText('\u2605', e.x, e.y - e.r - 8); }
  }

  hpBar(e, w) {
    const c = this.ctx;
    c.fillStyle = '#000'; c.fillRect(e.x - w / 2, e.y - e.r * (e.tall || 1) - 10, w, 4);
    c.fillStyle = e.team === 'z' ? '#7dff6b' : '#ff6b6b';
    c.fillRect(e.x - w / 2, e.y - e.r * (e.tall || 1) - 10, w * Math.max(0, e.hp / e.maxHp), 4);
  }

  drawHuman(h) {
    const c = this.ctx;
    c.fillStyle = h.color; c.beginPath(); c.arc(h.x, h.y, h.r, 0, Math.PI * 2); c.fill();
    c.fillStyle = '#f1d3b0'; c.beginPath(); c.arc(h.x, h.y - 2, h.r * 0.5, 0, Math.PI * 2); c.fill();
    c.strokeStyle = '#222'; c.lineWidth = 2;
    if (h.kind === 'knife') { c.beginPath(); c.moveTo(h.x + 6, h.y); c.lineTo(h.x + 14, h.y - 6); c.stroke(); }
    if (h.ranged) { c.beginPath(); c.moveTo(h.x + 4, h.y + 2); c.lineTo(h.x + 18, h.y + 2); c.stroke(); }
    if (h.kind === 'farmer') { c.strokeStyle = '#8a6a3a'; c.beginPath(); c.moveTo(h.x + 8, h.y + 8); c.lineTo(h.x + 14, h.y - 12); c.stroke(); }
    c.lineWidth = 1;
    this.drawStatus(h);
    if (h.hp < h.maxHp) this.hpBar(h, 22);
  }

  drawZombie(z) {
    const c = this.ctx;
    const rx = z.r * z.wide, ry = z.r * z.tall;
    c.fillStyle = SIZE_COLORS[z.ref.parts.torso.size] || '#8fa37a';
    if (this.frenzy > 0) { c.fillStyle = '#c0704a'; }
    c.beginPath(); c.ellipse(z.x, z.y, rx, ry, 0, 0, Math.PI * 2); c.fill();
    c.strokeStyle = '#2a3020'; c.lineWidth = 2; c.stroke(); c.lineWidth = 1;
    for (const el of z.elements) { c.fillStyle = { fire: '#ff7a1a', ice: '#7fe8ff', poison: '#8cff3a' }[el.type]; c.beginPath(); c.arc(z.x + rx * 0.9, z.y + 3, 3.5, 0, Math.PI * 2); c.fill(); }
    c.fillStyle = '#fff'; c.beginPath(); c.arc(z.x - 3, z.y - 3, 2.5, 0, Math.PI * 2); c.arc(z.x + 4, z.y - 2, 2, 0, Math.PI * 2); c.fill();
    this.drawStatus(z);
    this.hpBar(z, 26);
    if (z.name) { c.fillStyle = '#d8ffb0'; c.font = 'bold 11px sans-serif'; c.textAlign = 'center'; c.fillText(z.name, z.x, z.y - ry - 14); }
  }
}
