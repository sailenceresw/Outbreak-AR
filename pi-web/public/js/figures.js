// People and the dead, built in code: rings of points pulled into limbs, heads and torn clothes.
// Nothing is downloaded, and every body comes out a little different.
import * as THREE from 'three';
import { dice } from './rules.js';

const colour = (hex) => new THREE.Color(hex);
const mix = (a, b, t) => a.clone().lerp(b, Math.max(0, Math.min(1, t)));
const bump = (x, y, cx, cy, sx, sy) => Math.exp(-(((x - cx) / sx) ** 2 + ((y - cy) / sy) ** 2));

// a tube through rings [{ y, x, z, rx, rz, c }]; shape(a, t, p) can push each point about
function loft(rings, sides, shape) {
  const position = [], colours = [], uv = [], index = [];
  rings.forEach((ring, i) => {
    for (let s = 0; s <= sides; s++) {
      const a = (s / sides) * Math.PI * 2;
      const p = { x: (ring.x || 0) + Math.sin(a) * ring.rx, y: ring.y, z: (ring.z || 0) + Math.cos(a) * ring.rz, c: ring.c.clone() };
      if (shape) shape(a > Math.PI ? a - Math.PI * 2 : a, i / (rings.length - 1), p);
      position.push(p.x, p.y, p.z);
      colours.push(p.c.r, p.c.g, p.c.b);
      uv.push(s / sides * 2, ring.y * 2);
      if (i && s) {
        const at = i * (sides + 1) + s, below = at - sides - 1;
        index.push(below - 1, below, at, below - 1, at, at - 1);
      }
    }
  });
  const geometry = new THREE.BufferGeometry();
  geometry.setAttribute('position', new THREE.Float32BufferAttribute(position, 3));
  geometry.setAttribute('color', new THREE.Float32BufferAttribute(colours, 3));
  geometry.setAttribute('uv', new THREE.Float32BufferAttribute(uv, 2));
  geometry.setIndex(index);
  geometry.computeVertexNormals();
  // the seam's two edges share a normal, or it shows as a line
  const normal = geometry.attributes.normal;
  for (let i = 0; i < rings.length; i++) {
    const a = i * (sides + 1), b = a + sides;
    const v = new THREE.Vector3(normal.getX(a) + normal.getX(b), normal.getY(a) + normal.getY(b), normal.getZ(a) + normal.getZ(b)).normalize();
    normal.setXYZ(a, v.x, v.y, v.z);
    normal.setXYZ(b, v.x, v.y, v.z);
  }
  return geometry;
}

function merge(parts) {
  const out = { position: [], normal: [], color: [], uv: [] }, index = [];
  let base = 0;
  for (const part of parts) {
    for (const name in out) out[name].push(...part.attributes[name].array);
    index.push(...[...part.index.array].map((i) => i + base));
    base += part.attributes.position.count;
    part.dispose();
  }
  const geometry = new THREE.BufferGeometry();
  for (const name in out) geometry.setAttribute(name, new THREE.Float32BufferAttribute(out[name], name === 'uv' ? 2 : 3));
  geometry.setIndex(index);
  return geometry;
}

// stains, weave and pores for every surface at once
let grime;
function grimeTexture() {
  if (grime) return grime;
  const size = 256, canvas = document.createElement('canvas');
  canvas.width = canvas.height = size;
  const ink = canvas.getContext('2d'), roll = dice(77);
  ink.fillStyle = '#c9c9c9';
  ink.fillRect(0, 0, size, size);
  const dab = (x, y, r, tone, alpha) => {
    for (const dx of [-size, 0, size]) for (const dy of [-size, 0, size]) {
      const g = ink.createRadialGradient(x + dx, y + dy, 0, x + dx, y + dy, r);
      g.addColorStop(0, `rgba(${tone},${alpha})`);
      g.addColorStop(1, `rgba(${tone},0)`);
      ink.fillStyle = g;
      ink.fillRect(x + dx - r, y + dy - r, r * 2, r * 2);
    }
  };
  for (let i = 0; i < 90; i++) dab(roll() * size, roll() * size, roll.between(8, 44), roll() < 0.6 ? '30,18,14' : '255,250,240', roll.between(0.12, 0.42));
  for (let i = 0; i < 1500; i++) dab(roll() * size, roll() * size, roll.between(0.8, 3), roll() < 0.6 ? '12,8,6' : '255,255,255', roll.between(0.1, 0.45));
  grime = new THREE.CanvasTexture(canvas);
  grime.wrapS = grime.wrapT = THREE.RepeatWrapping;
  return grime;
}

