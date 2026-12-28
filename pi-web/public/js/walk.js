// Out on foot: walking the street, the dead that roam it, what lies about, and the people you meet.
// night.js owns the scene and the shooting; this owns everything that only happens outside.
import { FINISH } from './surface.js';
import * as THREE from 'three';
import { Body } from './models.js';
import { sound } from './sound.js';
import { ARRIVE, ARRIVE_NORTH, DOORS, LOOT, LOOT_NORTH, OUTSIDE, clear, enterRoom, ground, indoors, isFree, reach, slide, underfoot } from './town.js';
import { ROOMS } from './rooms.js';
import { searchResult } from './extras.js';
import { canCall } from './film.js';
import { actors, direct } from './talkie.js';
import { chapterShot } from './scenes.js';

const SPEED = 2.7,
  REACH = 1.15,
  // every one of them stops before it attacks. The last chapter says why
  STARE = 1.6;
const DOORSTEP = { x: 0, z: -2.5 };
const ARRIVALS = [...ARRIVE, ...ARRIVE_NORTH], FINDS = [...LOOT, ...LOOT_NORTH];
const between = (a, b) => Math.hypot(a.x - b.x, a.z - b.z);
const clamp = (v, low, high) => Math.max(low, Math.min(high, v));

const paint = (color, extra) => new THREE.MeshStandardMaterial({ color, roughness: 0.7, ...extra });
const block = (w, h, d, material, y = 0, x = 0) => {
  const m = new THREE.Mesh(new THREE.BoxGeometry(w, h, d), material);
  m.position.set(x, y, 0);
  return m;
};
// paper with writing on it: lines that wander, and never quite reach the edge
let ruled = null;
function written() {
  if (ruled) return ruled;
  const c = document.createElement('canvas');
  c.width = 128;
  c.height = 168;
  const ink = c.getContext('2d');
  ink.fillStyle = '#e9dfcb';
  ink.fillRect(0, 0, 128, 168);
  ink.strokeStyle = '#38424f';
  ink.lineWidth = 1.7;
  for (let row = 0; row < 11; row++) {
    ink.beginPath();
    for (let x = 14; x < 74 + ((row * 37) % 42); x += 2) {
      if ((x * 7 + row * 13) % 46 < 5) ink.moveTo(x, 22 + row * 12.6);
      else ink.lineTo(x, 22 + row * 12.6 + Math.sin(x * 1.9 + row) * 2.6 + Math.sin(x * 0.7) * 1.4);
    }
    ink.stroke();
  }
  ruled = new THREE.CanvasTexture(c);
  ruled.colorSpace = THREE.SRGBColorSpace;
  return ruled;
}
const page = (w, d, y) => {
  const m = new THREE.Mesh(new THREE.PlaneGeometry(w, d), paint('#ffffff', { map: written(), side: THREE.DoubleSide }));
  m.rotation.x = -Math.PI / 2;
  m.position.y = y;
  return m;
};
const turned = (m, x = 0, y = 0, z = 0) => { m.rotation.set(x, y, z); return m; };
const rod = (r, long, material) => new THREE.Mesh(new THREE.CylinderGeometry(r, r, long, 14), material);
const put = (m, x, y, z) => { m.position.set(x, y, z); return m; };
// small things, seen from as near as you would hold them
const THINGS = {
  radio: () => {
    const shell = paint('#3d4a40'), dark = paint('#14110f'), steel = paint('#b9b4a8', { metalness: 0.7, roughness: 0.35 });
    const grille = Array.from({ length: 6 }, (_, i) => put(block(0.1, 0.006, 0.006, steel), -0.05, -0.035 + i * 0.014, 0.043));
    return [block(0.24, 0.15, 0.08, shell), block(0.246, 0.012, 0.086, dark, 0.07), block(0.246, 0.012, 0.086, dark, -0.07), put(block(0.112, 0.096, 0.004, dark), -0.05, 0, 0.041), ...grille,
      put(block(0.07, 0.026, 0.004, new THREE.MeshBasicMaterial({ color: '#ffb861' })), 0.06, 0.035, 0.041), put(block(0.002, 0.026, 0.006, paint('#a3221a')), 0.072, 0.035, 0.042),
      put(turned(rod(0.014, 0.016, steel), Math.PI / 2), 0.04, -0.018, 0.045), put(turned(rod(0.014, 0.016, steel), Math.PI / 2), 0.084, -0.018, 0.045),
      put(turned(rod(0.0028, 0.34, steel), 0, 0, -0.3), 0.145, 0.23, 0), put(block(0.16, 0.014, 0.02, dark), -0.01, 0.105, 0), put(block(0.014, 0.034, 0.02, dark), -0.085, 0.088, 0), put(block(0.014, 0.034, 0.02, dark), 0.065, 0.088, 0)];
  },
  key: () => {
    const brass = paint('#c9a24a', { metalness: 0.8, roughness: 0.32 }), bow = new THREE.Mesh(new THREE.TorusGeometry(0.02, 0.006, 8, 22), brass);
    return [put(turned(bow, Math.PI / 2), 0.045, 0, 0), put(turned(rod(0.0055, 0.075, brass), 0, 0, Math.PI / 2), -0.012, 0, 0), put(block(0.008, 0.006, 0.022, brass), -0.042, 0, 0.012), put(block(0.008, 0.006, 0.015, brass), -0.026, 0, 0.01), put(turned(page(0.055, 0.075, 0.001), -Math.PI / 2, 0, 0.5), 0.1, 0.002, 0.03)];
  },
  ring: () => [turned(new THREE.Mesh(new THREE.TorusGeometry(0.022, 0.0042, 12, 40), paint('#e0b34e', { metalness: 0.95, roughness: 0.18 })), 1.25)],
  note: () => [put(turned(page(0.16, 0.21, 0), -Math.PI / 2 + 0.03, 0, 0.12), 0, 0.006, 0), put(block(0.07, 0.02, 0.05, paint('#6b6a64')), 0.05, 0.016, -0.07)],
  diary: () => {
    const cover = paint('#5a1f18', { roughness: 0.55 });
    return [put(block(0.17, 0.008, 0.23, cover), -0.09, 0, 0), put(block(0.17, 0.008, 0.23, cover), 0.09, 0, 0), put(block(0.16, 0.018, 0.22, paint('#ddd2bd')), -0.085, 0.012, 0), put(block(0.16, 0.018, 0.22, paint('#ddd2bd')), 0.085, 0.012, 0), put(page(0.155, 0.215, 0.0225), -0.085, 0.0225, 0), put(page(0.155, 0.215, 0.0225), 0.085, 0.0225, 0), put(block(0.006, 0.002, 0.26, paint('#a3221a')), 0.004, 0.024, 0.02)];
  },
  bandage: () => [block(0.22, 0.13, 0.16, paint('#d9d3c6')), block(0.1, 0.03, 0.162, paint('#a3221a')), block(0.03, 0.1, 0.162, paint('#a3221a'))],
  rounds: () => [block(0.16, 0.09, 0.11, paint('#4a5138')), block(0.162, 0.025, 0.112, paint('#c9a24a', { metalness: 0.6 }), 0.02)],
  // heard, not seen
  sound: () => [],
  door: () => [],
};

