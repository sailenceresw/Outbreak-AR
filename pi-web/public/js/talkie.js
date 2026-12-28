// The director: turns what is said into pictures. Give it the lines and where everybody stands, and it answers with one or
// two shots for each line: who is seen, from where, how they hold themselves, and where the light comes from.
// Somebody far away is shown where they are, not as a voice. No drawing here, so the tests can check every scene.
import { moodOf } from './face.js';
import { CUTS } from './scenes.js';
import { clear, ground, isFree } from './town.js';

const WARM = '#ffd9ab', COLD = '#bcd4ea', LAB = '#e9e2c4';
const between = (a, b) => Math.hypot(a.x - b.x, a.z - b.z);
const HEAD = 1.5;

// where the ones on the other end of the line are, and who is with them. at: x, z; the camera looks from +z towards them
const AWAY = {
  Mira: { place: 'lab', who: 'mira', at: [0, -2.4], face: 0.12, light: LAB, others: [['suraj', { at: [-1.25, -3.3], face: 0.55, clip: 'listen' }]] },
  Suraj: { place: 'lab', who: 'suraj', at: [0.35, 0.3], face: -0.1, light: LAB, others: [] },
  Asha: { place: 'ward', who: 'asha', at: [-0.4, 1.2], face: 0.15, light: '#dff0ff', others: [] },
  Sagar: { place: 'street', who: 'town4', at: [-27.4, -45.9], face: 0.2, light: '#ffcf98', others: [] },
};
export const isAway = (who) => Boolean(AWAY[who]);
// the hands follow the feeling. Men's and women's clips were recorded apart
const ACTS = { plain: 'talk', worry: 'plead', fear: 'plead', sad: 'sad', glad: 'glad', stern: 'talk', cold: 'talk' };
const WOMEN = new Set(['mira', 'asha', 'town1', 'town2', 'medic']);
export function actFor(who, mood) {
  const act = ACTS[mood] || 'talk';
  if (!WOMEN.has(who)) return act === 'glad' ? 'talk' : act;
  return `${act}F`;
}
const hearing = (who) => (WOMEN.has(who) ? 'listenF' : 'listen');

// a camera spot beside the line from one to the other, on whichever side has room for it
function spot(from, towards, back, side, to) {
  const dx = towards.x - from.x, dz = towards.z - from.z, far = Math.hypot(dx, dz) || 1, fx = dx / far, fz = dz / far;
  let best = null;
  for (const near of [1, 0.8, 0.62, 0.45]) for (const s of [side, -side]) {
    const p = { x: from.x + fx * back * near - fz * s * near, z: from.z + fz * back * near + fx * s * near };
    best ||= p;
    if (isFree(p, 0.12) && clear(p, to || from)) return p;
  }
  return best;
}
const light = (colour, power, head, cam) => {
  // from the camera's side and above it, so a face has a bright cheek and a dark one
  const dx = cam.x - head.x, dz = cam.z - head.z;
  return [colour, power, [head.x + dx * 0.8 + dz * 0.75, (head.y ?? HEAD) + 0.75, head.z + dz * 0.8 - dx * 0.75], [head.x, (head.y ?? HEAD) - 0.1, head.z]];
};