export function bodyMaterial() {
  return new THREE.MeshStandardMaterial({ vertexColors: true, map: grimeTexture(), bumpMap: grimeTexture(), bumpScale: 1.7, roughness: 0.8, color: '#b9b2a8', side: THREE.DoubleSide });
}

const ease = (from, to, v) => { const k = Math.max(0, Math.min(1, (v - from) / (to - from))); return k * k * (3 - 2 * k); };

function buildHead(roll, skin, blood, hair, dead) {
  const rings = [], deep = colour('#080302'), teeth = colour('#9c8a62'), flesh = colour('#4d100b');
  const jaw = dead ? roll.between(0.55, 1) : 0, thin = dead ? 1 : 0.3, long = roll() < 0.45;
  const wound = [roll.between(-1.2, 1.2), roll.between(0.4, 0.75)];
  for (let i = 0; i <= 40; i++) {
    const t = i / 40, a = t * Math.PI, r = Math.sin(a) ** 0.66;
    // narrow chin, wide temples, the back of the skull further out than the face
    const chin = t < 0.45 ? 0.66 + ease(0, 0.45, t) * 0.34 : 1;
    rings.push({ y: -0.012 - Math.cos(a) * (t < 0.5 ? 0.132 + jaw * 0.012 : 0.122), rx: 0.083 * r * chin + 0.0008, rz: 0.1 * r * (0.82 + chin * 0.18) + 0.0008, z: t < 0.45 ? 0.012 * (1 - t) : -0.004, c: skin });
  }
  return loft(rings, 44, (a, t, p) => {
    const side = Math.abs(a), rough = roll();
    const socket = bump(side, t, 0.4, 0.565, 0.2, 0.052), brow = bump(side, t, 0.36, 0.645, 0.34, 0.026);
    const nose = bump(a, t, 0, 0.455, 0.13, 0.05) + bump(a, t, 0, 0.53, 0.1, 0.06) * 0.55;
    const nostril = bump(side, t, 0.11, 0.42, 0.06, 0.018);
    const cheek = bump(side, t, 0.7, 0.485, 0.24, 0.04), hollow = bump(side, t, 0.74, 0.35, 0.24, 0.075);
    const gape = 0.012 + jaw * 0.055, mouth = side < 1 ? Math.exp(-(((a / 0.36) ** 2 + ((t - 0.285) / gape) ** 2) ** 2)) : 0;
    const lip = bump(a, t, 0, 0.285, 0.44, gape * 1.7) - mouth;
    let out = nose * (dead ? 0.02 : 0.024) + brow * (0.006 + thin * 0.009) + cheek * (0.006 + thin * 0.007) - socket * (0.012 + thin * 0.017) - hollow * 0.022 * thin - mouth * (dead ? 0.04 : 0.002) + Math.max(0, lip) * 0.005;
    out += (rough - 0.5) * 0.0024 * thin;
    if (side < 1.6) {
      p.c = mix(p.c, deep, socket * (dead ? 1.5 : 0.45) + hollow * 0.6 * thin + nostril * 0.8);
      p.c = mix(p.c, flesh, dead ? bump(side, t, 0.4, 0.565, 0.3, 0.085) * 0.5 : 0);
      if (dead) {
        p.c = mix(p.c, deep, mouth * 1.8);
        // two rows of teeth on the edges of the mouth
        const edge = Math.min(Math.abs(t - 0.285 - gape * 0.82), Math.abs(t - 0.285 + gape * 0.82));
        if (side < 0.31 && edge < 0.014) {
          p.c = Math.floor((a + 9) * 15) % 2 ? teeth.clone() : mix(teeth, deep, 0.75);
          out = -0.006;
        }
        p.c = mix(p.c, flesh, bump(a, t, 0, 0.17, 0.5, 0.1) * 0.9 * (0.4 + rough * 0.6));
      } else {
        p.c = mix(p.c, colour('#7a352d'), bump(a, t, 0, 0.29, 0.24, 0.017) * 1.1);
        p.c = mix(p.c, colour('#1c0d0a'), bump(a, t, 0, 0.29, 0.24, 0.0045));
        p.c = mix(p.c, hair || colour('#2a1a12'), bump(side, t, 0.42, 0.652, 0.21, 0.013) * 1.2);
        p.c = mix(p.c, colour('#9b4a3c'), cheek * 0.35 + nose * 0.2);
      }
    }
    if (dead) {
      p.c = mix(p.c, flesh, bump(a, t, wound[0], wound[1], 0.32, 0.07) * (0.6 + rough * 0.9));
      p.c = mix(p.c, colour('#39433a'), Math.max(0, Math.sin(a * 5 + t * 23) * Math.sin(t * 31 - a * 3)) * 0.4);
    }
    if (hair) {
      // the hairline: high in front, down to the neck behind
      const line = 0.735 - ease(0.75, 1.5, side) * 0.2 - ease(1.5, 2.2, side) * (long ? 0.5 : 0.27) + Math.sin(a * 13 + rough) * 0.012;
      const grown = ease(line - 0.012, line + 0.035, t) * (dead && Math.sin(a * 3 + wound[1] * 40) > 0.72 ? 0.3 : 1);
      out += grown * (0.008 + (Math.sin(a * 31) * 0.5 + 0.5) * 0.005 + rough * 0.005) * (long ? 1.5 : 1);
      p.c = mix(p.c, hair.clone().multiplyScalar(0.55 + (Math.sin(a * 31) * 0.5 + 0.5) * 0.7 + rough * 0.25), grown * 1.15);
    }
    p.x += Math.sin(a) * out;
    p.z += Math.cos(a) * out;
  });
}

