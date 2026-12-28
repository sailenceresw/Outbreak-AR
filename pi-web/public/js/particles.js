// Everything small that flies: sparks, blood, dust, smoke, splashes, breath. All of it is one draw call, and the graphics
// chip works out where each piece is from how it started: its arc, the moment it lands, and one bounce. Nothing is moved here.
import * as THREE from 'three';
import { FINISH, NOISE } from './surface.js';

const MOST = 1100, G = 9.8;
// how a piece looks and moves
export const DROP = 0, PUFF = 1, SPARK = 2, RING = 3, GRIT = 4;
const LAYOUT = { start: 4, going: 4, shape: 4, tint: 4, rest: 2 };

const VERTEX = `
  attribute vec4 start, going, shape, tint; attribute vec2 rest;
  uniform float now, tall, lampPower; uniform vec3 torchAt, torchTo, lampAt, burstAt; uniform vec2 torchPower; uniform float burstPower;
  varying vec4 colour; varying vec4 how; varying vec2 lean;
  void main(){
    float t = now - start.w, life = going.w, k = t / life, kind = shape.w;
    if (t < 0. || k >= 1.) { gl_Position = vec4(2., 2., 2., 1.); gl_PointSize = 0.; return; }
    vec3 p = start.xyz, v = going.xyz; float weight = shape.z, low = rest.x + .012;
    if (weight > 0.) {
      // the arc, and the exact moment it meets the ground
      float drop = max(0., p.y - low), land = (v.y + sqrt(v.y * v.y + 2. * weight * drop)) / weight;
      if (t < land) { p += v * t; p.y -= .5 * weight * t * t; v.y -= weight * t; }
      else {
        float up = (weight * land - v.y) * (kind == ${SPARK}. || kind == ${GRIT}. ? .36 : 0.), again = 2. * up / weight, s = min(t - land, again);
        p += vec3(v.x, 0., v.z) * land; p.y = low;
        v = vec3(v.x * .45, up, v.z * .45);
        p += v * s; p.y = max(low, p.y - .5 * weight * s * s);
        v = t - land < again ? v - vec3(0., weight * s, 0.) : vec3(0.);
      }
    } else {
      // smoke and breath: slowed by the air, then carried and turned by it
      float slowed = (1. - exp(-2.1 * t)) / 2.1;
      p += v * slowed + vec3(.13, .0, .05) * t * t * .5;
      p.xz += vec2(sin(t * 1.3 + rest.y * 40.), cos(t * 1.1 + rest.y * 31.)) * .05 * t;
    }
    vec4 seen = viewMatrix * vec4(p, 1.);
    float far = max(.05, -seen.z), size = shape.x + shape.y * (1. - (1. - k) * (1. - k));
    gl_Position = projectionMatrix * seen;
    // a streak lies along its path on the screen
    lean = vec2(0.);
    if (kind == ${SPARK}.) {
      vec4 then = projectionMatrix * viewMatrix * vec4(p - v * .022, 1.);
      vec2 way = (gl_Position.xy / gl_Position.w - then.xy / then.w) * vec2(projectionMatrix[1][1] / projectionMatrix[0][0], 1.) * tall * .5;
      float dots = size * tall / far, reach = clamp(length(way), dots, 90.);
      lean = length(way) > .5 ? normalize(way) : vec2(0., 1.);
      gl_PointSize = reach + dots;
      how = vec4(kind, k, dots / gl_PointSize, rest.y);
    } else {
      gl_PointSize = clamp(size * tall / far, 1.5, 480.);
      how = vec4(kind, k, 1., rest.y);
    }
    // light: the torch's beam, the nearest lamp, and whatever has just gone off
    vec3 light = vec3(.035, .042, .055);
    vec3 off = seen.xyz - torchAt; float away = length(off);
    light += vec3(1., .88, .7) * torchPower.x * smoothstep(torchPower.y, 1., dot(off / away, torchTo)) / (1. + away * away * .22);
    vec3 up = p - lampAt; light += vec3(1., .62, .3) * lampPower / (.6 + dot(up, up));
    vec3 near = p - burstAt; light += vec3(1., .55, .24) * burstPower / (.4 + dot(near, near));
    float fade = kind == ${PUFF}. ? smoothstep(0., .12, k) * (1. - k) * smoothstep(.12, .7, far) : 1. - smoothstep(.65, 1., k);
    colour = vec4(kind == ${SPARK}. ? tint.rgb * (1. - k * .8) : tint.rgb * min(light, vec3(2.2)), tint.a * fade);
  }`;