// somebody's face, close. push: how much nearer the camera creeps while they speak
function close(who, at, towards, floor, { fov = 34, back = 0.88, side = 0.28, push = 0.12, mood = 'plain', talks = true, clip, colour = WARM, place = 'street', others = [], power = 6 }) {
  const cam = place === 'street' ? spot(at, towards, back, side) : spotIn(at, towards, back, side), k = 1 - push;
  const low = floor + HEAD + (at.tall || 0);
  return {
    place, fov, from: [cam.x, low + 0.05, cam.z], to: [at.x + (cam.x - at.x) * k, low + 0.03, at.z + (cam.z - at.z) * k], look: [at.x, low - 0.02, at.z],
    light: light(colour, power, { ...at, y: low }, cam),
    cast: [[who, { at: [at.x, at.z], y: floor, face: Math.atan2(towards.x - at.x, towards.z - at.z), clip: clip || (talks ? actFor(who, mood) : hearing(who)), talks, mood }], ...others],
  };
}
// rooms seen only by the camera have no walls to ask about
function spotIn(at, towards, back, side) {
  const dx = towards.x - at.x, dz = towards.z - at.z, far = Math.hypot(dx, dz) || 1;
  return { x: at.x + (dx / far) * back - (dz / far) * side, z: at.z + (dz / far) * back + (dx / far) * side };
}
// one over the other's shoulder
function over(a, b, floor, { who, other, mood = 'plain', talks = true, side = 0.42 }) {
  const cam = spot(b, a, -0.85, side, a), low = floor + HEAD;
  const toB = Math.atan2(b.x - a.x, b.z - a.z);
  return {
    place: 'street', fov: 40, from: [cam.x, low + 0.16, cam.z], to: [cam.x + (a.x - cam.x) * 0.06, low + 0.13, cam.z + (a.z - cam.z) * 0.06], look: [a.x, low - 0.08, a.z],
    light: light(WARM, 9, { ...a, y: low }, cam),
    cast: [[who, { at: [a.x, a.z], y: floor, face: toB, clip: talks ? actFor(who, mood) : hearing(who), talks, mood }], [other, { at: [b.x, b.z], y: floor, face: toB + Math.PI, clip: hearing(other) }]],
  };
}
// you, waist up, with the street behind you
function alone(who, at, facing, floor, { clip, mood = 'worry', side = 0.5, back = 1.7, fov = 40, talks = false }) {
  const ahead = { x: at.x + Math.sin(facing), z: at.z + Math.cos(facing) };
  return close(who, at, ahead, floor, { fov, back, side, push: 0.1, mood, talks, clip, power: 8 });
}
// the thing itself, close enough to read
function insert(thing, from) {
  const cam = spot(thing, from, 0.62, 0.16), y = thing.y;
  return { place: 'street', fov: 34, from: [cam.x, y + 0.5, cam.z], to: [thing.x + (cam.x - thing.x) * 0.75, y + 0.4, thing.z + (cam.z - thing.z) * 0.75], look: [thing.x, y + 0.02, thing.z], light: [WARM, 9, [cam.x + 0.3, y + 1.3, cam.z], [thing.x, y, thing.z]], cast: [], things: true };
}

// where you are about to go, seen first from above. The two houses you can walk into turn their backs to the camera
function ahead(goal) {
  const indoors = goal.z > 0, at = indoors ? { x: goal.x, z: -0.8 } : { x: goal.look?.[0] ?? goal.x, z: goal.look?.[1] ?? goal.z };
  const from = indoors ? { x: goal.x * 0.8, z: -7 } : { x: goal.x + (goal.x < -24 ? 5 : goal.x > 8 ? -5 : 3), z: goal.z + 6 }, y = 1.3;
  return { place: 'street', fov: 52, from: [from.x, 4.4, from.z], to: [from.x + (at.x - from.x) * 0.22, 2.9, from.z + (at.z - from.z) * 0.22], look: [at.x, y, at.z], light: [WARM, 60, [from.x, 6.4, from.z], [at.x, 0.8, at.z]], cast: [] };
}

