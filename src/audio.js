// Synthesized audio: ambient music and sound effects via WebAudio, with a volume mixer.
import { settings } from './state.js';

let ctx = null, master, musicBus, sfxBus, musicTimer = null, noiseBuf = null;

export function initAudio() {
  if (ctx) { if (ctx.state === 'suspended') ctx.resume(); return; }
  const AC = window.AudioContext || window.webkitAudioContext;
  if (!AC) return;
  ctx = new AC();
  master = ctx.createGain();
  musicBus = ctx.createGain();
  sfxBus = ctx.createGain();
  musicBus.connect(master); sfxBus.connect(master); master.connect(ctx.destination);
  noiseBuf = ctx.createBuffer(1, ctx.sampleRate, ctx.sampleRate);
  const d = noiseBuf.getChannelData(0);
  for (let i = 0; i < d.length; i++) d[i] = Math.random() * 2 - 1;
  applyVolumes();
  startMusic();
}

export function applyVolumes() {
  if (!ctx) return;
  master.gain.value = settings.master;
  musicBus.gain.value = settings.music * 0.5;
  sfxBus.gain.value = settings.sfx;
}

function tone(freq, dur, { type = 'sine', vol = 0.3, slide = 0, delay = 0, bus = sfxBus, attack = 0.005 } = {}) {
  if (!ctx) return;
  const t = ctx.currentTime + delay;
  const o = ctx.createOscillator(), g = ctx.createGain();
  o.type = type; o.frequency.setValueAtTime(freq, t);
  if (slide) o.frequency.exponentialRampToValueAtTime(Math.max(20, freq + slide), t + dur);
  g.gain.setValueAtTime(0.0001, t);
  g.gain.exponentialRampToValueAtTime(vol, t + attack);
  g.gain.exponentialRampToValueAtTime(0.0001, t + dur);
  o.connect(g); g.connect(bus);
  o.start(t); o.stop(t + dur + 0.05);
}

function noise(dur, { vol = 0.3, freq = 1200, q = 1, type = 'bandpass', delay = 0 } = {}) {
  if (!ctx) return;
  const t = ctx.currentTime + delay;
  const s = ctx.createBufferSource(); s.buffer = noiseBuf;
  const f = ctx.createBiquadFilter(); f.type = type; f.frequency.value = freq; f.Q.value = q;
  const g = ctx.createGain();
  g.gain.setValueAtTime(vol, t); g.gain.exponentialRampToValueAtTime(0.0001, t + dur);
  s.connect(f); f.connect(g); g.connect(sfxBus);
  s.start(t); s.stop(t + dur + 0.05);
}

export const sfx = {
  pickup: () => { tone(300, 0.12, { type: 'triangle', slide: 200, vol: 0.25 }); },
  deposit: () => { tone(220, 0.1, { type: 'square', vol: 0.12 }); tone(330, 0.15, { type: 'square', vol: 0.12, delay: 0.08 }); },
  wrong: () => { tone(140, 0.25, { type: 'sawtooth', vol: 0.15, slide: -60 }); },
  drop: () => { noise(0.15, { vol: 0.2, freq: 300 }); },
  zap: () => { noise(0.6, { vol: 0.5, freq: 2500, q: 0.5 }); tone(80, 0.8, { type: 'sawtooth', vol: 0.3, slide: 400 }); },
  groan: () => { tone(110, 0.9, { type: 'sawtooth', vol: 0.15, slide: -40, attack: 0.2 }); tone(116, 0.9, { type: 'sawtooth', vol: 0.1, slide: -50, attack: 0.2 }); },
  squeak: () => { tone(1800, 0.08, { type: 'sine', vol: 0.15, slide: 600 }); tone(2200, 0.08, { type: 'sine', vol: 0.12, slide: 500, delay: 0.1 }); },
  coin: () => { tone(988, 0.08, { type: 'square', vol: 0.08 }); tone(1319, 0.2, { type: 'square', vol: 0.08, delay: 0.07 }); },
  buy: () => { tone(523, 0.1, { type: 'triangle', vol: 0.2 }); tone(784, 0.2, { type: 'triangle', vol: 0.2, delay: 0.08 }); },
  hit: () => { noise(0.07, { vol: 0.12, freq: 800 }); },
  gun: () => { noise(0.12, { vol: 0.18, freq: 2000, q: 0.3 }); },
  spit: () => { noise(0.1, { vol: 0.1, freq: 600, q: 3 }); },
  death: () => { tone(200, 0.4, { type: 'triangle', vol: 0.15, slide: -150 }); },
  boom: () => { noise(0.5, { vol: 0.4, freq: 200, type: 'lowpass' }); },
  ability: () => { tone(200, 0.3, { type: 'sawtooth', vol: 0.15, slide: 300 }); noise(0.3, { vol: 0.15, freq: 900 }); },
  bell: () => { [0, 0.02].forEach(d => tone(196, 2.5, { type: 'sine', vol: 0.3, delay: d })); tone(392, 1.5, { type: 'sine', vol: 0.1 }); },
  // Needle punching through skin, then the thread being pulled tight.
  stitch: () => { tone(1500 + Math.random() * 300, 0.03, { type: 'triangle', vol: 0.12, slide: -600 }); noise(0.05, { vol: 0.18, freq: 4200, q: 2, delay: 0.015 }); noise(0.16, { vol: 0.14, freq: 1700 + Math.random() * 400, q: 4, delay: 0.07 }); },
  // The altar swallows two parts and spits out a new one.
  sacrifice: () => { noise(0.7, { vol: 0.35, freq: 160, type: 'lowpass' }); tone(65, 1.2, { type: 'sawtooth', vol: 0.22, slide: -25, attack: 0.05 }); tone(220, 1.1, { type: 'sine', vol: 0.12, slide: 440, delay: 0.35, attack: 0.3 }); tone(330, 1.0, { type: 'sine', vol: 0.08, slide: 660, delay: 0.45, attack: 0.3 }); },
  click: () => { tone(600, 0.04, { type: 'square', vol: 0.05 }); },
};

// Slow, gloomy generative music: a drone plus a minor-key music-box melody.
function startMusic() {
  const drone = (f) => {
    const o = ctx.createOscillator(), g = ctx.createGain(), lfo = ctx.createOscillator(), lg = ctx.createGain();
    o.type = 'sawtooth'; o.frequency.value = f;
    const filt = ctx.createBiquadFilter(); filt.type = 'lowpass'; filt.frequency.value = 300;
    lfo.frequency.value = 0.07; lg.gain.value = 150; lfo.connect(lg); lg.connect(filt.frequency);
    g.gain.value = 0.05;
    o.connect(filt); filt.connect(g); g.connect(musicBus);
    o.start(); lfo.start();
  };
  drone(55); drone(55.4); drone(82.4);
  const scale = [220, 261.6, 293.7, 329.6, 349.2, 415.3, 440, 523.3];
  let step = 0;
  musicTimer = setInterval(() => {
    if (!ctx || ctx.state !== 'running') return;
    step++;
    if (Math.random() < 0.55) {
      const f = scale[Math.floor(Math.random() * scale.length)];
      tone(f, 1.6, { type: 'triangle', vol: 0.12, bus: musicBus });
      if (step % 4 === 0) tone(f / 2, 2.5, { type: 'sine', vol: 0.1, bus: musicBus });
    }
  }, 700);
}
