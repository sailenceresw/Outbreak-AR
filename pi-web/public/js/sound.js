// Every sound is made here, so there is nothing to download and nothing to license.
let audio, out, noise, wind, muted = false;

export const sound = {
  // browsers only allow sound after a touch
  wake() {
    if (audio) return void audio.resume();
    const Audio = window.AudioContext || window.webkitAudioContext;
    if (!Audio) return;
    audio = new Audio();
    const squash = audio.createDynamicsCompressor();
    squash.threshold.value = -16;
    out = audio.createGain();
    out.gain.value = muted ? 0 : 0.9;
    out.connect(squash).connect(audio.destination);
    noise = audio.createBuffer(1, audio.sampleRate * 2, audio.sampleRate);
    const data = noise.getChannelData(0);
    for (let i = 0; i < data.length; i++) data[i] = Math.random() * 2 - 1;
  },
  sleep() { audio?.suspend(); },
  mute(on) {
    muted = on;
    if (out) out.gain.setTargetAtTime(on ? 0 : 0.9, audio.currentTime, 0.05);
  },

  shot() {
    burst({ length: 0.32, volume: 1, type: 'lowpass', from: 5200, to: 240 });
    burst({ length: 0.05, volume: 0.7, type: 'highpass', from: 2400, to: 2400 });
    tone({ from: 190, to: 42, length: 0.16, volume: 0.9 });
    // the street answers
    burst({ at: 0.16, length: 0.9, volume: 0.1, type: 'bandpass', from: 900, to: 300 });
  },
  dry() { click(2200, 0.25); },
  reload() { click(900, 0.4, 0.12); click(700, 0.5, 0.62); click(1500, 0.6, 0.95); click(1100, 0.5, 1.03); },
  hit(pan, head) {
    burst({ length: 0.12, volume: 0.5, type: 'lowpass', from: 1500, to: 200, pan });
    if (head) burst({ length: 0.2, volume: 0.5, type: 'bandpass', from: 2600, to: 420, pan });
  },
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