const limb = (rings, roll, rough, paint) => loft(rings, 11, (a, t, p) => {
  const push = (roll() - 0.5) * rough;
  p.x += Math.sin(a) * push;
  p.z += Math.cos(a) * push;
  if (paint) paint(a, t, p);
});

const SHIRTS = ['#3c434d', '#54302a', '#4f4836', '#2d3f3a', '#5b5145', '#30354c', '#64604f'];
const TROUSERS = ['#23262c', '#2f2a24', '#30353c', '#3a3026'];
const HAIR = ['#17110d', '#2b1d14', '#4c4640', '#0e0d0f'];

// Builds one body. Joints are plain groups, so walking is only a few rotations a frame.
export function buildFigure({ look, kind = 'walker', dead = true, material }) {
  const roll = dice(look + 1);
  const skin = dead ? mix(colour(roll.pick(['#7b8069', '#857866', '#68736c', '#7d705c'])), colour('#4a3b35'), roll() * 0.45) : colour(roll.pick(['#a9745a', '#8d5c43', '#c08a6b', '#6f4532']));
  const blood = colour('#3f0a07'), shirt = colour(roll.pick(SHIRTS)), trousers = colour(roll.pick(TROUSERS));
  const hair = roll() < (dead ? 0.7 : 1) ? colour(roll.pick(HAIR)) : null;
  const wide = kind === 'brute' ? 1.5 : dead ? roll.between(0.86, 1) : roll.between(1, 1.1);
  const tears = dead ? roll.between(0.4, 1) : 0;
  const stainAt = roll.between(-0.8, 0.8), stainHigh = roll.between(0.45, 0.95);

  const mesh = (geometry) => {
    const m = new THREE.Mesh(geometry, material);
    m.castShadow = true;
    return m;
  };
  const joint = (parent, x, y, z) => {
    const g = new THREE.Group();
    g.position.set(x, y, z);
    parent.add(g);
    return g;
  };

  const root = new THREE.Group();
  const hips = joint(root, 0, 0.93, 0);
  const chest = joint(hips, 0, 0.04, 0);
  const neck = joint(chest, 0, 0.52, 0.01);
  const head = joint(neck, 0, 0.19, 0.025);

  // trunk: shirt with a torn hem, ribs showing through on the worst of them
  const w = wide;
  const trunk = [
    [-0.13, 0.165, 0.112], [-0.06, 0.158, 0.11], [0.04, 0.138, 0.1], [0.14, 0.142, 0.104], [0.24, 0.16, 0.116], [0.33, 0.178, 0.12],
    [0.41, 0.188, 0.11], [0.46, 0.176, 0.092], [0.5, 0.128, 0.076], [0.535, 0.07, 0.064], [0.6, 0.046, 0.05], [0.66, 0.045, 0.05],
  ].map(([y, rx, rz], i) => ({ y, rx: rx * w, rz: rz * (kind === 'brute' ? 1.5 : 1), z: i > 3 && i < 9 ? -0.008 : 0, c: i > 8 ? skin : shirt }));
  const hole = [roll.between(-0.7, 0.7), roll.between(0.3, 0.55)];
  chest.add(mesh(loft(trunk, 26, (a, t, p) => {
    const fold = Math.sin(a * 7 + t * 9) * 0.006 + Math.sin(a * 3 - t * 17) * 0.005 + (roll() - 0.5) * 0.006;
    p.x += Math.sin(a) * fold;
    p.z += Math.cos(a) * fold;
    if (t < 0.05) p.y -= roll() * 0.09 * (tears + 0.15);
    if (t > 0.72) {
      if (dead) p.c = mix(p.c, blood, bump(a, t, 0.2, 0.86, 0.9, 0.12) * 0.8);
      return;
    }
    p.c.multiplyScalar(0.8 + Math.sin(a * 7 + t * 9) * 0.2 + Math.sin(a * 3 - t * 17) * 0.15);
    // an open jacket or a collar for the living, so they read as people
    if (!dead && Math.abs(a) < 0.1 + t * 0.32) p.c = Math.abs(a) > 0.04 + t * 0.32 ? p.c.multiplyScalar(0.5) : colour('#77705f').multiplyScalar(0.9);
    if (tears > 0.6 && Math.hypot(a - hole[0], (t - hole[1]) * 3.2) < 0.42) {
      p.c = Math.sin(t * 90) > 0 ? mix(skin, blood, 0.35) : mix(blood, colour('#000'), 0.4);
      p.z -= 0.014;
    }
    if (dead) p.c = mix(p.c, blood, bump(a, t, stainAt, stainHigh, 0.55, 0.2) * 0.95 + bump(a, t, 0, 0.72, 0.5, 0.18) * 0.7);
  })));
  const skull = mesh(buildHead(roll, skin, blood, hair, dead));
  if (kind === 'brute') skull.scale.setScalar(1.12);
  head.add(skull);

  const eyes = new THREE.Group();
  const eyeMaterial = new (dead ? THREE.MeshBasicMaterial : THREE.MeshStandardMaterial)({ color: dead ? (kind === 'brute' ? '#ff5a30' : '#ffd9a0') : '#cfc6b6' });
  for (const side of [-1, 1]) {
    const eye = new THREE.Mesh(EYE, eyeMaterial);
    eye.position.set(side * 0.034, 0.007, dead ? 0.069 : 0.0755);
    eye.scale.set(dead ? 0.0082 : 0.0118, dead ? 0.0082 : 0.0068, 0.0082);
    eyes.add(eye);
    if (!dead) {
      const pupil = new THREE.Mesh(EYE, PUPIL);
      pupil.position.set(side * 0.0335, 0.007, 0.0803);
      pupil.scale.set(0.0052, 0.0056, 0.004);
      eyes.add(pupil);
    }
  }
  head.add(eyes);

  // arms: sleeve to a ragged elbow, then bare skin and a hand with fingers
  const arms = [-1, 1].map((side) => {
    const sleeve = dead && roll() < 0.6 ? roll.between(0.35, 0.9) : 1;
    const upper = joint(chest, side * 0.163 * w, 0.44, -0.005);
    const thick = kind === 'brute' ? 1.65 : 1;
    const cloth = (t) => (t <= sleeve ? shirt : skin);
    upper.add(mesh(limb([[0.052, 0.012], [0.04, 0.038], [0.01, 0.052], [-0.06, 0.05], [-0.15, 0.043], [-0.22, 0.039], [-0.29, 0.036]].map(([y, r], i) => ({ y, rx: r * thick, rz: r * thick * 1.05, c: cloth(i / 6) })), roll, 0.008)));
    const lower = joint(upper, 0, -0.28, 0);
    const fore = limb([[0.02, 0.038], [-0.05, 0.041], [-0.14, 0.034], [-0.22, 0.025], [-0.25, 0.024]].map(([y, r]) => ({ y, rx: r * thick, rz: r * thick * 0.9, c: dead ? skin : shirt })), roll, 0.006,
      (a, t, p) => { if (dead) p.c = mix(p.c, blood, t * 0.85 * (0.5 + roll() * 0.5)); });
    const fist = [];
    const raw = dead ? mix(skin, blood, 0.6) : skin;
    fist.push(limb([[-0.245, 0.024, 0.02], [-0.28, 0.038, 0.017], [-0.325, 0.039, 0.016], [-0.34, 0.03, 0.013]].map(([y, rx, rz]) => ({ y, rx: rx * thick, rz: rz * thick, c: raw })), roll, 0.003));
    for (let f = 0; f < 4; f++) {
      const x = (f - 1.5) * 0.019 * thick, curl = dead ? roll.between(0.01, 0.06) : 0.02;
      fist.push(limb([0, 1, 2, 3].map((i) => ({ y: -0.33 - i * 0.026, x: x * (1 + i * 0.12), z: curl * (i / 3) ** 2, rx: (0.0095 - i * 0.0018) * thick, rz: (0.0095 - i * 0.0018) * thick, c: raw })), roll, 0.001));
    }
    fist.push(limb([0, 1, 2].map((i) => ({ y: -0.275 - i * 0.027, x: -side * (0.036 + i * 0.012) * thick, z: 0.01, rx: 0.011 * thick - i * 0.002, rz: 0.011 * thick - i * 0.002, c: raw })), roll, 0.001));
    lower.add(mesh(merge([fore, ...fist])));
    return { upper, lower, side };
  });

  const legs = [-1, 1].map((side) => {
    const upper = joint(hips, side * 0.088 * w, -0.03, 0);
    const thick = kind === 'brute' ? 1.45 : 1;
    upper.add(mesh(limb([[0.07, 0.085], [-0.05, 0.092], [-0.2, 0.077], [-0.34, 0.061], [-0.45, 0.056]].map(([y, r]) => ({ y, rx: r * thick, rz: r * thick, c: trousers })), roll, 0.01)));
    const lower = joint(upper, 0, -0.43, 0);
    const bare = dead && roll() < 0.35;
    const shin = limb([[0.03, 0.057], [-0.08, 0.06], [-0.2, 0.052], [-0.34, 0.046], [-0.4, 0.05]].map(([y, r], i) => ({ y, rx: r * thick, rz: r * thick, c: bare && i > 2 ? skin : trousers })), roll, 0.012,
      (a, t, p) => { if (dead) p.c = mix(p.c, blood, roll() * 0.35); });
    const leather = colour(roll.pick(['#1b1613', '#2a1d15', '#26282b']));
    const shoe = loft([[-0.47, 0.044, 0.115], [-0.455, 0.05, 0.125], [-0.42, 0.046, 0.1], [-0.38, 0.04, 0.052]].map(([y, rx, rz], i) => ({ y, rx: rx * thick, rz: rz * thick, z: [0.05, 0.05, 0.035, 0][i], c: leather })), 12);
    lower.add(mesh(merge([shin, shoe])));
    return { upper, lower, side };
  });

  root.scale.setScalar(kind === 'brute' ? 1.24 : roll.between(0.95, 1.05));
  const gait = { beat: roll() * 9, lean: roll.between(-0.12, 0.12), reach: [roll.between(1.05, 1.75), roll.between(0.5, 1.7)], tilt: roll.between(-0.4, 0.4), drag: roll.between(0.4, 1) };
  return { root, hips, chest, neck, head, eyes, eyeMaterial, arms, legs, gait, kind, dead };
}
const EYE = new THREE.SphereGeometry(1, 10, 8);
const PUPIL = new THREE.MeshBasicMaterial({ color: '#0a0706' });