const FRAGMENT = `
  varying vec4 colour; varying vec4 how; varying vec2 lean; uniform float now; ${NOISE}
  void main(){
    float kind = floor(how.x + .5); // it crosses to here a hair off the whole number
    vec2 at = (gl_PointCoord - .5) * vec2(2., -2.); float d = length(at), a, add = 0.;
    if (kind == ${SPARK}.) {
      float along = dot(at, lean), side = abs(dot(at, vec2(-lean.y, lean.x)));
      a = smoothstep(how.z, how.z * .15, side) * smoothstep(1., .55, abs(along)) * (.35 + .65 * smoothstep(-1., .7, along)); add = 1.;
    } else if (kind == ${PUFF}.) {
      // eaten away by noise, so no two are the same round ball
      vec2 q = at * 1.5 + how.w * 37.;
      float n = sNoise(q + now * .12) * .6 + sNoise(q * 2.3 - now * .2) * .28 + sNoise(q * 4.9) * .12;
      a = smoothstep(.0, .75, (1. - d) * 1.5 - (1. - n) * (.8 + how.y * .8) + .16);
    } else if (kind == ${RING}.) {
      vec2 flat_ = at * vec2(1., 2.6); float r = length(flat_);
      a = smoothstep(.16, .0, abs(r - how.y * .85)) + smoothstep(.12, .0, length(at * vec2(2.5, 1.) - vec2(0., .5 * (1. - how.y)))) * (1. - how.y);
    } else if (kind == ${GRIT}.) {
      vec2 turned = mat2(cos(how.w * 9.), sin(how.w * 9.), -sin(how.w * 9.), cos(how.w * 9.)) * at;
      a = step(abs(turned.x) + abs(turned.y) * 1.7, .8);
    } else {
      a = smoothstep(1., .72, d);
      add = smoothstep(.45, .0, length(at - vec2(-.25, .35))) * .5;
    }
    a *= colour.a;
    if (a < .004) discard;
    vec3 c = colour.rgb; if (kind == ${DROP}.) c += colour.rgb * add * 3.;
    // light that adds and matter that covers, in one go
    gl_FragColor = vec4(c, 1.);${FINISH}
    gl_FragColor = vec4(gl_FragColor.rgb * a, kind == ${SPARK}. ? 0. : a);
  }`;

const spread = (n) => (Math.random() - 0.5) * n;