export function createWalk({ scene, camera, view, hud, night }) {
  const me = { x: 0, z: 0, y: 0 };
  const stick = { x: 0, y: 0 };
  let on = null,
    stride = 0;

  // a soft light standing over anything worth walking to
  const glow = new THREE.ShaderMaterial({
    transparent: true,
    depthWrite: false,
    side: THREE.DoubleSide,
    blending: THREE.AdditiveBlending,
    uniforms: { time: { value: 0 } },
    vertexShader: 'varying vec2 at; void main(){ at = uv; gl_Position = projectionMatrix * modelViewMatrix * vec4(position,1.); }',
    fragmentShader: `varying vec2 at; uniform float time; void main(){ float s = 1. - abs(at.x * 2. - 1.); gl_FragColor = vec4(vec3(1.,.6,.3) * s * s * pow(max(1. - at.y, 0.), 1.6) * (.3 + sin(time * 2.4) * .08), 1.);${FINISH} }`,
  });
  const beam = new THREE.PlaneGeometry(0.5, 1.7).translate(0, 0.85, 0);

  function lay(kind, at, use, label, reach = 1.5) {
    const root = new THREE.Group();
    const parts = kind === 'grenade' ? [night.grenade()] : THINGS[kind]?.() || [];
    const small = new THREE.Group();
    if (parts.length) small.add(...parts);
    // on the table indoors, otherwise at your feet
    small.position.y = at.high ?? 0.12;
    root.add(small);
    const light = new THREE.Mesh(beam, glow);
    light.position.y = small.position.y;
    root.add(light);
    root.position.set(at.x, ground(at), at.z);
    scene.add(root);
    const item = { root, small, light, at, use, label, reach, kind };
    on.items.push(item);
    return item;
  }
  function lift(item) {
    scene.remove(item.root);
    on.items = on.items.filter((i) => i !== item);
  }

  // ---------- doors, and what is behind them ----------
  const LONG = 1.5;
  function furnish() {
    for (const [i, door] of DOORS.entries()) lay('door', door, () => void go(i).catch(() => {}), 'Go in', 1.3);
    for (const [name, x, z, high] of OUTSIDE) spot(name, { x, z, high });
  }
  // something worth a look; each can be searched once in a walk
  function spot(name, at) {
    const id = `${on.room?.id ?? 'out'}:${name}:${at.x}`;
    if (on.been[id]) return;
    lay('sound', at, (item) => {
      on.searching = { item, id, part: 0, from: { x: me.x, z: me.z } };
      sound.rummage();
    }, `Search ${name}`, 1.35);
  }
  function rummage(time) {
    const s = on.searching;
    s.part += time / LONG;
    hud.searching(Math.min(1, s.part));
    // walking off, or being bitten, stops it
    if (between(me, s.from) > 0.45 || night.health() < (s.health ??= night.health())) {
      on.searching = null;
      return void hud.searching(null);
    }
    if (s.part < 1) return;
    on.searching = null;
    hud.searching(null);
    on.been[s.id] = true;
    lift(s.item);
    const what = searchResult(Math.random(), on.kept?.() || [], on.boards);
    if (what.kind === 'keepsake') {
      sound.take();
      on.keep?.(what.keepsake.id);
      return void hud.found(what.keepsake);
    }
    if (what.kind === 'nothing') return void hud.line('', ['Nothing. Somebody was here first.', 'Dust, and a dead phone.', 'Nothing you can use.'][Math.floor(Math.random() * 3)], 1.8);
    sound.take();
    night.gain(what.kind);
  }
  async function go(i) {
    const door = DOORS[i], mine = on, leaving = Boolean(on.room);
    on.talking = true;
    hud.act(null);
    hud.dark(true);
    sound.door();
    await night.wait(0.42);
    if (on !== mine) return;
    // the light, the things on the floor and the dead all belong to one side of the door
    for (const item of on.items) scene.remove(item.root);
    night.clearDead();
    if (leaving) {
      on.room = null;
      enterRoom(null);
      night.inside(null);
      on.items = on.outside;
      for (const item of on.items) scene.add(item.root);
      if (on.person) on.person.root.visible = true;
      Object.assign(me, { x: door.x, z: door.z });
      Object.assign(view, { yaw: door.out + Math.PI, toYaw: door.out + Math.PI, pitch: -0.05, toPitch: -0.05 });
      on.nextDead = 0;
      hud.goal(on.words);
    } else {
      const plan = ROOMS[door.room];
      on.outside = on.items;
      on.items = [];
      on.room = { ...plan, name: door.room, id: i };
      enterRoom(plan);
      // some houses still have power
      night.inside(door.room, i % 3 !== 1);
      if (on.person) on.person.root.visible = false;
      Object.assign(me, { x: 0, z: plan.deep / 2 - 0.75 });
      Object.assign(view, { yaw: 0, toYaw: 0, pitch: -0.05, toPitch: -0.05 });
      lay('door', { x: 0, z: plan.deep / 2 - 0.3 }, () => void go(i).catch(() => {}), 'Go out', 1.1);
      for (const [name, x, z, high] of plan.search) spot(name, { x, z, high });
      if (!on.been[`in${i}`]) {
        on.been[`in${i}`] = true;
        const count = i % 4 === 2 ? 0 : 1 + (Math.random() < 0.45 ? 1 : 0);
        for (const [x, z] of [...plan.spawn].sort(() => Math.random() - 0.5).slice(0, count)) lurk(x, z);
      }
      hud.goal('Search the rooms');
    }
    me.y = ground(me) - 0.1;
    await night.wait(0.15);
    if (on !== mine) return;
    on.talking = false;
    hud.dark(false);
  }
  // one that has been in here since the first night
  function lurk(x, z) {
    const one = night.spawn('walker', on.fallen.length && Math.random() < 0.4 ? on.fallen.shift() : null);
    Object.assign(one, { free: true, awake: false, calm: false, stare: 0, lost: 0, goal: { x, z }, bored: 0, seen: { x, z }, at: { x, z } });
    slide(one.at, 0.28);
    settle(one, Math.random() * 6);
  }

  // ---------- the dead, on their own feet ----------
  function arrive(kind, calm = false) {
    // close enough to matter, too far to be seen appearing; and never from the other end of town
    const free = ARRIVALS.filter((p) => between(p, me) > 10 && isFree(p)), close = free.filter((p) => between(p, me) < 27), far = close.length ? close : free;
    if (!far.length) return;
    const at = far[Math.floor(Math.random() * far.length)];
    const z = night.spawn(kind, on.fallen.length && Math.random() < 0.5 ? on.fallen.shift() : null);
    Object.assign(z, { free: true, awake: false, calm, stare: 0, lost: 0, goal: null, seen: { x: at.x, z: at.z } });
    z.at = { x: at.x + Math.random() - 0.5, z: at.z + Math.random() - 0.5 };
    settle(z, Math.random() * 6);
    return z;
  }
  function settle(z, facing) {
    z.body.root.position.set(z.at.x, ground(z.at), z.at.z);
    if (facing !== undefined) z.facing = facing;
    z.body.root.rotation.y = z.facing;
    // the same two numbers the fight uses: how far off, and how far round
    z.far = between(z.at, me);
    z.angle = Math.atan2(z.at.x - me.x, -(z.at.z - me.z));
  }
  function step(z, to, speed, time) {
    const dx = to.x - z.at.x,
      dz = to.z - z.at.z,
      away = Math.hypot(dx, dz) || 1;
    const turn = Math.atan2(dx, dz) - z.facing;
    z.facing += Math.atan2(Math.sin(turn), Math.cos(turn)) * Math.min(1, time * 5);
    z.at.x += (dx / away) * speed * time;
    z.at.z += (dz / away) * speed * time;
    for (const other of night.dead()) {
      if (other === z || other.down >= 0 || !other.at) continue;
      const gap = between(z.at, other.at);
      if (gap > 0.6 || gap < 0.001) continue;
      z.at.x += ((z.at.x - other.at.x) / gap) * (0.6 - gap) * 0.5;
      z.at.z += ((z.at.z - other.at.z) / gap) * (0.6 - gap) * 0.5;
    }
    slide(z.at, 0.28);
  }
  function gait(z, name) {
    if (z.gait === name) return;
    z.gait = name;
    if (name === 'stand') z.body.play('idle', { fade: 0.4 });
    else if (name === 'stare') z.body.play('still', { rate: 0.4, fade: 0.5 });
    else if (name === 'wander') z.body.play('walk', { rate: 1, fade: 0.4, from: z.phase });
    else night.stride(z);
  }
  // sound first, then movement, then nearness: walk slowly and they lose you
  function notices(z) {
    const loud = Math.hypot(stick.x, stick.y);
    const range = (loud > 0.65 ? 8.5 : loud > 0.1 ? 4.2 : 2.4) * night.hush();
    return z.far < range && clear(z.at, me);
  }
  function roam(z, time, now) {
    settle(z);
    if (z.calm) return void makeWay(z, time);
    if (on.hush || on.talking) {
      gait(z, 'stand');
      return;
    }
    if (!z.awake) {
      if (notices(z)) {
        z.awake = true;
        z.lost = 0;
        night.groan(z);
      } else {
        // looks for something, never finds it
        if (!z.goal || between(z.at, z.goal) < 0.6 || now > z.bored) {
          z.goal = { x: clamp(z.at.x + (Math.random() - 0.5) * 12, reach().left, reach().right), z: clamp(z.at.z + (Math.random() - 0.5) * 9, reach().far, reach().near) };
          z.bored = now + 9;
        }
        gait(z, 'wander');
        step(z, z.goal, 0.36, time);
        return;
      }
    }
    // out of sight it goes to where it last heard you, and then gives up
    const sees = z.far < 12 && clear(z.at, me);
    if (sees) {
      z.seen = { x: me.x, z: me.z };
      z.lost = 0;
    } else if ((z.lost += between(z.at, z.seen) < 0.9 ? time : time * 0.22) > 4) {
      z.awake = false;
      z.goal = null;
      return;
    }
    if (z.hit > 0.05) {
      z.gait = null;
      return;
    }
    if (sees && z.far < 2.5 && z.stare < STARE) {
      z.stare += time;
      gait(z, 'stare');
      z.body.bend('head', 0.1, 0, 0.35 * clamp(z.stare * 1.5, 0, 1));
      const turn = Math.atan2(me.x - z.at.x, me.z - z.at.z) - z.facing;
      z.facing += Math.atan2(Math.sin(turn), Math.cos(turn)) * Math.min(1, time * 6);
      return;
    }
    if (sees && z.far < REACH) {
      if (z.attack < 0) {
        z.attack = 0;
        z.bitten = false;
        z.gait = 'attack';
        z.body.play('attack', { rate: 1.75, fade: 0.2 });
      }
      z.attack += time;
      if (z.attack > 0.72 && !z.bitten) {
        z.bitten = true;
        night.bite(z);
      }
      if (z.attack > 1.45) z.attack = -1;
      return;
    }
    z.attack = -1;
    gait(z, 'chase');
    step(z, z.seen, z.speed * 1.2, time);
  }
  // the last walk: they face you, and step out of the way
  function makeWay(z, time) {
    const turn = Math.atan2(me.x - z.at.x, me.z - z.at.z) - z.facing;
    z.facing += Math.atan2(Math.sin(turn), Math.cos(turn)) * Math.min(1, time * 2);
    if (z.far > 1.7) return void gait(z, 'stand');
    const side = Math.sign(z.at.z - me.z) || 1;
    const was = z.facing;
    step(z, { x: z.at.x, z: z.at.z + side }, 0.9, time);
    z.facing = was;
    gait(z, 'wander');
  }
  function shotHeard() {
    if (!on) return;
    for (const z of night.dead()) if (z.free && z.far < 17) Object.assign(z, { awake: true, lost: 0, seen: { x: me.x, z: me.z } });
  }
  const knockBack = (z) => {
    const k = 0.16 / Math.max(z.far, 0.5);
    z.at.x += (z.at.x - me.x) * k;
    z.at.z += (z.at.z - me.z) * k;
    slide(z.at, 0.28);
  };

  function apart(p, from, gap) {
    // never exactly on top of somebody
    if (between(p, from) < 0.02) p.z -= 0.05;
    const away = between(p, from);
    if (away >= gap) return;
    p.x += ((p.x - from.x) / away) * (gap - away);
    p.z += ((p.z - from.z) / away) * (gap - away);
  }

  // ---------- your own feet ----------
  function tick(time, now) {
    if (!on) return;
    glow.uniforms.time.value = now;
    const push = on.talking ? 0 : Math.min(1, Math.hypot(stick.x, stick.y));
    if (push > 0.08) {
      const s = Math.sin(view.yaw),
        c = Math.cos(view.yaw),
        fast = SPEED * night.pace() * push * time;
      me.x += (stick.x * c + stick.y * s) * fast;
      me.z += (-stick.x * s + stick.y * c) * fast;
      slide(me, 0.3);
      if (on.person) apart(me, on.person.root.position, 1.15);
      stride += fast;
      if (stride > 0.78) {
        stride = 0;
        sound.step(push, underfoot(me));
      }
    }
    me.y += (ground(me) - 0.1 - me.y) * Math.min(1, time * 9);
    // the dead keep coming, and after the bell they come faster
    on.time += time;
    // the way back in appears once you have been somewhere
    on.left ||= between(me, DOORSTEP) > 2.5;
    const late = on.bell && on.time > on.bell;
    if (late && !on.rung) {
      on.rung = true;
      sound.bell();
      hud.line('', 'More are coming. Get back to your door.', 4);
    }
    if (on.searching) rummage(time);
    if (!on.room && !on.calm && !on.hush && !on.talking && now > on.nextDead) {
      on.nextDead = now + (late ? 2.2 : night.dead().some((z) => z.down < 0 && z.far < 27) ? 9 : 2.5);
      // the ones you left behind are let go of, so there are always some where you are
      for (const z of night.dead()) if (z.free && z.far > 36) z.gone = true;
      const there = night.dead().filter((z) => z.down < 0 && !z.gone).length;
      if (there < (late ? 11 : on.crowd)) {
        const z = arrive(on.kinds[Math.floor(Math.random() * on.kinds.length)]);
        if (late && z) Object.assign(z, { awake: true, seen: { x: me.x, z: me.z } });
      }
    }
    for (const item of on.items) {
      item.light.rotation.y = Math.atan2(me.x - item.at.x, me.z - item.at.z);
      item.small.rotation.y = now * 0.7;
    }
    if (on.person) on.person.jaw = on.voice === on.name ? sound.loud() * 0.24 : 0;
    on.person?.tick(time);
    // what the button does: the nearest thing you can reach, or your own door
    let best = null;
    if (!on.talking && !on.searching) {
      for (const item of on.items) {
        const away = between(item.at, me);
        if (away < item.reach && (!best || item.first || (!best.item.first && away < best.away))) best = { away, item };
      }
    }
    const atDoor = !best && !on.room && !on.searching && !on.talking && on.left && between(me, DOORSTEP) < 1.5 && !on.calm;
    const label = on.searching ? 'Searching' : best ? best.item.label : atDoor ? 'Go inside' : null;
    if (label !== on.label || best?.item !== on.near) {
      on.label = label;
      on.near = best?.item;
      hud.act(label, () => (best ? best.item.use(best.item) : (on.done ||= label === 'Go inside')));
    }
    const to = on.room ? { x: 0, z: on.room.deep / 2, name: 'Way out' } : on.goal || (on.calm ? null : { ...DOORSTEP, name: 'Your door' });
    if (to) hud.way(to.name, between(to, me), Math.atan2(to.x - me.x, -(to.z - me.z)) + view.yaw);
  }

  // Goes outside and comes back. Resolves when the player is at the door again, or down.
  // beat: this chapter's part of the story, or null. told(choice): called once, when it has been heard to the end.
  async function out({ beat, bell = 75, chapter = 0, fallen = [], told, hint, keep, kept, boards }) {
    const calm = Boolean(beat?.calm);
    on = { items: [], fallen: [...fallen], time: 0, bell: calm || !bell ? 0 : bell + (beat ? Math.max(0, between(beat.at, DOORSTEP) - 22) * 1.4 : 0), nextDead: 0, crowd: 4 + Math.min(3, chapter), kinds: ['walker', 'walker', 'walker', chapter > 0 ? 'runner' : 'walker', chapter > 1 ? 'crawler' : 'walker'], calm, hush: Boolean(beat?.hush), goal: null, talking: false, label: null, room: null, searching: null, keep, kept, boards, been: {} };
    Object.assign(me, { ...DOORSTEP, y: 0 });
    stick.x = stick.y = 0;
    hud.walking(true);
    for (let i = 0; i < (calm ? 12 : on.hush ? 3 : 4); i++) {
      const z = arrive(on.kinds[i % 5 && !calm ? i % 5 : 0], calm);
      if (z && calm) {
        // along the road, on both sides of the way to the school
        z.at = { x: 0.5 + i * 1.75, z: -11.6 + (i % 2 ? 1.7 : -1.5) + Math.random() * 0.5 };
        settle(z, 0);
      }
    }
    const lying = (i) => ['bandage', 'rounds', 'grenade', 'rounds', 'rounds'][i % 5];
    const spots = FINDS.filter((p) => between(p, DOORSTEP) > 3).sort(() => Math.random() - 0.5).slice(0, calm ? 0 : 10);
    spots.forEach((at, i) =>
      lay(
        lying(i),
        at,
        (item) => {
          lift(item);
          sound.take();
          night.gain(lying(i));
        },
        { grenade: 'Take the grenade', rounds: 'Take the rounds', bandage: 'Take the bandages' }[lying(i)],
      ),
    );
    if (!calm) furnish();
    if (beat) sound.ready([...beat.call, ...beat.found, ...Object.values(beat.choice?.after || {}).flat()]);
    sound.music(true);
    if (beat?.opens) {
      // the camera goes there first, so you know where you are going
      on.talking = true;
      night.film.begin(chapterShot(beat.at));
      hud.scene(true);
      hud.dark(false);
      hud.card(beat.tale ? beat.title : beat.chapter);
      sound.bell();
      await night.until(() => night.film.over);
      night.film.end();
      hud.card(null);
      hud.scene(false);
      on.talking = false;
    }
    if (beat) {
      // whoever has something to say is seen saying it, before you take a step
      on.talking = true;
      await act(beat.call, { goal: beat.at });
      on.talking = false;
      Object.assign(on, { time: 0, nextDead: 0 });
    }
    hud.dark(false);
    const first = hint ? [['', 'Left thumb walks. Right thumb looks. Tap to shoot. Walk slowly and they won’t hear you.'], ['', 'A light by a door means it opens. Go in, and search what you find.']] : [];
    if (beat) {
      const at = { ...(beat.who && beat.place === 'kitchen' ? { ...beat.at, x: -9.6, z: 2.6 } : beat.at), high: { kitchen: 0.8, desk: 0.82, van: 1.15 }[beat.place] };
      on.goal = at;
      if (beat.who) meet(beat, at);
      // things on tables stand a little further from your feet
      lay(beat.thing || 'sound', { ...at, z: at.z + (beat.who ? 0 : { kitchen: 0.55, desk: 0.7 }[beat.place] || 0) }, (item) => void hear(beat, item, told).catch(() => {}), beat.take, beat.who ? 2.4 : 1.9).first = true;
      hud.goal((on.words = beat.goal));
      void say(first).catch(() => {});
    } else {
      hud.goal((on.words = 'Look around'));
      void say(first).catch(() => {});
    }
    await night.until(() => on.done || on.over || night.health() <= 0);
    hud.act(null);
    const over = on.over;
    if (night.health() > 0) {
      hud.dark(true);
      if (!over) sound.door();
      await night.wait(0.45);
      clearUp();
    } else hud.walking(false);
    return over;
  }

  function meet(beat, at) {
    const body = new Body(beat.who);
    body.play({ dinesh: 'still', town4: 'nervous' }[beat.who] || 'nervousF', { rate: beat.who === 'dinesh' ? 0.3 : 1 });
    body.root.position.set(at.x, ground(at), at.z);
    body.root.rotation.y = Math.atan2(-at.x, -2 - at.z);
    scene.add(body.root);
    on.person = body;
    on.name = beat.name || (beat.who === 'dinesh' ? 'Dinesh' : 'Kamala');
  }

  async function say(lines) {
    const mine = (on.speech = {});
    for (const line of lines) {
      // somebody else has started talking
      if (on?.speech !== mine) return;
      if (line.black) {
        hud.dark(true);
        hud.black(true);
        await night.wait(1.2);
        continue;
      }
      const [who, words] = line;
      // somebody far away is a face on the phone
      const far = canCall(who) && !(on.person && on.name === who);
      night.call(far ? who : null);
      on.voice = who;
      if (who) sound.radio();
      const said = await sound.say(who, words);
      if (on?.speech !== mine) return;
      const seconds = Math.max(said + 0.25, said ? 0 : 1.7 + words.length * 0.048);
      hud.line(who, words, seconds);
      await night.wait(seconds + 0.25);
    }
    if (on?.speech === mine) night.call(null);
  }

  // plays these lines as a film, with you, whoever is here and whoever is far away. hold: stay on the last picture
  async function act(lines, { person = null, thing = null, goal = null, hold = false } = {}) {
    const mine = on, back = [];
    const hide = (what) => { if (what.visible) back.push(what); what.visible = false; };
    on.show?.();
    on.show = null;
    const takes = direct(lines, { you: night.you(), me: { x: me.x, z: me.z }, face: view.toYaw + Math.PI, person, thing, goal });
    await night.fetch(actors(takes));
    if (on !== mine) return;
    if (on.person) hide(on.person.root);
    for (const item of on.items) hide(item.light);
    // nobody stands between you and the camera
    for (const z of night.dead()) if (between(z.at || z.body.root.position, me) < 3.4) hide(z.body.root);
    const others = [...on.items.map((i) => i.root), ...night.dead().map((z) => z.body.root)].filter((r) => r.visible);
    try {
      await night.perform(takes, { hold, place: (name) => { for (const r of others) r.visible = !name; } });
    } finally {
      const show = () => { for (const r of [...others, ...back]) r.visible = true; };
      // while the last picture is held, whoever is in it must not stand there twice
      if (hold && night.film.on && on === mine) on.show = show;
      else show();
    }
  }

  // stands still and listens; the dead wait too, because nobody can read and run
  async function hear(beat, item, told) {
    on.goal = null;
    on.talking = true;
    hud.act(null);
    if (beat.at.look) face(...beat.at.look);
    if (beat.place === 'gate') for (const at of [0, 0.5, 1, 2, 2.5]) sound.knock(at);
    if (beat.place === 'gate') await night.wait(3.2);
    if (on.person) {
      turnTo(on.person);
      face(on.person.root.position.x, on.person.root.position.z);
      await night.wait(0.3);
    }
    const here = {
      person: on.person && { who: beat.who, name: on.name, x: on.person.root.position.x, z: on.person.root.position.z },
      thing: beat.thing && beat.thing !== 'sound' && beat.thing !== 'door' ? { x: item.at.x, y: item.root.position.y + item.small.position.y, z: item.at.z } : null,
    };
    await act(beat.found, { ...here, hold: Boolean(beat.choice) });
    if (here.thing) sound.take();
    lift(item);
    let choice = null;
    if (beat.choice) {
      choice = await hud.choose(beat.choice.yes, beat.choice.no, (check) => night.until(check));
      if (beat.choice.shot === choice) {
        night.fire();
        on.person?.play('death', { rate: 1.3 });
        await night.wait(0.4);
      }
      await act(beat.choice.after[choice], { person: here.person, hold: true });
      night.finish();
      on.show?.();
      on.show = null;
    }
    const ending = told(choice);
    if (ending) {
      on.over = ending;
      return;
    }
    if (beat.choice?.id === 'kamala' && choice === 'yes') {
      scene.remove(on.person.root);
      on.person = null;
    }
    on.talking = false;
    on.hush = false;
    hud.goal((on.words = 'Get back to your door'));
    if (beat.choice?.loud === choice) {
      hud.line('', 'They heard that. Run.', 3);
      for (let i = 0; i < 6; i++) {
        const z = arrive(i % 3 ? 'walker' : 'runner');
        if (z) Object.assign(z, { awake: true, lost: -20, seen: { x: me.x, z: me.z } });
      }
    }
  }
  // the short way round, and level
  function face(x, z) {
    const turn = Math.atan2(me.x - x, me.z - z) - view.toYaw;
    view.toYaw += Math.atan2(Math.sin(turn), Math.cos(turn));
    view.toPitch = -0.02;
  }
  function turnTo(body) {
    body.root.rotation.y = Math.atan2(me.x - body.root.position.x, me.z - body.root.position.z);
  }

  function clearUp() {
    sound.hush();
    night.face(null);
    night.call(null);
    if (on?.room) {
      enterRoom(null);
      night.inside(null);
    }
    if (on) {
      for (const item of on.items) scene.remove(item.root);
      if (on.person) {
        scene.remove(on.person.root);
        on.person.drop();
      }
    }
    on = null;
    night.clearDead();
    Object.assign(me, { x: 0, z: 0, y: 0 });
    stick.x = stick.y = 0;
    hud.walking(false);
  }

  return {
    me,
    stick,
    get on() {
      return Boolean(on);
    },
    get bobbing() {
      return on && !on.talking ? Math.min(1, Math.hypot(stick.x, stick.y)) * Math.sin((stride / 0.78) * Math.PI) : 0;
    },
    out,
    tick,
    roam,
    // what the radar shows of the walk itself
    marks() {
      const here = on.items.map((i) => ({ x: i.at.x, z: i.at.z, kind: i.kind === 'door' && !i.first ? 'door' : ['bandage', 'rounds', 'grenade'].includes(i.kind) ? 'loot' : null })).filter((m) => m.kind);
      if (on.person?.root.visible) here.push({ x: on.person.root.position.x, z: on.person.root.position.z, kind: 'alive' });
      const to = on.room ? null : on.goal || (on.calm ? null : DOORSTEP);
      if (to) here.push({ x: to.x, z: to.z, kind: 'goal' });
      return here;
    },
    get room() { return on?.room || null; },
    shotHeard,
    // a wall stops a bullet
    sees: (z) => clear(me, z.at),
    knockBack,
    clearUp,
    // for the tests
    get talking() {
      return Boolean(on?.talking);
    },
    get inRoom() {
      return Boolean(on?.room);
    },
    state: () => on && { x: me.x, z: me.z, goal: on.goal && { x: on.goal.x, z: on.goal.z }, label: on.label, talking: on.talking, items: on.items.length, room: on.room?.name, searching: on.searching?.part, spots: on.items.map((i) => [i.label, i.at.x, i.at.z]), indoors: indoors(me), time: on.time },
    indoors: () => indoors(me),
    // how far the nearest wall is in the way you are looking, up to five metres
    ahead() {
      const p = { x: me.x, z: me.z };
      for (let far = 0.3; far < 5; far += 0.3) {
        p.x = me.x - Math.sin(view.yaw) * far;
        p.z = me.z - Math.cos(view.yaw) * far;
        if (!clear(me, p) || Math.abs(p.x) > reach().right || p.z < reach().far || p.z > Math.max(reach().near, 6)) return far;
      }
      return 5;
    },
    to(x, z) {
      Object.assign(me, slide({ x, z }, 0.3));
      if (on?.person) apart(me, on.person.root.position, 1.15);
    },
  };
}