// walking, reaching, crawling: driven by how far the body has moved, so feet don't slide much
export function pose(figure, beat, { hit = 0, reach = 0 } = {}) {
  const { hips, chest, neck, head, arms, legs, gait, kind } = figure;
  const step = Math.sin(beat + gait.beat), counter = Math.sin(beat + gait.beat + Math.PI);
  if (kind === 'crawler') {
    hips.position.y = 0.2 + Math.abs(step) * 0.02;
    hips.rotation.set(1.38, step * 0.12, 0);
    chest.rotation.set(-0.24, step * 0.16, 0);
    neck.rotation.set(-0.62, 0, 0);
    head.rotation.set(-0.5, step * 0.1, gait.tilt);
    arms.forEach((arm, i) => {
      const pull = i ? step : counter;
      arm.upper.rotation.set(-2.5 - pull * 0.45, 0, arm.side * 0.35);
      arm.lower.rotation.set(-0.35 + pull * 0.35, 0, 0);
    });
    legs.forEach((leg, i) => {
      leg.upper.rotation.set(0.12 + (i ? step : counter) * 0.1, 0, leg.side * 0.18);
      leg.lower.rotation.set(0.15, 0, 0);
    });
    return;
  }
  const fast = kind === 'runner' ? 1.45 : kind === 'brute' ? 0.8 : 1;
  hips.position.y = 0.92 - Math.abs(step) * 0.03;
  hips.rotation.set(0, step * 0.1, step * 0.045 + gait.lean * 0.4);
  chest.rotation.set(0.24 * fast + hit * -0.75, step * -0.16 + hit * 0.4, gait.lean + step * 0.05);
  neck.rotation.set(0.12 - hit * 0.5, 0, gait.tilt * 0.5);
  head.rotation.set(-0.3 + Math.sin(beat * 0.63) * 0.08, Math.sin(beat * 0.31) * 0.14, gait.tilt * 0.55);
  arms.forEach((arm, i) => {
    const lift = gait.reach[i] * (0.75 + reach * 0.5) + (i ? step : counter) * 0.16;
    arm.upper.rotation.set(-lift, 0, arm.side * (0.03 - reach * 0.05));
    arm.lower.rotation.set(-0.3 + reach * 0.3 + Math.sin(beat * 1.7 + i) * 0.08, 0, 0);
  });
  legs.forEach((leg, i) => {
    const swing = (i ? step : counter) * 0.44 * fast * (i ? gait.drag : 1);
    leg.upper.rotation.set(-swing - 0.05, 0, 0);
    leg.lower.rotation.set(Math.max(0, i ? counter : step) * 0.5 * fast * (i ? gait.drag : 1) + 0.12, 0, 0);
  });
}

