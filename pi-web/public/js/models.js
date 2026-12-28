// The game's real people: loads the packed bodies and plays motion-captured clips on them.
// Every body has the same bones, resting square to the world, so one clip fits all of them.
import * as THREE from 'three';
import { inflate } from './inflate.js';
import { SIZES } from './sizes.js';
import { weathered } from './surface.js';

const PATH = window.outbreakModels || '/models/';
const fetched = new Map();
// one try each; a failed one is forgotten, so the next asker tries again
const once = (key, make) => {
  if (!fetched.has(key)) {
    const making = make();
    fetched.set(key, making);
    making.catch(() => fetched.delete(key));
  }
  return fetched.get(key);
};

// what has arrived so far, file by file, for the loading bars
const got = {};
const watchers = new Set();
function arrived(name, size) {
  got[name] = size;
  for (const tell of watchers) tell();
}
// Calls back with how much of these files is here, from 0 to 1, until the returned function is called.
export function watch(names, tell) {
  const files = names.filter((name) => SIZES[name]), all = files.reduce((sum, name) => sum + SIZES[name], 0);
  const say = () => tell(files.reduce((sum, name) => sum + Math.min(got[name] || 0, SIZES[name]), 0) / all);
  watchers.add(say);
  say();
  return () => watchers.delete(say);
}

const STALLED = 15000;
async function download(name) {
  const stop = new AbortController();
  let timer;
  // a phone that loses signal can wait for ever, so give up on silence and ask again
  const alive = () => { clearTimeout(timer); timer = setTimeout(() => stop.abort(), STALLED); };
  alive();
  try {
    // the size in the address lets a phone keep the file for good and still notice a new one
    const answer = await fetch(`${PATH}${name}${window.outbreakModels ? '' : `?v=${SIZES[name] || 0}`}`, { signal: stop.signal });
    if (!answer.ok) throw new Error(`${name}: ${answer.status}`);
    const reader = answer.body?.getReader(), parts = [];
    if (!reader) return new Uint8Array(await answer.arrayBuffer());
    let size = 0;
    for (let part = await reader.read(); !part.done; part = await reader.read()) {
      alive();
      parts.push(part.value);
      size += part.value.length;
      arrived(name, size);
    }
    const whole = new Uint8Array(size);
    let at = 0;
    for (const part of parts) { whole.set(part, at); at += part.length; }
    return whole;
  } finally {
    clearTimeout(timer);
  }
}
async function bytes(name) {
  for (let attempt = 0; ; attempt++) {
    try {
      const data = inflate(await download(name));
      arrived(name, SIZES[name]);
      return data.buffer;
    } catch (error) {
      if (attempt > 2) throw error;
      await new Promise((resolve) => setTimeout(resolve, 700 * (attempt + 1)));
    }
  }
}

export const picture = (name, { data = false, repeat = false } = {}) => once(`${name}.webp`, async () => {
  const image = await createImageBitmap(new Blob([await bytes(`${name}.webp`)], { type: 'image/webp' }), { imageOrientation: 'flipY', premultiplyAlpha: 'none', colorSpaceConversion: 'none' });
  const texture = new THREE.Texture(image);
  texture.flipY = false;
  if (!data) texture.colorSpace = THREE.SRGBColorSpace;
  if (repeat) texture.wrapS = texture.wrapT = THREE.RepeatWrapping;
  texture.anisotropy = 8;
  texture.needsUpdate = true;
  return texture;
});

// a file is a length, a small JSON heading, then plain arrays
function open(buffer) {
  const length = new DataView(buffer).getUint32(0, true);
  const heading = JSON.parse(new TextDecoder().decode(new Uint8Array(buffer, 4, length)));
  let at = 4 + length;
  return { heading, seek(to) { at = 4 + length + to; }, take(Type, count) { const a = new Type(buffer, at, count); at += Math.ceil(a.byteLength / 4) * 4; return a; } };
}

