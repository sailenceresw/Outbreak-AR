// Every sound but the voices is made here, so there is little to download and nothing to license.
import { LIPS } from './lips.js';
import { SAID } from './said.js';

const VOICES = window.outbreakVoices || '/voice/';
const LOUD = 1.5;
let audio, out, noise, wind, score, talking, ear, muted = false;
const heard = new Uint8Array(256);
const spoken = new Map();

// An iPhone with its side switch on silent mutes web games but not films. Saying "this is playback" makes it treat
// the game like a film. Older iPhones have no such setting, and there a silent clip on repeat does the same.
let unmuted = false;
function unmute() {
  if (unmuted) return;
  unmuted = true;
  if (navigator.audioSession) {
    navigator.audioSession.type = 'playback';
    return;
  }
  if (!/iP(hone|ad|od)/.test(navigator.userAgent)) return;
  const rate = 8000, bytes = new Uint8Array(44 + rate), view = new DataView(bytes.buffer);
  const put = (at, text) => [...text].forEach((c, i) => { bytes[at + i] = c.charCodeAt(0); });
  put(0, 'RIFF'); view.setUint32(4, 36 + rate, true); put(8, 'WAVEfmt ');
  view.setUint32(16, 16, true); view.setUint16(20, 1, true); view.setUint16(22, 1, true);
  view.setUint32(24, rate, true); view.setUint32(28, rate, true); view.setUint16(32, 1, true); view.setUint16(34, 8, true);
  put(36, 'data'); view.setUint32(40, rate, true); bytes.fill(128, 44);
  const clip = new window.Audio(URL.createObjectURL(new Blob([bytes], { type: 'audio/wav' })));
  clip.loop = true;
  clip.play().catch(() => { unmuted = false; });
}