// lines: [who, words] or { black }. set: { you, me: {x, z}, face, person: { who, name, x, z }, thing: { x, y, z }, goal }.
// Answers with one take for each line: { who, words, shots, far } or { black }
export function direct(lines, set) {
  const { you, me, person, thing, goal } = set, floor = ground(me), takes = [];
  // the two stand a step and a half apart, whatever the feet were doing
  let mine = me;
  if (person) {
    const far = between(me, person) || 1;
    mine = { x: person.x + ((me.x - person.x) / far) * 1.3, z: person.z + ((me.z - person.z) / far) * 1.3 };
    if (!isFree(mine, 0.2)) mine = me;
  }
  let spoken = 0, told = 0, radio = 0;
  const last = lines.findLast((line) => !line.black && !line[0]);
  for (const line of lines) {
    if (line.black) {
      takes.push({ black: true });
      continue;
    }
    const [who, words] = line, cut = CUTS[words] || CUTS[who], mood = cut?.mood || moodOf(words), long = words.length > 62;
    let shots;
    // a voice with no face is heard on yours, every other time
    if (cut?.radio && you && !person && (long || radio++ % 2)) shots = [...(long ? cut.shots : []), alone(you, mine, set.face ?? Math.PI, floor, { clip: 'hears', mood: who === 'Halden' ? 'stern' : 'worry', back: 1.1, fov: 36, side: 0.35 })];
    else if (cut?.shots) shots = cut.shots.map((shot) => ({ ...shot, cast: shot.cast.filter(([w]) => w !== 'you' || you).map(([w, part]) => [w === 'you' ? you : w, part]) }));
    else if (person && who === person.name) {
      const a = { x: person.x, z: person.z }, facing = you ? over(a, mine, floor, { who: person.who, other: you, mood }) : null;
      const tight = close(person.who, a, mine, floor, { mood, side: spoken % 2 ? -0.3 : 0.3, others: [] });
      shots = !facing || spoken % 3 === 1 ? [tight] : long ? [facing, tight] : spoken % 3 === 2 ? [close(person.who, a, mine, floor, { mood, back: 0.78, fov: 32, side: 0.2 })] : [facing];
      spoken++;
    } else if (AWAY[who]) {
      const w = AWAY[who], at = { x: w.at[0], z: w.at[1] }, ahead = { x: at.x + Math.sin(w.face), z: at.z + Math.cos(w.face) }, level = w.place === 'street' ? ground(at) : 0;
      const seen = (more) => close(w.who, at, ahead, level, { mood, colour: w.light, place: w.place, others: w.others, ...more });
      const wide = seen({ back: 1.9, side: 0.55, fov: 42, power: w.who === 'asha' ? 7 : 11 }), tight = seen({ side: -0.28, power: w.who === 'asha' ? 3 : 5 });
      shots = spoken % 2 ? [tight] : long ? [wide, tight] : [wide];
      // and now and then you, listening
      if (you && spoken % 3 === 2 && !person) shots = [tight, alone(you, mine, set.face ?? Math.PI, floor, { clip: 'hears', mood: 'worry', back: 1.25, fov: 36 })];
      spoken++;
    } else if (goal && line === last) {
      const self = you && alone(you, mine, set.face ?? Math.PI, floor, { clip: 'search', side: -0.5 });
      shots = self && lines.length === 1 ? [self, ahead(goal)] : [ahead(goal)];
    } else if (person && told % 2 === 0) shots = [close(person.who, person, mine, floor, { mood: cut?.mood || 'sad', talks: false, back: 1.15 })];
    else if (thing && told % 2 === 0) shots = [insert(thing, mine)];
    else if (you) shots = [person ? over(mine, person, floor, { who: you, other: person.who, talks: false, mood: 'worry', side: -0.42 }) : alone(you, mine, set.face ?? Math.PI, floor, { clip: told % 4 > 1 ? 'search' : 'rest', side: told % 2 ? 0.5 : -0.5 })];
    else shots = [insert(thing || { ...mine, y: floor }, { x: mine.x, z: mine.z + 0.01 })];
    if (!who || !AWAY[who]) told += who ? 0 : 1;
    takes.push({ who, words, shots, far: (Boolean(AWAY[who]) && person?.name !== who) || Boolean(cut?.radio) });
  }
  return takes;
}
export const actors = (takes) => [...new Set(takes.flatMap((t) => (t.shots || []).flatMap((s) => (s.cast || []).map(([who]) => who))))];
