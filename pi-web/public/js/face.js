// What a face does by itself: lips that follow a recording, lids, brows, and eyes that never quite hold still.
// The shapes were modelled for each head (art/talk.py) and the timing worked out from each recording (art/lips.py).
const clamp = (v, low, high) => Math.max(low, Math.min(high, v));

// letters in lips.js: which shapes they are made of
export const SOUNDS = {
  a: { aa: 0.9 }, E: { E: 0.85, aa: 0.12 }, O: { O: 0.85 }, U: { U: 0.9, O: 0.15 },
  P: { PP: 1 }, F: { FF: 0.95 }, D: { DD: 0.7, E: 0.12 }, S: { SS: 0.8 }, '.': {},
};
export const MOODS = {
  plain: {}, worry: { worry: 0.65, frown: 0.2, wide: 0.15 }, sad: { worry: 0.85, frown: 0.55, down: 0.25 },
  glad: { smile: 0.6, worry: 0.15 }, stern: { stern: 0.7, frown: 0.15 }, fear: { worry: 0.9, wide: 0.75 }, cold: { stern: 0.35 },
};
// what the words sound like they feel. Rough, and overruled by the cast lists in scenes.js
export function moodOf(words) {
  if (/!/.test(words)) return 'glad';
  if (/\b(sorry|sad|cried|died|dead|hurts?|blood|fever|wind|badly|gone|lose|bitten|please|sister|got Hari)\b/i.test(words)) return 'sad';
  if (/\?|\b(stuck|locked|don’t|can’t|scary|wasn’t|isn’t|nobody)\b/i.test(words)) return 'worry';
  return 'plain';
}

const LIPS = ['PP', 'FF', 'DD', 'SS', 'aa', 'E', 'O', 'U'], REST = ['worry', 'stern', 'smile', 'frown', 'wide', 'left', 'right', 'up', 'down'];

export class Face {
  constructor(body, random = Math.random) {
    Object.assign(this, { body, random, mood: 'plain', time: 0, blinkAt: 0.6 + random() * 2, blink: -1, lookAt: 0, look: [0, 0], tilt: [0, 0, 0], now: {} });
  }
  // sound: the letter being said, or null for a closed mouth; loud: 0 to 1
  tick(step, sound = null, loud = 0) {
    this.time += step;
    const { now, body } = this, want = {}, mood = MOODS[this.mood] || {};
    for (const [shape, much] of Object.entries(SOUNDS[sound] || {})) want[shape] = much * (0.62 + 0.38 * clamp(loud, 0, 1));
    for (const [shape, much] of Object.entries(mood)) want[shape] = much + Math.sin(this.time * 1.3 + much * 9) * 0.06;
    // a smile is let go of a little while its owner speaks, or no word could be formed
    if (sound && sound !== '.' && want.smile) want.smile *= 0.55;
    if (this.time > this.lookAt) {
      this.lookAt = this.time + 0.7 + this.random() * 2.4;
      this.look = this.random() < 0.45 ? [0, 0] : [(this.random() - 0.5) * 0.5, (this.random() - 0.5) * 0.3];
    }
    const [x, y] = this.look;
    for (const [shape, v] of [['left', -x], ['right', x], ['up', y], ['down', -y]]) want[shape] = (want[shape] || 0) + Math.max(0, v);
    // lips are quick, brows are slow
    for (const s of LIPS) now[s] = (now[s] || 0) + ((want[s] || 0) - (now[s] || 0)) * Math.min(1, step * (s === 'PP' ? 34 : 22));
    for (const s of REST) now[s] = (now[s] || 0) + ((want[s] || 0) - (now[s] || 0)) * Math.min(1, step * (s === 'left' || s === 'right' ? 26 : 5));
    if (this.blink < 0 && this.time > this.blinkAt) this.blink = 0;
    if (this.blink >= 0) {
      this.blink += step / 0.17;
      now.blink = Math.sin(clamp(this.blink, 0, 1) * Math.PI);
      if (this.blink >= 1) {
        this.blink = -1;
        // sometimes twice
        this.blinkAt = this.time + (this.random() < 0.16 ? 0.12 : 1.8 + this.random() * 3.6);
      }
    } else now.blink = 0;
    body.shapes(now);
    // the head goes with the voice: down on the loud words, and never the same way twice
    const beat = sound ? loud : 0;
    const [x0, y0, z0] = this.tilt;
    body.bend('head', x0 - 0.02 + beat * 0.07 + Math.sin(this.time * 0.9) * 0.025, y0 + Math.sin(this.time * 0.63) * 0.06, z0 + Math.sin(this.time * 0.47 + 1) * 0.035);
  }
}