// how deep, how long and how loud each gun is, next to the pistol
const VOICE_OF = { pistol: [1, 1, 1], revolver: [0.72, 1.5, 1], shotgun: [0.55, 1.9, 1], smg: [1.25, 0.6, 0.6], rifle: [0.9, 0.9, 0.85] };
export const sound = {
  // browsers only allow sound after a touch
  wake() {
    unmute();
    if (audio) return void (audio.state !== 'running' && audio.resume().catch(() => {}));
    const Audio = window.AudioContext || window.webkitAudioContext;
    if (!Audio) return;
    audio = new Audio();
    const squash = audio.createDynamicsCompressor();
    squash.threshold.value = -16;
    out = audio.createGain();
    out.gain.value = muted ? 0 : LOUD;
    out.connect(squash).connect(audio.destination);
    noise = audio.createBuffer(1, audio.sampleRate * 2, audio.sampleRate);
    const data = noise.getChannelData(0);
    for (let i = 0; i < data.length; i++) data[i] = Math.random() * 2 - 1;
    // made asleep on some phones, even inside a touch
    audio.resume().catch(() => {});
  },
  get awake() { return audio?.state === 'running'; },

  // ---------- voices ----------
  // fetches lines before they are needed; lines are [who, words]
  ready(lines) { for (const line of lines) if (!line.black) void load(line); },
  // says a line. Resolves with its length in seconds as it starts, or 0 when there is nothing to hear
  async say(who, words) {
    this.hush();
    const lips = LIPS[SAID[`${who}|${words}`]];
    // with nothing to hear, the mouth still tells the story in its own time
    const mime = () => {
      if (!lips) return 0;
      talking = { lips, since: performance.now() };
      return lips.length / 20;
    };
    if (!audio) return mime();
    const mine = (talking = {}), wait = new Promise((resolve) => setTimeout(resolve, 2500));
    const clip = await Promise.race([load([who, words]), wait]);
    if (talking !== mine) return 0;
    if (!clip) return mime();
    const voice = audio.createBufferSource(), level = audio.createGain();
    voice.buffer = clip;
    level.gain.value = 0.85;
    ear ||= audio.createAnalyser();
    ear.fftSize = 512;
    voice.connect(level).connect(out);
    voice.connect(ear);
    voice.start();
    mine.speaking = true;
    Object.assign(mine, { lips, since: performance.now() });
    mine.stop = () => voice.stop();
    score?.level.gain.setTargetAtTime(0.35, audio.currentTime, 0.2);
    voice.onended = () => { mine.speaking = false; score?.level.gain.setTargetAtTime(1, audio.currentTime, 0.8); };
    return clip.duration;
  },
  hush() { talking?.stop?.(); talking = null; },
  // which shape the mouth has right now, as a letter from lips.js, or null when nobody is speaking
  mouth() {
    if (!talking?.lips) return null;
    // lips are there a moment before the sound is
    const at = Math.floor(((performance.now() - talking.since) / 1000 + 0.045) * 20);
    return talking.lips[at] || null;
  },
  // how open a mouth should be right now, 0 to 1
  loud() {
    if (talking?.lips && !talking.speaking) return this.mouth() && this.mouth() !== '.' ? 0.7 : 0;
    if (!talking?.speaking || !ear) return 0;
    ear.getByteTimeDomainData(heard);
    let sum = 0;
    for (const v of heard) sum += (v - 128) ** 2;
    return Math.min(1, Math.sqrt(sum / heard.length) / 26);
  },
  // a big dog: two short barks, each a falling note with breath in it
  bark(pan) {
    for (const [at, high] of [[0, 1], [0.27, 0.92]]) {
      tone({ at, from: 470 * high, to: 165, length: 0.15, volume: 0.42, pan, shape: 'sawtooth', cut: 1500 });
      tone({ at, from: 240 * high, to: 95, length: 0.17, volume: 0.5, pan, shape: 'triangle' });
      burst({ at, length: 0.13, volume: 0.34, type: 'bandpass', from: 1300 * high, to: 480, pan });
    }
  },
  growl(pan) { for (let i = 0; i < 13; i++) tone({ at: i * 0.1, from: 78 + Math.random() * 18, to: 60, length: 0.12, volume: 0.24, pan, shape: 'sawtooth', cut: 520 }); },
  rummage() { for (let i = 0; i < 5; i++) burst({ at: i * 0.26 + Math.random() * 0.08, length: 0.16, volume: 0.16, type: 'bandpass', from: 700 + Math.random() * 1400, to: 400 }); },
  // a low drum under a new scene
  cut() { tone({ from: 62, to: 34, length: 1.5, volume: 0.6 }); burst({ length: 1.2, volume: 0.08, type: 'lowpass', from: 700, to: 120, soft: true }); },

  // ---------- music: one low held chord, and now and then a far-off note ----------
  music(on) {
    if (!audio || Boolean(on) === Boolean(score)) return;
    if (!on) {
      const old = score;
      score = null;
      clearTimeout(old.next);
      old.level.gain.setTargetAtTime(0, audio.currentTime, 0.7);
      setTimeout(() => old.notes.forEach((n) => n.stop()), 3500);
      return;
    }
    const level = audio.createGain(), dull = audio.createBiquadFilter(), sway = audio.createOscillator(), depth = audio.createGain();
    level.gain.value = 0;
    level.gain.setTargetAtTime(1, audio.currentTime, 2);
    dull.type = 'lowpass';
    dull.frequency.value = 620;
    sway.frequency.value = 0.07;
    depth.gain.value = 260;
    sway.connect(depth).connect(dull.frequency);
    dull.connect(level).connect(out);
    const notes = [110, 110.6, 164.8, 261.6, 329].map((f, i) => {
      const n = audio.createOscillator(), g = audio.createGain();
      n.type = i < 3 ? 'sawtooth' : 'triangle';
      n.frequency.value = f;
      g.gain.value = [0.05, 0.05, 0.035, 0.03, 0.018][i];
      n.connect(g).connect(dull);
      n.start();
      return n;
    });
    sway.start();
    score = { level, notes: [...notes, sway], next: 0 };
    const far = () => {
      if (!score) return;
      if (audio.state === 'running' && !talking) {
        const f = [440, 523.3, 493.9, 659.3, 392][Math.floor(Math.random() * 5)];
        tone({ from: f, to: f * 0.995, length: 3.4, volume: 0.05, pan: Math.random() - 0.5 });
      }
      score.next = setTimeout(far, 4500 + Math.random() * 6000);
    };
    score.next = setTimeout(far, 3000);
  },
  sleep() { audio?.suspend(); },
  mute(on) {
    muted = on;
    if (out) out.gain.setTargetAtTime(on ? 0 : LOUD, audio.currentTime, 0.05);
  },

  shot(gun = 'pistol') {
    // a crossbow only snaps, hums and hisses away
    if (gun === 'crossbow') {
      click(1500, 0.6);
      tone({ from: 150, to: 70, length: 0.22, volume: 0.5 });
      return void burst({ at: 0.02, length: 0.24, volume: 0.22, type: 'bandpass', from: 4200, to: 1300 });
    }
    const [deep, long, loud] = VOICE_OF[gun] || VOICE_OF.pistol;
    burst({ length: 0.32 * long, volume: loud, type: 'lowpass', from: 5200 * deep, to: 240 * deep });
    burst({ length: 0.05, volume: 0.7 * loud, type: 'highpass', from: 2400, to: 2400 });
    tone({ from: 190 * deep, to: 42 * deep, length: 0.16 * long, volume: 0.9 * loud });
    // the street answers
    burst({ at: 0.16, length: 0.9 * long, volume: 0.1 * loud, type: 'bandpass', from: 900 * deep, to: 300 });
    // and the pump
    if (gun === 'shotgun') { click(620, 0.5, 0.34); click(900, 0.55, 0.52); }
  },
  dry() { click(2200, 0.25); },
  reload() { click(900, 0.4, 0.12); click(700, 0.5, 0.62); click(1500, 0.6, 0.95); click(1100, 0.5, 1.03); },
  hit(pan, head) {
    burst({ length: 0.12, volume: 0.5, type: 'lowpass', from: 1500, to: 200, pan });
    if (head) burst({ length: 0.2, volume: 0.5, type: 'bandpass', from: 2600, to: 420, pan });
  },
  // each headshot in a row rings a little higher
  chain(n) { tone({ from: 520 * 1.06 ** Math.min(n, 12), to: 520 * 1.06 ** Math.min(n, 12), length: 0.22, volume: 0.11 }); },
  pickup() { click(1300, 0.5); click(800, 0.5, 0.09); click(1700, 0.35, 0.2); },
  boards(pan) { burst({ length: 0.16, volume: 0.8, type: 'lowpass', from: 900, to: 160, pan }); burst({ at: 0.03, length: 0.09, volume: 0.35, type: 'bandpass', from: 2300, to: 900, pan }); },
  drop(pan) { tone({ from: 95, to: 38, length: 0.2, volume: 0.55, pan, at: 0.42 }); },
  bite() {
    burst({ length: 0.3, volume: 0.9, type: 'lowpass', from: 900, to: 120 });
    tone({ from: 70, to: 34, length: 0.4, volume: 1 });
  },
  // a throat: a buzzing tone pushed through two moving vowels
  groan(pan, near, deep = 1) {
    if (!audio) return;
    const length = 0.9 + Math.random() * 1.1, start = audio.currentTime, pitch = (62 + Math.random() * 34) / deep;
    const voice = audio.createOscillator(), shake = audio.createOscillator(), depth = audio.createGain(), level = audio.createGain();
    voice.type = 'sawtooth';
    voice.frequency.setValueAtTime(pitch, start);
    voice.frequency.linearRampToValueAtTime(pitch * (1.1 + Math.random() * 0.5), start + length * 0.4);
    voice.frequency.linearRampToValueAtTime(pitch * 0.7, start + length);
    shake.frequency.value = 19 + Math.random() * 12;
    depth.gain.value = pitch * 0.17;
    shake.connect(depth).connect(voice.frequency);
    const loud = 0.05 + near * 0.34;
    level.gain.setValueAtTime(0, start);
    level.gain.linearRampToValueAtTime(loud, start + 0.16);
    level.gain.linearRampToValueAtTime(0, start + length);
    for (const [low, high, q] of [[420, 640, 5], [980, 760, 8]]) {
      const f = audio.createBiquadFilter();
      f.type = 'bandpass';
      f.Q.value = q;
      f.frequency.setValueAtTime(low, start);
      f.frequency.linearRampToValueAtTime(high, start + length * 0.5);
      f.frequency.linearRampToValueAtTime(low * 0.8, start + length);
      voice.connect(f).connect(level);
    }
    level.connect(side(pan));
    voice.start(start);
    shake.start(start);
    voice.stop(start + length);
    shake.stop(start + length);
    burst({ length, volume: loud * 0.5, type: 'bandpass', from: 700, to: 420, pan, soft: true });
  },
  // two torn voices sliding up and breaking
  scream(where) {
    for (const [f, v, at] of [[620, 0.16, 0], [935, 0.11, 0.04], [410, 0.12, 0.09]]) tone({ at, from: f, to: f * 1.9, length: 1.1, volume: v, pan: where, shape: 'sawtooth', soft: true });
    for (const [f, v] of [[1240, 0.13], [1710, 0.08]]) tone({ at: 0.8, from: f, to: f * 0.55, length: 1.5, volume: v, pan: where, shape: 'sawtooth', soft: true });
    burst({ length: 2.3, volume: 0.22, type: 'bandpass', from: 1500, to: 2600, pan: where, soft: true });
  },
  toss() { burst({ length: 0.25, volume: 0.14, type: 'bandpass', from: 500, to: 1400, soft: true }); click(2600, 0.25, 0.02); },
  blast(where, near) {
    burst({ length: 1.5, volume: 1.1 * near, type: 'lowpass', from: 1800, to: 50, pan: where });
    tone({ from: 95, to: 24, length: 0.9, volume: 1.2 * near, pan: where });
    burst({ at: 0.25, length: 2.4, volume: 0.2 * near, type: 'bandpass', from: 700, to: 160, soft: true });
  },
  // feet: boards ring, tar scrapes, grass gives
  step(push, on) {
    const [from, to, volume] = { wood: [420, 120, 0.2], road: [900, 300, 0.1], grass: [520, 260, 0.08] }[on];
    burst({ length: 0.1, volume: volume * (0.35 + push), type: 'lowpass', from, to, pan: (this.foot = -(this.foot || 0.12)) });
  },
  take() { click(1300, 0.3); click(2100, 0.3, 0.07); },
  radio() { burst({ length: 0.16, volume: 0.07, type: 'highpass', from: 2600, to: 3400 }); click(1700, 0.12, 0.15); },
  knock(at = 0) {
    tone({ at, from: 172, to: 74, length: 0.13, volume: 1 });
    burst({ at, length: 0.05, volume: 0.6, type: 'lowpass', from: 1300, to: 300 });
    burst({ at: at + 0.02, length: 0.3, volume: 0.13, type: 'bandpass', from: 260, to: 150 });
  },
  breath(pan, close) {
    burst({ length: 1.15, volume: 0.09 + close * 0.3, type: 'bandpass', from: 380, to: 900, pan, soft: true });
    burst({ at: 1.35, length: 1.3, volume: 0.07 + close * 0.24, type: 'bandpass', from: 700, to: 260, pan, soft: true });
  },
  heart(strength) {
    tone({ from: 64, to: 38, length: 0.12, volume: 0.5 * strength });
    tone({ at: 0.2, from: 56, to: 34, length: 0.13, volume: 0.36 * strength });
  },
  thunder() { burst({ at: 0.7, length: 3.4, volume: 0.55, type: 'lowpass', from: 320, to: 48, soft: true }); },
  door() {
    click(500, 0.7);
    tone({ at: 0.12, from: 210, to: 330, length: 0.7, volume: 0.05, shape: 'sawtooth' });
    burst({ at: 0.1, length: 0.8, volume: 0.1, type: 'bandpass', from: 700, to: 1500, soft: true });
  },
  bell() { for (const [f, v] of [[196, 0.3], [392, 0.16], [523, 0.1], [1180, 0.04]]) tone({ from: f, to: f, length: 3.2, volume: v }); },
  dawn() { [196, 246.9, 293.7, 392].forEach((f, i) => tone({ at: i * 0.4, from: f, to: f, length: 5, volume: 0.1, soft: true })); },
  cured() { [293.7, 392, 493.9, 587.3].forEach((f, i) => tone({ at: i * 0.13, from: f, to: f, length: 1.7, volume: 0.14, soft: true })); },
  turned() {
    tone({ from: 110, to: 27, length: 2.6, volume: 0.6, shape: 'sawtooth', cut: 300 });
    this.groan(0, 1, 1.6);
  },
  // wind, and rain when it falls
  weather(name) {
    if (!audio) return;
    wind?.stop();
    if (!name) return void (wind = null);
    const wet = name === 'rain' || name === 'storm';
    wind = audio.createBufferSource();
    wind.buffer = noise;
    wind.loop = true;
    const f = audio.createBiquadFilter(), g = audio.createGain(), sway = audio.createOscillator(), depth = audio.createGain();
    f.type = wet ? 'highpass' : 'bandpass';
    f.frequency.value = wet ? 2600 : 330;
    g.gain.value = wet ? 0.035 : 0.1;
    sway.frequency.value = 0.13;
    depth.gain.value = wet ? 500 : 150;
    sway.connect(depth).connect(f.frequency);
    wind.connect(f).connect(g).connect(out);
    wind.start();
    sway.start();
    wind.onended = () => sway.stop();
  },
};