export const mesh = (name) => once(`${name}.bin`, async () => {
  const { heading: h, take } = open(await bytes(`${name}.bin`));
  const geometry = new THREE.BufferGeometry();
  const packed = take(Uint16Array, h.verts * 3), position = new Float32Array(h.verts * 3);
  for (let i = 0; i < position.length; i++) position[i] = h.low[i % 3] + (packed[i] / 65535) * h.size[i % 3];
  geometry.setAttribute('position', new THREE.BufferAttribute(position, 3));
  geometry.setAttribute('normal', new THREE.BufferAttribute(take(Int8Array, h.verts * 3), 3, true));
  geometry.setAttribute('uv', new THREE.BufferAttribute(take(Uint16Array, h.verts * 2), 2, true));
  if (h.rest) {
    geometry.setAttribute('skinIndex', new THREE.BufferAttribute(take(Uint8Array, h.verts * 4), 4));
    geometry.setAttribute('skinWeight', new THREE.BufferAttribute(take(Uint8Array, h.verts * 4), 4, true));
  }
  geometry.setIndex(new THREE.BufferAttribute(take(Uint16Array, h.tris * 3), 1));
  geometry.computeBoundingSphere();
  return { geometry, heading: h };
});

// a head's own shapes: which of its points move, and how far, for each
const faceShapes = (name) => once(`${name}-face.bin`, async () => {
  const { heading: h, take } = open(await bytes(`${name}-face.bin`)), { geometry } = await mesh(name);
  const points = take(Uint16Array, h.points), moves = take(Int8Array, h.shapes.length * h.points * 3), all = geometry.attributes.position.count;
  // its own copy of the body, sharing every array: the many who never speak should not carry these about
  const speaking = new THREE.BufferGeometry();
  for (const [key, value] of Object.entries(geometry.attributes)) speaking.setAttribute(key, value);
  speaking.setIndex(geometry.index);
  speaking.boundingSphere = geometry.boundingSphere;
  speaking.morphTargetsRelative = true;
  speaking.morphAttributes.position = h.shapes.map((_, s) => {
    const to = new Float32Array(all * 3), by = h.scale[s] / 127;
    for (let i = 0; i < h.points; i++) for (let k = 0; k < 3; k++) to[points[i] * 3 + k] = moves[(s * h.points + i) * 3 + k] * by;
    return new THREE.BufferAttribute(to, 3);
  });
  return { geometry: speaking, shapes: h.shapes };
});

export const place = (name) => once(`place:${name}`, async () => {
  const { heading, seek, take } = open(await bytes(`${name}.bin`));
  return heading.map(({ m, v, t, at, big }) => {
    seek(at);
    const geometry = new THREE.BufferGeometry();
    geometry.setAttribute('position', new THREE.BufferAttribute(take(Float32Array, v * 3), 3));
    geometry.setAttribute('uv', new THREE.BufferAttribute(take(Float32Array, v * 2), 2));
    geometry.setAttribute('normal', new THREE.BufferAttribute(take(Int8Array, v * 3), 3, true));
    geometry.setAttribute('color', new THREE.BufferAttribute(take(Uint8Array, v * 3), 3, true));
    geometry.setIndex(new THREE.BufferAttribute(take(big ? Uint32Array : Uint16Array, t * 3), 1));
    return { name: m, geometry };
  });
});

let motion = null;
const loadMotion = () => once('motion', async () => {
  const [head, data] = await Promise.all([bytes('motion.json'), bytes('motion.bin')]);
  motion = { ...JSON.parse(new TextDecoder().decode(head)), data: new Int16Array(data) };
});