// somebody waiting at a door. The dead don't sway, and don't blink.
export function stand(figure, time) {
  const alive = figure.still ? 0 : 1;
  figure.hips.position.y = 0.93;
  figure.hips.rotation.set(0, 0, 0);
  figure.chest.rotation.set(0.05, Math.sin(time * 0.9) * 0.07 * alive, alive ? Math.sin(time * 0.7) * 0.02 : figure.gait.lean * 0.6);
  figure.neck.rotation.set(0.02, 0, alive ? 0 : figure.gait.tilt * 0.4);
  figure.head.rotation.set(alive * Math.sin(time * 2.1) * 0.03, alive * Math.sin(time * 1.3) * 0.22, alive ? 0 : figure.gait.tilt * 0.35);
  figure.chest.scale.setScalar(1 + alive * Math.sin(time * 3.2) * 0.012);
  figure.eyes.scale.y = alive && time % 2.7 < 0.12 ? 0.1 : 1;
  figure.arms.forEach((arm) => {
    arm.upper.rotation.set(0.04, 0, arm.side * 0.07);
    arm.lower.rotation.set(alive ? -0.35 : -0.05, 0, alive ? arm.side * -0.12 : 0);
  });
  figure.legs.forEach((leg) => { leg.upper.rotation.set(0, 0, 0); leg.lower.rotation.set(0, 0, 0); });
}

// falling over: backwards or forwards, knees first
export function fall(figure, t, way) {
  const k = Math.min(1, t * 1.7), drop = k * k;
  const { hips, legs, arms, chest, neck } = figure;
  if (figure.kind === 'crawler') {
    neck.rotation.x = -0.62 + drop * 0.9;
    hips.position.y = 0.2 - drop * 0.08;
    return;
  }
  hips.position.y = 0.92 - drop * 0.8;
  hips.position.z = -way * drop * 0.35;
  hips.rotation.x = -way * drop * 1.5;
  chest.rotation.x = -way * Math.sin(k * Math.PI) * 0.4;
  legs.forEach((leg, i) => { leg.upper.rotation.x = way * drop * 0.1 - Math.sin(k * Math.PI) * 0.7; leg.lower.rotation.x = Math.sin(k * Math.PI) * 1.3 + i * 0.2 * drop; });
  arms.forEach((arm) => { arm.upper.rotation.x *= 0.94; arm.upper.rotation.z = arm.side * drop * 1.1; });
}
