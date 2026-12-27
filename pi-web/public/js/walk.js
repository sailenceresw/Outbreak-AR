// Out on foot: walking the street, the dead that roam it, what lies about, and the people you meet.
// night.js owns the scene and the shooting; this owns everything that only happens outside.
import { FINISH } from './surface.js';
import * as THREE from 'three';
import { Body } from './models.js';
import { sound } from './sound.js';
import { ARRIVE, DOORS, LOOT, OUTSIDE, clear, enterRoom, ground, indoors, isFree, reach, slide } from './town.js';
import { ROOMS } from './rooms.js';
import { searchResult } from './extras.js';
import { canCall } from './film.js';
import { chapterShot } from './scenes.js';

const SPEED = 2.7,
  REACH = 1.15,
  // every one of them stops before it attacks. The last chapter says why
  STARE = 1.6;
const DOORSTEP = { x: 0, z: -2.5 };
const between = (a, b) => Math.hypot(a.x - b.x, a.z - b.z);
const clamp = (v, low, high) => Math.max(low, Math.min(high, v));

const paint = (color, extra) => new THREE.MeshStandardMaterial({ color, roughness: 0.7, ...extra });
const block = (w, h, d, material, y = 0, x = 0) => {
  const m = new THREE.Mesh(new THREE.BoxGeometry(w, h, d), material);
  m.position.set(x, y, 0);
  return m;
};
// small things, made of a few boxes each
const THINGS = {
  radio: () => [block(0.24, 0.16, 0.08, paint('#3b4038')), block(0.1, 0.1, 0.09, paint('#15120f'), 0.01), block(0.008, 0.3, 0.008, paint('#b9b4a8'), 0.2, 0.1)],
  key: () => [block(0.09, 0.012, 0.02, paint('#c9a24a', { metalness: 0.6 })), block(0.07, 0.006, 0.05, paint('#e6dccb'), 0, -0.08)],
  ring: () => [new THREE.Mesh(new THREE.TorusGeometry(0.022, 0.005, 8, 20), paint('#e0b34e', { metalness: 0.8, roughness: 0.3 }))],
  note: () => [block(0.16, 0.005, 0.21, paint('#e6dccb'))],
  diary: () => [block(0.17, 0.04, 0.23, paint('#5a1f18')), block(0.16, 0.03, 0.232, paint('#ddd2bd'), 0.001)],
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
    const item = { root, small, light, at, use, label, reach };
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
    const far = ARRIVE.filter((p) => between(p, me) > 9 && isFree(p));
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
        sound.step(push, ground(me) === 0.12 ? 'wood' : ground(me) ? 'grass' : 'road');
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
      on.nextDead = now + (late ? 2.2 : 9);
      const there = night.dead().filter((z) => z.down < 0).length;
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
    on = { items: [], fallen: [...fallen], time: 0, bell: calm ? 0 : bell, nextDead: 0, crowd: 4 + Math.min(3, chapter), kinds: ['walker', 'walker', 'walker', chapter > 0 ? 'runner' : 'walker', chapter > 1 ? 'crawler' : 'walker'], calm, hush: Boolean(beat?.hush), goal: null, talking: false, label: null, room: null, searching: null, keep, kept, boards, been: {} };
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
    const spots = LOOT.filter((p) => between(p, DOORSTEP) > 3).sort(() => Math.random() - 0.5).slice(0, calm ? 0 : 5);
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
    hud.dark(false);
    const first = hint ? [['', 'Left thumb walks. Right thumb looks. Tap to shoot. Walk slowly and they won’t hear you.'], ['', 'A light by a door means it opens. Go in, and search what you find.']] : [];
    if (beat) {
      const at = { ...(beat.who && beat.place === 'kitchen' ? { ...beat.at, x: -9.6, z: 2.6 } : beat.at), high: { kitchen: 0.8, desk: 0.82, van: 1.15 }[beat.place] };
      on.goal = at;
      if (beat.who) meet(beat, at);
      // things on tables stand a little further from your feet
      lay(beat.thing || 'sound', { ...at, z: at.z + (beat.who ? 0 : { kitchen: 0.55, desk: 0.7 }[beat.place] || 0) }, (item) => void hear(beat, item, told).catch(() => {}), beat.take, beat.who ? 2.4 : 1.9).first = true;
      hud.goal((on.words = beat.goal));
      void say([...first, ...beat.call]).catch(() => {});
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

  // stands still and listens; the dead wait too, because nobody can read and run
  async function hear(beat, item, told) {
    lift(item);
    on.goal = null;
    on.talking = true;
    hud.act(null);
    if (beat.at.look) face(...beat.at.look);
    if (beat.thing && beat.thing !== 'sound' && beat.thing !== 'door') sound.take();
    if (beat.place === 'gate') for (const at of [0, 0.5, 1, 2, 2.5]) sound.knock(at);
    if (beat.place === 'gate') await night.wait(3.2);
    if (on.person) {
      turnTo(on.person);
      face(on.person.root.position.x, on.person.root.position.z);
      await night.wait(0.5);
      night.face(on.person);
    }
    await say(beat.found);
    let choice = null;
    if (beat.choice) {
      choice = await hud.choose(beat.choice.yes, beat.choice.no, (check) => night.until(check));
      if (beat.choice.shot === choice) {
        night.face(null);
        night.fire();
        on.person?.play('death', { rate: 1.3 });
        await night.wait(1.6);
      }
      await say(beat.choice.after[choice]);
    }
    night.face(null);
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