// who plays whom; tall is in metres
const CAST = {
  girl: { tall: 1.72 }, soldier: { tall: 1.84 }, neighbour: { tall: 1.7, plain: true }, shopkeeper: { tall: 1.68, plain: true }, jogger: { tall: 1.8, plain: true }, student: { tall: 1.76, plain: true }, dinesh: { tall: 1.95, shade: '#a39a8c' },
  mira: { tall: 1.66, woman: true }, suraj: { tall: 1.78 }, asha: { tall: 1.69, woman: true },
  // the players themselves. Nobody downloads one until somebody wears it
  gardener: { tall: 1.8, later: true, hair: true }, lumber: { tall: 1.82, later: true }, builder: { tall: 1.81, later: true, shade: '#b9b9b9' }, medic: { tall: 1.72, woman: true, later: true, hair: true }, riot: { tall: 1.8, later: true }, fire: { tall: 1.86, later: true },
  seven: { tall: 1.8, later: true, hair: true },
  // the neighbours, before
  town1: { body: 'neighbour', skin: 'neighbour-alive', tall: 1.7, plain: true, woman: true }, town2: { body: 'shopkeeper', skin: 'shopkeeper-alive', tall: 1.68, plain: true, woman: true }, town4: { body: 'student', skin: 'student-alive', tall: 1.76, plain: true },
  // Dinesh, before the fever
  karki: { body: 'dinesh', skin: 'dinesh-alive', tall: 1.86 },
};
for (const who of ['gardener', 'lumber', 'builder', 'medic', 'riot', 'fire']) CAST[`${who}-dead`] = { ...CAST[who], body: who, skin: `${who}-dead` };
// which body a survivor is, breathing or not
export const bodyOf = (who, turned = false) => (CAST[who]?.later ? `${who}${turned ? '-dead' : ''}` : turned ? 'jogger' : 'seven');
export const isLoaded = (who) => Boolean(ready[who]);
export const LOOKS = {
  walker: ['girl', 'neighbour', 'shopkeeper', 'student', 'girl', 'jogger'],
  runner: ['jogger', 'girl', 'student'],
  crawler: ['shopkeeper', 'neighbour', 'girl'],
  screamer: ['girl'],
  brute: ['soldier'],
  boss: ['dinesh'],
};
export const PEOPLE = ['mira', 'suraj', 'asha', 'town1', 'town2', 'town4'];
export const personFor = (name, look) => ({ Mira: 'mira', Suraj: 'suraj', Asha: 'asha', Kamala: 'town1', Anita: 'town2', Rekha: 'town2', Bishnu: 'suraj', Dipesh: 'town4', 'Karki Sir': 'suraj', 'Old Tamang': 'town4' }[name] || PEOPLE[look % PEOPLE.length]);

const ready = {};
const load = (who) => once(`who:${who}`, async () => {
  const c = CAST[who], body = c.body || who;
  const [{ geometry, heading }, map, normalMap] = await Promise.all([mesh(body), picture(c.skin || who), c.plain ? null : picture(`${body}-n`, { data: true })]);
  const material = weathered(new THREE.MeshStandardMaterial({ map, normalMap, roughness: c.later && !c.skin ? 0.86 : 0.7, metalness: 0, alphaTest: 0.42, ...(c.plain && { bumpMap: map, bumpScale: 1.6 }), color: c.shade || '#ffffff', side: THREE.DoubleSide }), !c.later || c.skin ? 'skin' : c.hair ? 'haired' : 'living');
  const top = heading.low[1] + heading.size[1];
  ready[who] = { ...c, name: who, lifts: {}, geometry, heading, material, scale: c.tall / top, aligned: {} };
});
// Gives these people faces that move. Best tried before a scene; without it they still act, with their jaws
const HEADS = ['mira', 'suraj', 'asha', 'neighbour', 'shopkeeper', 'student', 'dinesh', 'seven', 'gardener', 'medic', 'builder', 'lumber', 'fire', 'riot'];
export const loadFaces = (names) => Promise.all(names.filter((who) => HEADS.includes(CAST[who]?.body || who) && !CAST[who]?.skin?.endsWith('-dead')).map(async (who) => {
  await load(who);
  ready[who].speaking = await faceShapes(CAST[who].body || who);
}));
export const loadCast = (names) => Promise.all([loadMotion(), ...names.map(load)]);
// the bought and earned guns wait until somebody carries one
const waits = new RegExp(`^(arm-|(${['seven', 'gardener', 'medic', 'builder', 'lumber', 'fire', 'riot'].join('|')})-face|dog\\.|hands-(?!n\\.)|(${Object.keys(CAST).filter((who) => CAST[who].later && !CAST[who].body).join('|')})[-.])`);
export const allFiles = Object.keys(SIZES).filter((name) => !waits.test(name));
export const everybody = Object.keys(CAST).filter((who) => !CAST[who].later);