export function createParticles(scene) {
  const shape = new THREE.BufferGeometry(), parts = {};
  for (const [name, wide] of Object.entries(LAYOUT)) {
    parts[name] = new THREE.BufferAttribute(new Float32Array(MOST * wide), wide).setUsage(THREE.DynamicDrawUsage);
    shape.setAttribute(name, parts[name]);
  }
  shape.setAttribute('position', parts.start); // three.js counts points by this one
  parts.start.array.fill(-1e3);
  parts.going.array.fill(1);
  const u = {
    now: { value: 0 }, tall: { value: 800 }, torchAt: { value: new THREE.Vector3() }, torchTo: { value: new THREE.Vector3(0, 0, -1) }, torchPower: { value: new THREE.Vector2(0, 0.9) },
    lampAt: { value: new THREE.Vector3(0, 9, 0) }, lampPower: { value: 0 }, burstAt: { value: new THREE.Vector3() }, burstPower: { value: 0 },
  };
  const cloud = new THREE.Points(shape, new THREE.ShaderMaterial({
    uniforms: u, vertexShader: VERTEX, fragmentShader: FRAGMENT, transparent: true, depthWrite: false,
    blending: THREE.CustomBlending, blendSrc: THREE.OneFactor, blendDst: THREE.OneMinusSrcAlphaFactor,
  }));
  cloud.frustumCulled = false;
  cloud.renderOrder = 5;
  scene.add(cloud);
  let next = 0, from = MOST, to = -1, all = false;

  // tint: what colour it is under white light, or for sparks how bright; floor: how high the ground is there
  function add(kind, at, vx, vy, vz, { size = 0.03, grow = 0, life = 1, weight = 0, tint = [1, 1, 1], alpha = 1, floor = 0, wait = 0 } = {}) {
    const i = next;
    next = (next + 1) % MOST;
    parts.start.array.set([at.x, at.y, at.z, u.now.value + wait], i * 4);
    parts.going.array.set([vx, vy, vz, life], i * 4);
    parts.shape.array.set([size, grow, weight, kind], i * 4);
    parts.tint.array.set([...tint, alpha], i * 4);
    parts.rest.array.set([floor, Math.random()], i * 2);
    if (i < from) from = i;
    if (i > to) to = i;
    if (!next) all = true;
  }

  const v = new THREE.Vector3(), side = new THREE.Vector3(), up = new THREE.Vector3();
  // a direction somewhere round this one
  function round(way, wide) {
    side.set(way.y, way.z, -way.x).cross(way).normalize();
    up.crossVectors(way, side);
    const turn = Math.random() * 6.283, off = Math.random() ** 0.6 * wide;
    return v.copy(way).addScaledVector(side, Math.cos(turn) * off).addScaledVector(up, Math.sin(turn) * off).normalize();
  }
  const BLOOD = [0.62, 0.014, 0.01], SMOKE = [0.42, 0.42, 0.44], DUST = [0.36, 0.32, 0.27], WATER = [0.7, 0.78, 0.85];
  let rate = 1;
  const many = (n) => Math.max(1, Math.round(n * rate));

  const api = {
    add,
    uniforms: u,
    // a slower phone gets fewer of everything
    set rate(value) { rate = value; },
    // way: where the blood is thrown
    blood(at, way, count, force, floor = 0) {
      for (let i = many(count); i--;) {
        const d = round(way, 0.75), s = force * (0.3 + Math.random());
        add(DROP, at, d.x * s, d.y * s + 0.5, d.z * s, { size: 0.013 + Math.random() ** 3 * 0.05, life: 1.1 + Math.random(), weight: G, tint: BLOOD, floor });
      }
      for (let i = many(3); i--;) add(PUFF, at, way.x * 0.7 + spread(0.4), 0.2 + spread(0.3), way.z * 0.7 + spread(0.4), { size: 0.1, grow: 0.4, life: 0.45 + Math.random() * 0.25, tint: BLOOD, alpha: 0.6 });
    },
    // out of the barrel: sparks at once, and smoke that hangs in the beam
    muzzle(at, way, big, quiet) {
      if (!quiet) for (let i = many(big ? 12 : 5); i--;) {
        const d = round(way, 0.3), s = 5 + Math.random() * 7;
        add(SPARK, at, d.x * s, d.y * s, d.z * s, { size: 0.004, life: 0.07 + Math.random() * 0.12, weight: G, tint: [9, 4.4, 1.3], floor: -9 });
      }
      for (let i = many(big ? 5 : 2); i--;) add(PUFF, at, way.x * (0.6 + Math.random()), way.y + 0.12, way.z * (0.6 + Math.random()), { size: 0.05, grow: big ? 0.55 : 0.32, life: 0.9 + Math.random() * 0.8, tint: SMOKE, alpha: quiet ? 0.08 : 0.2 });
    },
    // a bullet that found something else. what: 'metal', 'ground', 'wet' or 'wall'
    impact(at, face, what, floor = 0) {
      if (what === 'metal') for (let i = many(16); i--;) {
        const d = round(face, 1), s = 2 + Math.random() * 6;
        add(SPARK, at, d.x * s, d.y * s + 1, d.z * s, { size: 0.005, life: 0.25 + Math.random() * 0.5, weight: G, tint: [8, 3.6, 0.9], floor });
      }
      else for (let i = many(9); i--;) {
        const d = round(face, 0.9), s = 1 + Math.random() * 3.4;
        add(what === 'wet' ? DROP : GRIT, at, d.x * s, d.y * s + 0.8, d.z * s, { size: 0.008 + Math.random() * 0.016, life: 0.9 + Math.random(), weight: G, tint: what === 'wet' ? WATER : DUST, alpha: what === 'wet' ? 0.5 : 1, floor });
      }
      for (let i = many(3); i--;) add(PUFF, at, face.x * 0.8 + spread(0.3), face.y * 0.8 + 0.15, face.z * 0.8 + spread(0.3), { size: 0.07, grow: 0.5, life: 0.8 + Math.random() * 0.6, tint: what === 'wet' ? WATER : DUST, alpha: 0.4 });
    },
    blast(at, floor = 0) {
      const y = { x: at.x, y: at.y + 0.15, z: at.z };
      for (let i = many(80); i--;) {
        const a = Math.random() * 6.283, s = 3 + Math.random() * 9, rise = Math.random();
        add(SPARK, y, Math.cos(a) * s * (1 - rise * 0.6), rise * 9, Math.sin(a) * s * (1 - rise * 0.6), { size: 0.007, life: 0.5 + Math.random() * 1.1, weight: G, tint: [10, 4, 0.9], floor });
      }
      for (let i = many(40); i--;) add(GRIT, y, spread(9), 2 + Math.random() * 6, spread(9), { size: 0.015 + Math.random() * 0.035, life: 1.6 + Math.random(), weight: G, tint: [0.12, 0.1, 0.09], floor });
      // fire first, then a column of smoke, then dust along the ground
      for (let i = many(9); i--;) add(PUFF, y, spread(4), 0.6 + Math.random() * 2, spread(4), { size: 0.4, grow: 1.1, life: 0.25 + Math.random() * 0.3, tint: [3.4, 0.95, 0.16], alpha: 0.8 });
      for (let i = many(16); i--;) add(PUFF, y, spread(2.4), 1 + Math.random() * 2.6, spread(2.4), { size: 0.5, grow: 1.9, life: 2 + Math.random() * 2, tint: [0.16, 0.15, 0.15], alpha: 0.55, wait: 0.06 });
      for (let i = many(14); i--;) { const a = Math.random() * 6.283; add(PUFF, y, Math.cos(a) * 6, 0.15, Math.sin(a) * 6, { size: 0.3, grow: 1.1, life: 1.2 + Math.random(), tint: DUST, alpha: 0.35 }); }
      for (let i = many(18); i--;) add(SPARK, y, spread(1.6), 1 + Math.random() * 2, spread(1.6), { size: 0.006, life: 1.6 + Math.random() * 2, weight: 0, tint: [4, 1.5, 0.3], wait: 0.2 });
    },
    breath(at, way) {
      for (let i = many(5); i--;) add(PUFF, at, way.x * 0.35 + spread(0.08), 0.06 + Math.random() * 0.08, way.z * 0.35 + spread(0.08), { size: 0.05, grow: 0.2, life: 1.3 + Math.random() * 0.7, tint: [0.75, 0.8, 0.9], alpha: 0.2 });
    },
    // rain meeting the ground
    splash(at) { add(RING, at, 0, 0, 0, { size: 0.035 + Math.random() * 0.04, life: 0.22 + Math.random() * 0.12, tint: WATER, alpha: 0.42 }); },
    step(at, wet) {
      if (wet) for (let i = many(5); i--;) add(DROP, at, spread(1.6), 0.7 + Math.random(), spread(1.6), { size: 0.007 + Math.random() * 0.008, life: 0.5, weight: G, tint: WATER, alpha: 0.5, floor: at.y });
      else add(PUFF, at, spread(0.3), 0.12, spread(0.3), { size: 0.06, grow: 0.25, life: 0.8, tint: DUST, alpha: 0.2 });
    },
    // hands the new pieces to the graphics chip; the rest it knows already
    tick(time) {
      u.now.value = time;
      if (to < 0) return;
      for (const [name, wide] of Object.entries(LAYOUT)) {
        const a = parts[name];
        a.clearUpdateRanges();
        if (!all) a.addUpdateRange(from * wide, (to - from + 1) * wide);
        a.needsUpdate = true;
      }
      from = MOST;
      to = -1;
      all = false;
    },
  };
  return api;
}
