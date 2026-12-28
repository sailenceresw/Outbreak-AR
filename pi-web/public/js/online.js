// A street shared with other players, as one of the living or one of the dead. arena.js has the rules, wire.js carries
// the notes; this shows everybody and moves you. night.js owns the shooting, as it does everywhere else.
import * as THREE from 'three';
import { BITE, HITS, ROUND, SEATS, createArena } from './arena.js';
import { Hero } from './hero.js';
import { Body, LOOKS, bodyOf, isLoaded, loadCast } from './models.js';
import { createShoulder } from './shoulder.js';
import { sound } from './sound.js';
import { FINISH } from './surface.js';
import { ROOMS } from './rooms.js';
import { ARRIVE, DOORS, LOOT, clear, enterRoom, ground, isFree, slide, underfoot } from './town.js';
import { nearby, realtime } from './wire.js';

const SPEED = { h: 2.7, z: 3 }, REACH = 1.7, AGAIN = 1, STREETS = 8;
const HOME = [[0.4, -4.6], [2.6, -8.2], [-1.8, -8.6], [6.2, -7.6], [-5.6, -11.4], [1.2, -13]].map(([x, z]) => ({ x, z }));
const PLACE = { arrive: ARRIVE, loot: LOOT, home: HOME, free: (p) => isFree(p, 0.3), slide: (p) => slide(p, 0.3), clear, door: (r) => DOORS[r - 1] || HOME[0] };
// nobody can sit a round out behind a door
const GIVES = 18, GONE = 26, STEP = 1.3;
const TOWN = ['town1', 'town2', 'town4'];
// what a box holds goes by its number, so everybody sees the same
const HOLDS = ['rounds', 'bandage', 'grenade'];
const between = (a, b) => Math.hypot(a.x - b.x, a.z - b.z);
const turned = (a) => Math.atan2(Math.sin(a), Math.cos(a));
const smooth = (step, speed) => 1 - Math.exp(-step * speed);