const q1 = new THREE.Quaternion(), q2 = new THREE.Quaternion(), q3 = new THREE.Quaternion(), v1 = new THREE.Vector3(), v2 = new THREE.Vector3();
const X = new THREE.Vector3(1, 0, 0);
const NEXT = { armL: 'foreL', foreL: 'handL', armR: 'foreR', foreR: 'handR', thighL: 'shinL', shinL: 'footL', thighR: 'shinR', shinR: 'footR' };

// this body rests with its arms at one angle and the actor rested at another: the turn between the two
function align(model, clip) {
  return (model.aligned[clip] ||= model.heading.names.map((name) => {
    const to = NEXT[name] || (/^(hand|grip|shoulder)/.test(name) ? null : undefined);
    const parent = /^(hand|grip)/.test(name) ? `fore${name.at(-1)}` : name, next = to || NEXT[parent];
    const aim = motion.clips[clip].rest[parent];
    if (!next || !aim) return null;
    const { rest, names } = model.heading;
    v1.fromArray(rest[names.indexOf(next)]).sub(v2.fromArray(rest[names.indexOf(parent)])).normalize();
    return new THREE.Quaternion().setFromUnitVectors(v1, v2.fromArray(aim).normalize());
  }));
}

// A clip was recorded by somebody with other legs, so in places the soles would go through the ground. How far, for every
// moment of a clip, is measured once for each body, and then the body is lifted by just that much
const STEPS = 32;
function soles(model) {
  if (model.soles) return model.soles;
  const { rest, names } = model.heading, { position, skinIndex, skinWeight } = model.geometry.attributes, found = [];
  const low = Math.min(...['footL', 'footR'].map((n) => rest[names.indexOf(n)][1])) * 0.62;
  for (let i = 0; i < position.count; i++) if (position.getY(i) < low) {
    let best = 0;
    for (let k = 1; k < 4; k++) if (skinWeight.getComponent(i, k) > skinWeight.getComponent(i, best)) best = k;
    const bone = skinIndex.getComponent(i, best);
    found.push([bone, new THREE.Vector3().fromBufferAttribute(position, i).sub(v1.fromArray(rest[bone]))]);
  }
  // some sixty points are enough to find the lowest
  return (model.soles = found.filter((_, i) => i % Math.ceil(found.length / 60) === 0));
}
function lifts(model, name) {
  if (model.lifts[name] || model.measuring) return;
  model.measuring = true;
  const list = new Float32Array(STEPS + 1), body = new Body(model.name), points = soles(model), at = new THREE.Vector3();
  const { frames } = motion.clips[name], long = (frames - 1) / motion.rate;
  body.root.scale.setScalar(1);
  body.play(name);
  for (let i = 0; i <= STEPS; i++) {
    body.time = (i / STEPS) * long * 0.9999;
    body.tick(0);
    body.root.updateMatrixWorld(true);
    let low = 0;
    for (const [bone, p] of points) low = Math.min(low, body.bones[bone].localToWorld(at.copy(p)).y);
    // somebody lying down has their feet anywhere
    list[i] = Math.min(0.09, -low);
  }
  body.drop();
  model.measuring = false;
  model.lifts[name] = list;
}