function load([who, words]) {
  const key = `${who}|${words}`;
  if (!audio || !SAID[key]) return Promise.resolve(null);
  if (!spoken.has(key)) {
    const making = fetch(`${VOICES}${SAID[key]}.mp3`)
      .then((answer) => { if (!answer.ok) throw new Error(`voice ${answer.status}`); return answer.arrayBuffer(); })
      // the older way of asking, because some phones only have that
      .then((data) => new Promise((resolve, reject) => { audio.decodeAudioData(data, resolve, reject); }))
      .catch(() => { spoken.delete(key); return null; });
    spoken.set(key, making);
  }
  return spoken.get(key);
}

function side(pan = 0) {
  if (!audio.createStereoPanner) return out;
  const p = audio.createStereoPanner();
  p.pan.value = Math.max(-1, Math.min(1, pan));
  p.connect(out);
  return p;
}
function shapeOf(level, start, length, volume, soft) {
  level.gain.setValueAtTime(0.0001, start);
  level.gain.linearRampToValueAtTime(volume, start + (soft ? length * 0.3 : 0.004));
  level.gain.exponentialRampToValueAtTime(0.0001, start + length);
}
function burst({ at = 0, length, volume, type, from, to, pan, soft }) {
  if (!audio) return;
  const start = audio.currentTime + at, source = audio.createBufferSource(), f = audio.createBiquadFilter(), level = audio.createGain();
  source.buffer = noise;
  source.loop = true;
  f.type = type;
  f.frequency.setValueAtTime(from, start);
  f.frequency.exponentialRampToValueAtTime(to, start + length);
  shapeOf(level, start, length, volume, soft);
  source.connect(f).connect(level).connect(side(pan));
  source.start(start, Math.random());
  source.stop(start + length + 0.05);
}
function tone({ at = 0, from, to, length, volume, pan, shape = 'sine', soft, cut }) {
  if (!audio) return;
  const start = audio.currentTime + at, source = audio.createOscillator(), level = audio.createGain();
  source.type = shape;
  source.frequency.setValueAtTime(from, start);
  source.frequency.exponentialRampToValueAtTime(to, start + length);
  shapeOf(level, start, length, volume, soft);
  let last = source;
  if (cut) {
    last = audio.createBiquadFilter();
    last.frequency.value = cut;
    source.connect(last);
  }
  last.connect(level).connect(side(pan));
  source.start(start);
  source.stop(start + length + 0.05);
}
const click = (pitch, volume, at = 0) => burst({ at, length: 0.045, volume, type: 'bandpass', from: pitch, to: pitch * 0.7 });