export function createOnline({ scene, hud, world, night, view, walk }) {
  const over = createShoulder(view);
  const beam = new THREE.PlaneGeometry(0.5, 1.7).translate(0, 0.85, 0);
  const glow = new THREE.ShaderMaterial({
    transparent: true, depthWrite: false, side: THREE.DoubleSide, blending: THREE.AdditiveBlending,
    vertexShader: 'varying vec2 at; void main(){ at = uv; gl_Position = projectionMatrix * modelViewMatrix * vec4(position,1.); }',
    fragmentShader: `varying vec2 at; void main(){ float s = 1. - abs(at.x * 2. - 1.); gl_FragColor = vec4(vec3(1.,.6,.3) * s * s * pow(max(1. - at.y, 0.), 1.6) * .3, 1.);${FINISH} }`,
  });
  const crate = new THREE.BoxGeometry(0.34, 0.2, 0.24), wood = new THREE.MeshStandardMaterial({ color: '#6d5236', roughness: 0.8 });
  let on = null;

  // ---------- finding a street ----------
  // The first room with a free place. Everybody in it is heard within a moment, because nobody stays silent for long
  async function connect({ live, room, only }) {
    for (let n = 1; n <= (only ? 1 : STREETS); n++) {
      const seen = new Set();
      let state = null;
      const open = { room: only ? room : `${room}-${n}`, state: (now) => { state = now; if (on?.wire === wire) on.state = now; }, hear: (note) => { if (on?.arena) on.arena.hear(note); else if (Array.isArray(note?.m)) seen.add(note.m[0]); } };
      const wire = live.url === 'nearby' ? nearby(open) : realtime({ ...live, ...open });
      on.wire = wire;
      let left = 9;
      await night.until((step) => state === 'open' || state === 'refused' || state === 'lost' || (left -= step) < 0);
      if (state !== 'open') return 'Online play did not answer. Check your signal and try again.';
      await night.wait(1.4);
      if (seen.size < SEATS) return null;
      wire.close();
      on.wire = null;
    }
    return only ? 'That street is full right now.' : 'Every street is full right now. Try again in a minute.';
  }

  // ---------- everybody else ----------
  function make(one) {
    const fig = { id: one.id, s: one.s, bot: one.bot, at: { x: one.x, z: one.z }, last: { x: one.x, z: one.z, n: one.n, at: on.now }, way: { x: 0, z: 0 }, face: one.f, pace: 0, hot: 0 };
    if (one.s === 'z') zombie(fig, one);
    else if (one.bot) {
      fig.body = new Body(TOWN[one.look % TOWN.length]);
      scene.add(fig.body.root);
    } else survivor(fig, one);
    on.figures.set(one.id, fig);
    return fig;
  }
  const tagOf = (one, words) => ({ name: one.name, words, face: one.face, frame: one.frame, who: one.who });
  function zombie(fig, one) {
    fig.z = night.spawn(Math.floor(one.look ?? one.id.charCodeAt(0)), one.bot ? null : tagOf(one, 'One of the dead'));
    Object.assign(fig.z, { remote: one.id, free: true, awake: true, at: fig.at, facing: one.f });
  }
  // a player among the living: their own survivor, once it has arrived
  function survivor(fig, one) {
    void Hero.load(one.who).then((hero) => {
      if (on?.figures.get(one.id) !== fig) return hero.drop();
      fig.hero = hero;
      hero.carry(night.gun(), 'pistol');
      hero.face(one.f);
      fig.tag = night.nameTag({ ...tagOf(one, 'One of the living'), alive: true });
      const size = hero.root.scale.x;
      fig.tag.position.y = (hero.body.model.tall + 0.26) / size;
      fig.tag.scale.multiplyScalar(1 / size);
      hero.root.add(fig.tag);
      scene.add(hero.root);
    }).catch(() => { /* seen the next time they turn */ });
  }
  function unmake(fig, lying) {
    on.figures.delete(fig.id);
    if (fig.z && lying) fig.z.remote = null;
    else if (fig.z) night.take(fig.z);
    if (fig.tag) {
      fig.tag.material.map.dispose();
      fig.tag.material.dispose();
    }
    fig.hero?.drop();
    if (fig.body) {
      scene.remove(fig.body.root);
      fig.body.drop();
    }
  }

  // Between two notes they go on the way they were going, and small corrections are walked, not jumped
  function move(fig, one, step) {
    const { last } = fig, gap = on.now - last.at;
    if (one.x !== last.x || one.z !== last.z) {
      const time = Math.max(0.05, Math.min(1.3, gap));
      fig.way = { x: (one.x - last.x) / time, z: (one.z - last.z) / time };
      Object.assign(last, { x: one.x, z: one.z, at: on.now });
    } else if (gap > 0.45) fig.way = { x: 0, z: 0 };
    const own = on.arena.hosting && one.bot, ahead = own ? 0 : Math.min(0.3, on.now - last.at);
    const to = { x: one.x + fig.way.x * ahead, z: one.z + fig.way.z * ahead }, was = { ...fig.at }, ease = own || between(to, fig.at) > 4 ? 1 : smooth(step, 9);
    fig.at.x += (to.x - fig.at.x) * ease;
    fig.at.z += (to.z - fig.at.z) * ease;
    fig.face += turned(one.f - fig.face) * smooth(step, 10);
    const dx = fig.at.x - was.x, dz = fig.at.z - was.z;
    fig.pace += (Math.min(4, Math.hypot(dx, dz) / Math.max(step, 0.001)) - fig.pace) * smooth(step, 8);
    if (fig.pace > 0.3) fig.heading = Math.atan2(dx, dz);
    // a shot, or a bite
    fig.hot = Math.max(0, fig.hot - step);
    if (one.n !== last.n) {
      last.n = one.n;
      fig.hot = 1.2;
      const near = Math.max(0.12, 1 - between(fig.at, on.arena.me) / 22);
      if (fig.hero) {
        fig.hero.fire();
        if (near > 0.2) sound.shot('pistol');
      } else if (fig.z) {
        fig.z.body.play('attack', { rate: 1.9, from: 0.35, fade: 0.1 });
        fig.biting = 0.6;
      }
    }
  }
  function showLiving(fig, step) {
    const { hero, body } = fig, y = ground(fig.at);
    if (hero) {
      hero.place(fig.at.x, y, fig.at.z);
      hero.tick(step, { aim: fig.hot > 0 ? { yaw: fig.face, pitch: 0 } : null, walk: fig.pace > 0.3 ? { speed: Math.min(2.9, fig.pace), way: fig.heading } : null, facing: fig.face });
      fig.tag.material.opacity = Math.max(0, Math.min(1, (16 - between(fig.at, on.arena.me)) / 4));
    }
    if (!body) return;
    const f = body.woman ? 'F' : '';
    if (fig.pace > 1.6) body.play(`jog${f}`, { rate: fig.pace / 2.6, fade: 0.25 });
    else if (fig.pace > 0.25) body.play(`stroll${f}`, { rate: fig.pace / 1.4, fade: 0.25 });
    else body.play(`nervous${f}`, { fade: 0.3 });
    body.root.position.set(fig.at.x, y, fig.at.z);
    body.root.rotation.y = fig.face;
    body.tick(step);
  }
  function lurch(body, pace, fade = 0.25) {
    if (pace > 1.1) body.play('run', { rate: Math.max(0.55, pace / 2.7), fade });
    else if (pace > 0.15) body.play('walk', { rate: Math.max(0.7, pace / 0.6), fade });
    else body.play('idle', { rate: 0.7, fade: 0.4 });
  }
  function showDead(fig, step) {
    const { z } = fig, { me } = on.arena;
    fig.biting = Math.max(0, (fig.biting || 0) - step);
    if (!fig.biting && z.hit <= 0.05) lurch(z.body, fig.pace);
    z.facing = fig.face;
    z.body.root.position.set(fig.at.x, ground(fig.at), fig.at.z);
    z.body.root.rotation.y = fig.face;
    z.far = between(fig.at, me);
    z.angle = Math.atan2(fig.at.x - me.x, -(fig.at.z - me.z));
  }
  function showAll(step) {
    // whoever is behind another door is out of sight
    const all = on.arena.others().filter((one) => (one.r || 0) === on.arena.me.r), there = new Set(all.map((one) => one.id));
    for (const fig of [...on.figures.values()]) if (!there.has(fig.id)) unmake(fig);
    for (const one of all) {
      let fig = on.figures.get(one.id);
      // somebody turned, or came back
      if (fig && fig.s !== one.s) {
        unmake(fig);
        fig = null;
      }
      if (one.down) {
        if (fig?.z) {
          night.falls(fig.z);
          unmake(fig, true);
        }
        continue;
      }
      fig ||= make(one);
      move(fig, one, step);
      if (fig.z) showDead(fig, step);
      else showLiving(fig, step);
    }
  }

  // ---------- what lies about ----------
  function showCrates() {
    const { crates } = on.arena.state, there = new Set(crates.map((c) => c.id));
    for (const [id, root] of on.crates) if (!there.has(id)) {
      scene.remove(root);
      on.crates.delete(id);
    }
    for (const c of crates) {
      let root = on.crates.get(c.id);
      if (!root) {
        root = new THREE.Group();
        const box = new THREE.Mesh(crate, wood);
        box.position.y = 0.1;
        box.castShadow = true;
        root.add(box, new THREE.Mesh(beam, glow));
        root.position.set(c.x, ground(c), c.z);
        scene.add(root);
        on.crates.set(c.id, root);
      }
      root.children[1].rotation.y = Math.atan2(on.arena.me.x - c.x, on.arena.me.z - c.z);
      root.visible = !on.arena.me.r;
      root.children[1].visible = on.arena.me.s === 'h';
    }
  }

  // ---------- you ----------
  // the living hold the gun in night.js; the dead are a body of their own, seen from behind
  function become(side) {
    const { me } = on.arena;
    if (on.body) {
      scene.remove(on.body.root);
      on.body.drop();
      on.body = null;
    }
    on.stride = on.again = 0;
    offer(null);
    hud.act(null);
    if (side === 'z') {
      const mine = bodyOf(on.who, true);
      on.body = new Body(isLoaded(mine) ? mine : LOOKS.runner[0]);
      on.body.glow(night.eyes);
      on.body.play('idle', { rate: 0.7 });
      scene.add(on.body.root);
      me.f = view.yaw + Math.PI;
    }
    night.side(side);
    hud.health(100);
  }
  function step(time) {
    const { me, state } = on.arena, { stick } = walk, push = me.down || on.held > 0 ? 0 : Math.min(1, Math.hypot(stick.x, stick.y));
    on.held = Math.max(0, on.held - time);
    on.again = Math.max(0, on.again - time);
    me.p = 0;
    if (push > 0.08) {
      const s = Math.sin(view.yaw), c = Math.cos(view.yaw), fast = SPEED[me.s] * push * time, dx = stick.x * c + stick.y * s, dz = -stick.x * s + stick.y * c;
      me.x += dx * fast;
      me.z += dz * fast;
      slide(me, 0.3);
      me.p = SPEED[me.s] * push;
      if (me.s === 'z') me.f += turned(Math.atan2(dx, dz) - me.f) * smooth(time, 9);
      if ((on.stride += fast) > 0.78) {
        on.stride = 0;
        sound.step(push, underfoot(me));
      }
    }
    if (me.s === 'h') me.f = view.yaw + Math.PI;
    me.f = turned(me.f);
    walk.me.x = me.x;
    walk.me.z = me.z;
    walk.me.y += (ground(me) - 0.1 - walk.me.y) * smooth(time, 9);
    world.follow(me.x, me.z);
    if (on.body) {
      if (me.down) on.body.play('death', { rate: 1.4, fade: 0.12 });
      else if (!on.held) lurch(on.body, me.p);
      on.body.jaw = 0.14;
      on.body.root.position.set(me.x, ground(me), me.z);
      on.body.root.rotation.y = me.f;
      on.body.tick(time);
    }
    reach(state.phase === 'play' && !me.down);
  }
  // ---------- houses ----------
  function lightDoors() {
    on.doors = DOORS.map((door) => {
      const light = new THREE.Mesh(beam, glow);
      light.position.set(door.x, ground(door), door.z);
      scene.add(light);
      return light;
    });
  }
  // through a door, to either side of it. go: whether the player went, or was taken back to the street
  function pass(r, go = true) {
    const { me } = on.arena, door = DOORS[(r || me.r || on.house) - 1];
    if (on.find) scene.remove(on.find.root);
    on.find = null;
    on.house = me.r = r;
    on.within = 0;
    on.warned = false;
    const plan = r ? ROOMS[door.room] : null;
    enterRoom(plan);
    night.inside(r ? door.room : null, r % 3 !== 2);
    if (go) {
      sound.door();
      Object.assign(me, r ? { x: 0, z: plan.deep / 2 - 0.75 } : { x: door.x, z: door.z });
      const yaw = r ? 0 : door.out + Math.PI;
      Object.assign(view, { yaw, toYaw: yaw, pitch: -0.05, toPitch: -0.05 });
    }
    walk.me.y = ground(me) - 0.1;
    for (const light of on.doors) light.visible = !r;
    // one thing worth finding in every house, once a round for each player
    if (!r || me.s !== 'h' || on.searched.has(r)) return;
    const [, x, z] = plan.search[0], root = new THREE.Group(), box = new THREE.Mesh(crate, wood);
    box.position.y = 0.1;
    root.add(box, new THREE.Mesh(beam, glow));
    const at = slide({ x, z }, 0.3);
    root.position.set(at.x, 0, at.z);
    scene.add(root);
    on.find = { at, root, what: HOLDS[(r + on.arena.state.n) % HOLDS.length] };
  }
  function indoors(time) {
    const { me } = on.arena;
    if (!me.r) return;
    if (on.find && between(on.find.at, me) < 0.95) {
      scene.remove(on.find.root);
      on.searched.add(me.r);
      sound.take();
      night.gain(on.find.what);
      me.hp = night.health();
      on.find = null;
    }
    if (me.s !== 'h') return;
    on.within += time;
    if (on.within > GIVES && !on.warned) {
      on.warned = true;
      sound.boards(0);
      hud.line('', 'They heard you. The door is giving way.', 4);
    }
    if (on.within > GONE) pass(0);
  }
  // the door you stand at: which way it leads, or null
  function doorway() {
    const { me } = on.arena;
    if (me.r) return between(me, { x: 0, z: ROOMS[DOORS[me.r - 1].room].deep / 2 - 0.3 }) < 1.1 ? 0 : null;
    const i = DOORS.findIndex((door) => between(door, me) < STEP);
    return i < 0 ? null : i + 1;
  }
  function offer(label, use) {
    on.use = use;
    if (label !== on.label) hud.act((on.label = label), () => on.use?.());
  }
  // what is close enough to bite or to pick up, and where the arrow points
  function reach(able) {
    const { me, state } = on.arena, r = able ? doorway() : null, leads = r === null ? null : r ? 'Go in' : 'Go out';
    const point = (name, at) => hud.way(name, between(at, me), Math.atan2(at.x - me.x, -(at.z - me.z)) + view.yaw);
    const out = me.r && { x: 0, z: ROOMS[DOORS[me.r - 1].room].deep / 2 };
    if (me.s === 'h') {
      const [box] = me.r ? [] : state.crates.map((c) => [between(c, me), c]).sort((a, b) => a[0] - b[0]);
      if (able && out) point(on.find ? 'Something useful' : 'Way out', on.find?.at || out);
      else if (able && box) point('Supplies', box[1]);
      else hud.way(null);
      if (able && box?.[0] < 0.95 && on.arena.take(box[1].id)) {
        sound.take();
        night.gain(HOLDS[box[1].id % HOLDS.length]);
        me.hp = night.health();
      }
      return void offer(leads, () => pass(r));
    }
    // whoever hides in a house is looked for at its door
    const [prey] = on.arena.others().filter((one) => one.s === 'h').map((one) => {
      const here = (one.r || 0) === me.r, at = here ? on.figures.get(one.id)?.at || one : out || DOORS[one.r - 1];
      return { one, here, at, away: between(at, me) };
    }).sort((a, b) => b.here - a.here || a.away - b.away);
    if (prey && able) point(prey.here ? (prey.one.bot ? 'Somebody living' : prey.one.name) : out ? 'Way out' : 'Somebody in a house', prey.at);
    else hud.way(null);
    on.prey = able && prey?.here && prey.away < REACH && clear(me, prey.at) ? prey.one : null;
    if (on.prey) offer('Bite', bite);
    else offer(leads, () => pass(r));
  }
  function bite() {
    const { me } = on.arena;
    if (on.again || me.down || !on.prey) return;
    on.again = AGAIN;
    on.held = 0.45;
    me.n++;
    me.f = Math.atan2(on.prey.x - me.x, on.prey.z - me.z);
    on.body.play('attack', { rate: 1.9, from: 0.35, fade: 0.08 });
    sound.bite();
    navigator.vibrate?.(40);
    on.arena.strike(on.prey.id, BITE);
  }

  // ---------- one visit ----------
  const RESULTS = { h: ['The living held out.', 'You are still breathing.', 'They got through without you.'], z: ['Nobody is left alive.', 'You brought the last of them over.', 'Everybody turned.'] };
  const events = (told) => ({
    round() {
      on.points = 0;
      on.searched.clear();
      night.refill();
      Object.assign(view, { yaw: 0, toYaw: 0, pitch: -0.08, toPitch: -0.08 });
      become(on.arena.me.s);
      sound.bell();
      hud.line('', on.arena.me.s === 'h' ? 'Stay alive until the clock runs out. Boxes hold rounds, bandages and grenades.' : 'Bite the living before the clock runs out. Whoever you bite enough joins you.', 5);
    },
    hurt(amount, from) {
      const { me } = on.arena, who = on.figures.get(from)?.at || me;
      if (me.s === 'h') return void night.hurt(amount, who, Math.max(0, me.hp));
      hud.health(Math.max(0, Math.round((me.hp / HITS) * 100)), who.x < me.x ? -1 : 1);
      if (me.hp > 0) {
        on.held = 0.3;
        on.body.play('hit', { rate: 2, from: 0.1, fade: 0.06 });
      }
      navigator.vibrate?.(50);
    },
    turned() {
      sound.turned();
      hud.turned(true);
      on.flash = on.now + 1.3;
      become('z');
      hud.line('', 'You turned. Now you hunt with them.', 3.5);
    },
    fell: () => hud.line('', 'Down. You get up again in a moment.', 3.5),
    rose() {
      hud.health(100);
      on.held = 0;
    },
    scored(what) {
      on.points += what === 'turned' ? 50 : 10;
      hud.score(on.points);
      if (what === 'turned') hud.line('', 'One more of us.', 2);
    },
    over(won) {
      const { me } = on.arena, [heading, good, bad] = RESULTS[won], mine = won === me.s && (won === 'h' || me.side === 'z');
      if (won === 'h' && me.s === 'h') on.points += 50;
      hud.score(on.points);
      offer(null);
      hud.line(heading, `${mine ? good : bad} ${on.points} points. The next round starts in a moment.`, 8);
      if (won === 'h') sound.cured();
      else sound.groan(0, 1);
      on.rounds++;
      on.best = Math.max(on.best, on.points);
      told({ won, points: on.points });
    },
  });

  // me: { id, name, who, face, frame, side }. told: called after each round. Resolves with why it ended, or is stopped
  async function run({ live, room, only, me, told }) {
    on = { now: 0, seen: Date.now(), figures: new Map(), crates: new Map(), arena: null, wire: null, who: me.who, points: 0, rounds: 0, best: 0, held: 0, again: 0, stride: 0, body: null, flash: 0, house: 0, within: 0, find: null, doors: [], searched: new Set() };
    hud.dark(true);
    hud.line('', only ? 'Opening your street.' : 'Looking for a street with people on it.', 9);
    await loadCast([bodyOf(me.who, true)]).catch(() => { /* another body does */ });
    const problem = await connect({ live, room, only });
    if (problem) return { problem };
    on.arena = createArena({ me, place: PLACE, send: (note) => on?.wire?.send(note), on: events(told) });
    await night.until(() => on.arena.state.phase !== 'wait');
    lightDoors();
    hud.dark(false);
    await night.until(() => on.state === 'lost');
    return { problem: 'The connection was lost. Check your signal and try again.', rounds: on.rounds, best: on.best };
  }

  function clearUp() {
    if (!on) return;
    on.arena?.bye();
    on.wire?.close();
    for (const fig of [...on.figures.values()]) unmake(fig);
    for (const root of [...on.crates.values(), ...on.doors]) scene.remove(root);
    if (on.find) scene.remove(on.find.root);
    if (on.house) {
      enterRoom(null);
      night.inside(null);
    }
    if (on.body) {
      scene.remove(on.body.root);
      on.body.drop();
    }
    on = null;
    Object.assign(walk.me, { x: 0, z: 0, y: 0 });
  }

  return {
    run, clearUp,
    tick(time) {
      if (!on?.arena) return;
      // rounds go by real time: a phone that was asleep listens first
      const real = Date.now(), slept = real - on.seen > 2500;
      on.seen = real;
      if (slept) on.arena.woke();
      on.now += time;
      // the computer's players are always out in the street, wherever this phone's own player is
      if (on.house) enterRoom(null);
      on.arena.tick(time);
      if (on.house && !on.arena.me.r) pass(0, false);
      else if (on.house) enterRoom(ROOMS[DOORS[on.house - 1].room]);
      const { state, me, count } = on.arena;
      if (state.phase === 'wait') return;
      step(time);
      indoors(time);
      showAll(time);
      for (const light of on.doors) light.rotation.y = Math.atan2(me.x - light.position.x, me.z - light.position.z);
      showCrates();
      if (on.flash && on.now > on.flash) hud.turned(Boolean((on.flash = 0)));
      hud.match({ left: state.phase === 'play' ? state.left : null, living: count('h'), dead: count('z'), side: me.s });
    },
    camera(cam, time) { over(cam, time, { me: on.arena.me, now: on.now, far: 3, sway: 0.4 }); },
    // your round found one of the dead
    struck: (z, amount) => on?.arena.strike(z.remote, amount),
    fired() { if (on?.arena) on.arena.me.n++; },
    get on() { return Boolean(on?.arena) && on.arena.state.phase !== 'wait'; },
    get dead() { return Boolean(on?.body); },
    get room() { return on.house ? ROOMS[DOORS[on.house - 1].room] : null; },
    // the radar shows your own side always, and the other side as red or as something warm
    marks() {
      const { me, state } = on.arena, here = me.r || 0;
      const people = on.arena.others().filter((one) => !one.down && (one.r || 0) === here).map((one) => ({ x: one.x, z: one.z, kind: one.s === 'h' ? 'alive' : me.s === 'h' ? 'awake' : 'dead' }));
      const doors = here ? [{ x: 0, z: ROOMS[DOORS[here - 1].room].deep / 2, kind: 'door' }] : DOORS.map((d) => ({ x: d.x, z: d.z, kind: 'door' }));
      return [...people, ...doors, ...(me.s === 'h' && !here ? state.crates.map((c) => ({ x: c.x, z: c.z, kind: 'loot' })) : [])];
    },
    // nobody shoots between rounds
    get resting() { return Boolean(on) && on.arena?.state.phase !== 'play'; },
    state: () => on && { rounds: on.rounds, best: on.best, points: on.points, hosting: on.arena?.hosting, peers: on.arena?.peers, me: on.arena && { ...on.arena.me }, ...(on.arena && structuredClone(on.arena.state)), others: on.arena?.others().map(({ id, s, x, z, hp, name, down }) => ({ id, s, x, z, hp, name, down })), label: on.label },
    to(x, z) { if (on?.arena) Object.assign(on.arena.me, slide({ x, z }, 0.3)); },
    ROUND,
  };
}