export class Body {
  constructor(who) {
    const model = ready[who];
    if (!model) throw new Error(`${who} is not loaded`);
    this.who = who;
    this.model = model;
    this.root = new THREE.Group();
    this.root.scale.setScalar(model.scale);
    const { rest, parents, names, eyes } = model.heading;
    this.bones = rest.map((p, i) => {
      const bone = new THREE.Bone();
      bone.position.fromArray(p);
      if (parents[i] >= 0) bone.position.sub(v1.fromArray(rest[parents[i]]));
      return bone;
    });
    this.bones.forEach((bone, i) => { if (parents[i] >= 0) this.bones[parents[i]].add(bone); });
    this.at = Object.fromEntries(names.map((n, i) => [n, this.bones[i]]));
    this.names = names;
    const inverse = rest.map((p) => new THREE.Matrix4().makeTranslation(-p[0], -p[1], -p[2]));
    this.skin = new THREE.SkinnedMesh(model.geometry, model.material);
    this.skin.add(this.bones[0]);
    this.skin.bind(new THREE.Skeleton(this.bones, inverse), new THREE.Matrix4());
    this.skin.castShadow = true;
    this.skin.frustumCulled = false;
    this.root.add(this.skin);
    this.head = this.at.head;
    this.hips = this.at.hips;
    this.eyes = eyes.map((e) => new THREE.Vector3().fromArray(e).sub(v1.fromArray(rest[names.indexOf('head')])));
    this.face = this.eyes[0].clone().add(this.eyes[1]).multiplyScalar(0.5);
    this.world = names.map(() => new THREE.Quaternion());
    this.turns = names.map(() => new THREE.Quaternion());
    this.old = names.map(() => new THREE.Quaternion());
    this.hipAt = new THREE.Vector3();
    this.oldHip = new THREE.Vector3();
    this.blend = 1;
    this.jaw = 0;
    this.lift = 0;
    this.extra = {};
    // bones told exactly which way to point, whatever the clip says
    this.hold = null;
    this.curls = {};
    this.real = names.map(() => new THREE.Quaternion());
  }
  // a face that can speak, if this one has arrived. Returns whether it has
  wake() {
    const { speaking } = this.model;
    if (!speaking || this.skin.geometry === speaking.geometry) return Boolean(speaking);
    this.skin.geometry = speaking.geometry;
    this.skin.updateMorphTargets();
    return true;
  }
  // how much of each shape, from 0 to 1; the ones left out rest
  shapes(much) {
    const { speaking } = this.model, set = this.skin.morphTargetInfluences;
    if (!speaking || !set) return;
    for (let i = 0; i < speaking.shapes.length; i++) set[i] = much[speaking.shapes[i]] || 0;
  }
  get woman() { return Boolean(this.model.woman); }

  play(clip, { rate = 1, from = 0, fade = 0.2 } = {}) {
    if (this.clip === clip && motion.clips[clip].loop) return void (this.rate = rate);
    this.old.forEach((q, i) => q.copy(this.turns[i]));
    this.oldHip.copy(this.hipAt);
    this.blend = this.clip ? 0 : 1;
    this.fade = fade;
    this.clip = clip;
    lifts(this.model, clip);
    this.rate = rate;
    this.time = from;
  }
  get length() { return (motion.clips[this.clip].frames - 1) / motion.rate; }
  get over() { return !motion.clips[this.clip].loop && this.time >= this.length; }

  tick(step) {
    const clip = motion.clips[this.clip], { data, rate } = motion, count = motion.bones.length, all = this.names.length, wide = count * 4 + 3;
    this.time += step * this.rate;
    let f = this.time * rate;
    const last = clip.frames - 1;
    f = clip.loop ? ((f % last) + last) % last : Math.min(f, last - 0.001);
    const a = clip.at + Math.floor(f) * wide, b = a + wide, k = f % 1, turned = align(this.model, this.clip);
    if (this.blend < 1) this.blend = Math.min(1, this.blend + step / this.fade);
    const mix = this.blend * this.blend * (3 - 2 * this.blend), { parents } = this.model.heading;
    const hip = this.model.heading.rest[0][1];
    for (let i = 0; i < 3; i++) v1.setComponent(i, ((data[a + count * 4 + i] * (1 - k) + data[b + count * 4 + i] * k) / 8192) * hip);
    this.hipAt.copy(v1);
    if (mix < 1) this.hipAt.lerpVectors(this.oldHip, v1, mix);
    const curve = this.model.lifts[this.clip];
    if (curve) {
      const s = ((clip.loop ? f : Math.min(f, last)) / last) * STEPS, i = Math.min(STEPS - 1, Math.floor(s));
      this.lift += (curve[i] + (curve[i + 1] - curve[i]) * (s - i) - this.lift) * (step ? Math.min(1, step * 22) : 1);
    }
    this.hips.position.copy(this.hipAt);
    this.hips.position.y += this.lift;
    for (let i = 0; i < count; i++) {
      const q = this.turns[i];
      q1.fromArray(data, a + i * 4);
      q2.fromArray(data, b + i * 4);
      q.set(q1.x * (1 - k) + q2.x * k, q1.y * (1 - k) + q2.y * k, q1.z * (1 - k) + q2.z * k, q1.w * (1 - k) + q2.w * k).normalize();
      if (turned[i]) q.multiply(turned[i]);
      if (mix < 1) q.slerpQuaternions(this.old[i], q3.copy(q), mix);
    }
    // fingers have no recording of their own: they go with the hand's own bend, and close as told
    for (let i = count; i < all; i++) this.turns[i].copy(this.turns[this.names.indexOf(`grip${this.names[i][0]}`)]);
    for (let i = 0; i < all; i++) {
      const name = this.names[i], w = this.world[i].copy(this.turns[i]), e = this.extra[name];
      if (e) w.premultiply(q1.setFromEuler(e));
      if (name === 'jaw' && this.jaw) w.multiply(q1.setFromAxisAngle(X, this.jaw));
      // measured from the parent's own clip pose, so an extra turn there carries its children along
      const p = parents[i];
      this.bones[i].quaternion.copy(w);
      if (p >= 0) this.bones[i].quaternion.premultiply(q2.copy(this.turns[p]).invert());
      const held = this.hold?.[name], curl = this.curls[name];
      // a hand that holds something is flat to begin with, and only then closes
      if (curl) {
        if (name[2] === '0') this.bones[i].quaternion.slerp(q3.identity(), this.hold?.[`hand${name[0]}`]?.weight || 0);
        this.bones[i].quaternion.multiply(curl);
      }
      if (!this.hold) continue;
      if (held && p >= 0) this.bones[i].quaternion.slerp(q2.copy(this.real[p]).invert().multiply(held.turn), held.weight);
      this.real[i].copy(this.bones[i].quaternion);
      if (p >= 0) this.real[i].premultiply(this.real[p]);
    }
  }
  // turns a bone exactly so, as seen from the body itself, whatever the clip says; weight 0 leaves it to the clip
  holds(name, turn, weight) {
    this.hold ||= {};
    const h = (this.hold[name] ||= { turn: new THREE.Quaternion(), weight: 0 });
    h.turn.copy(turn);
    h.weight = weight;
  }
  curl(name, axis, angle) { (this.curls[name] ||= new THREE.Quaternion()).setFromAxisAngle(axis, angle); }
  bend(name, x = 0, y = 0, z = 0) { (this.extra[name] ||= new THREE.Euler()).set(x, y, z); }

  glow(material) {
    for (const at of this.eyes) {
      const eye = new THREE.Mesh(EYE, material);
      eye.position.copy(at);
      eye.position.z += 0.013;
      this.head.add(eye);
    }
  }
  drop() { this.skin.skeleton.dispose(); }
}
const EYE = new THREE.SphereGeometry(0.0085, 8, 6);
