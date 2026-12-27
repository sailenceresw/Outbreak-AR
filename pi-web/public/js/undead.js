// The walk after you fall, seen from behind your own shoulder: you are the one in the street now.
// The living carry torches and shoot what they see. The dead leave you alone.
import * as THREE from 'three';
import { Body, LOOKS } from './models.js';
import { FINISH } from './surface.js';
import { sound } from './sound.js';
import { ARRIVE, clear, ground, isFree, reach, slide } from './town.js';
import { ENDS, LEFT, NEED, bite, endOf, fade, newSelf, remember, said, sees, shot, slips } from './afterwards.js';

const SPEED = 1.75,
  HOME = { x: 0, z: -2.75 },
  LIVING = ['town1', 'town2', 'town4', 'suraj'];
const between = (a, b) => Math.hypot(a.x - b.x, a.z - b.z);
const clamp = (v, low, high) => Math.max(low, Math.min(high, v));
const round = (a) => Math.atan2(Math.sin(a), Math.cos(a));

export function createUndead({ scene, view, hud, world, night, stick }) {
  let on = null,
    now = 0;
  const eye = new THREE.Vector3(),
    aim = new THREE.Vector3();
  // the light somebody carries, drawn as a cone: it turns from yellow to red when it has found you
  const coneShape = new THREE.ConeGeometry(1.9, 6.4, 20, 1, true).translate(0, -3.2, 0).rotateX(-Math.PI / 2);
  const coneLook = () => new THREE.ShaderMaterial({
    transparent: true, depthWrite: false, side: THREE.DoubleSide, blending: THREE.AdditiveBlending,
    uniforms: { angry: { value: 0 } },
    vertexShader: 'varying float far, near; void main(){ far = clamp(position.z / 6.4, 0., 1.); vec4 p = modelViewMatrix * vec4(position,1.); near = smoothstep(.8, 4., -p.z); gl_Position = projectionMatrix * p; }',
    fragmentShader: `varying float far, near; uniform float angry; void main(){ gl_FragColor = vec4(mix(vec3(1.,.82,.5), vec3(1.,.16,.06), angry) * pow(max(1. - far, 0.), 1.7) * near * (.2 + angry * .08), 1.);${FINISH} }`,
  });
  // warmth, felt through walls
  const heatShape = new THREE.PlaneGeometry(1.5, 2.3);
  const heatLook = new THREE.ShaderMaterial({
    transparent: true, depthWrite: false, depthTest: false, blending: THREE.AdditiveBlending, uniforms: { beat: { value: 0 } },
    vertexShader: 'varying vec2 at; void main(){ at = uv * 2. - 1.; gl_Position = projectionMatrix * modelViewMatrix * vec4(position,1.); }',
    fragmentShader: `varying vec2 at; uniform float beat; void main(){ float d = max(0., 1. - length(at)); gl_FragColor = vec4(vec3(1.,.2,.07) * d * d * (.22 + beat * .4), 1.);${FINISH} }`,
  });
  const beamShape = new THREE.PlaneGeometry(0.6, 2.2).translate(0, 1.1, 0);
  const beamLook = new THREE.ShaderMaterial({
    transparent: true, depthWrite: false, side: THREE.DoubleSide, blending: THREE.AdditiveBlending, uniforms: { time: { value: 0 } },
    vertexShader: 'varying vec2 at; void main(){ at = uv; gl_Position = projectionMatrix * modelViewMatrix * vec4(position,1.); }',
    fragmentShader: `varying vec2 at; uniform float time; void main(){ float s = 1. - abs(at.x * 2. - 1.); gl_FragColor = vec4(vec3(.55,.8,1.) * s * s * pow(max(1. - at.y, 0.), 1.5) * (.5 + sin(time * 2.2) * .14), 1.);${FINISH} }`,
  });

  const somewhere = (from, low) => {
    for (let i = 0; i < 30; i++) {
      const p = { x: THREE.MathUtils.lerp(reach().left, reach().right, Math.random()), z: THREE.MathUtils.lerp(-15.5, -4, Math.random()) };
      if (isFree(p, 0.4) && between(p, from) > low) return p;
    }
    return { x: 0, z: -11 };
  };
  function put(who, at, face = 0) {
    const body = new Body(who);
    body.root.position.set(at.x, ground(at), at.z);
    body.root.rotation.y = face;
    scene.add(body.root);
    return body;
  }
  function person(who, at) {
    const p = { at: { ...at }, body: put(who, at), face: Math.random() * 6, goal: null, bored: 0, noticed: 0, fireAt: 0, woman: who !== 'town4' && who !== 'suraj' };
    p.cone = new THREE.Mesh(coneShape, coneLook());
    p.heat = new THREE.Mesh(heatShape, heatLook);
    scene.add(p.cone, p.heat);
    p.body.play('walk', { rate: 1.15 });
    on.living.push(p);
    return p;
  }
  function gone(p) {
    scene.remove(p.cone, p.heat);
    p.cone.material.dispose();
  }
  // the others: they wander, and never look at you
  function other(who, at) {
    const z = { at: { ...at }, body: put(who, at, Math.random() * 6), face: 0, goal: null, bored: 0 };
    z.body.glow(night.eyes);
    z.body.play('walk', { from: Math.random() * 3 });
    on.others.push(z);
  }

  function go(b, to, speed, time) {
    const turn = round(Math.atan2(to.x - b.at.x, to.z - b.at.z) - b.face);
    b.face += turn * Math.min(1, time * 3);
    // slower while it turns, so nobody slides sideways
    const pace = speed * time * clamp(1.2 - Math.abs(turn), 0.1, 1);
    b.at.x += Math.sin(b.face) * pace;
    b.at.z += Math.cos(b.face) * pace;
    slide(b.at, 0.3);
    b.body.root.position.set(b.at.x, ground(b.at), b.at.z);
    b.body.root.rotation.y = b.face;
  }
  function wander(b, speed, time) {
    if (!b.goal || between(b.at, b.goal) < 0.8 || now > b.bored) {
      b.goal = somewhere(b.at, 4);
      b.bored = now + 11;
    }
    go(b, b.goal, speed, time);
  }

  function watchful(p, time) {
    const away = between(p.at, on.me), towards = Math.atan2(on.me.x - p.at.x, on.me.z - p.at.z);
    const seen = !on.quiet && sees({ away, off: round(towards - p.face), open: clear(p.at, on.me) });
    p.noticed = clamp(p.noticed + (seen ? time * (away < 4 ? 1.9 : 1.1) : -time * 0.45), 0, 1.4);
    p.cone.material.uniforms.angry.value = clamp(p.noticed, 0, 1);
    if (p.noticed > 0.25 && !p.calling) {
      p.calling = true;
      hud.line('', ['“Who’s there?”', '“Hello? Knock if you’re you.”', '“Stop. Stop there.”'][on.calls++ % 3], 2);
    }
    if (p.noticed < 0.05) p.calling = false;
    if (p.noticed >= 1) {
      // stands, holds the torch on you, and fires until you are out of the light
      if (p.mood !== 'aim') {
        p.mood = 'aim';
        p.fireAt = now + 0.55;
        p.body.play(p.woman ? 'nervousF' : 'nervous', { fade: 0.3 });
      }
      p.face += round(towards - p.face) * Math.min(1, time * 5);
      p.body.root.rotation.y = p.face;
      if (seen && now > p.fireAt) {
        p.fireAt = now + 1.25;
        night.shotFrom(p.at, away);
        shot(on.self, away);
        hud.health(Math.round(on.self.body * 100), on.me.x < p.at.x ? 1 : -1);
        on.body.play('hit', { rate: 2, from: 0.1, fade: 0.08 });
        on.gait = null;
        on.stagger = 0.45;
      }
    } else if (p.noticed > 0.25) {
      p.face += round(towards - p.face) * Math.min(1, time * 2.4);
      p.body.root.rotation.y = p.face;
      if (p.mood !== 'look') p.body.play(p.woman ? 'nervousF' : 'nervous', { fade: 0.3 });
      p.mood = 'look';
    } else {
      if (p.mood !== 'walk') p.body.play('walk', { rate: 1.15, fade: 0.4 });
      p.mood = 'walk';
      wander(p, 0.85, time);
    }
    p.cone.position.set(p.at.x + Math.sin(p.face) * 0.25, ground(p.at) + 1.25, p.at.z + Math.cos(p.face) * 0.25);
    p.cone.rotation.set(0.1, p.face, 0, 'YXZ');
    p.heat.position.set(p.at.x, ground(p.at) + 0.95, p.at.z);
    p.heat.quaternion.copy(view.quaternion);
    p.body.tick(time);
    return away;
  }

  async function take(p) {
    on.quiet = true;
    hud.act(null);
    on.living = on.living.filter((x) => x !== p);
    gone(p);
    on.face = Math.atan2(p.at.x - on.me.x, p.at.z - on.me.z);
    on.body.play('neck', { rate: 1.6, fade: 0.2 });
    on.gait = null;
    p.body.root.rotation.y = on.face;
    p.body.play('dying', { rate: 1.1, fade: 0.25 });
    on.down.push({ ...p, at: { ...p.at }, rise: now + 6 });
    sound.bite();
    navigator.vibrate?.(90);
    await night.wait(1.5);
    bite(on.self);
    hud.health(Math.round(on.self.body * 100));
    hud.mind(on.self.mind);
    void speak(said(on.self.bites > 1 ? 'again' : 'first'));
    await night.wait(0.6);
    on.quiet = false;
    // somebody else always comes to look
    person(LIVING[Math.floor(Math.random() * LIVING.length)], somewhere(on.me, 10));
  }

  async function speak(words, who = '') {
    const mine = (on.speech = {});
    const long = await sound.say('', words);
    if (on?.speech !== mine) return;
    const seconds = Math.max(long + 0.3, long ? 0 : 1.7 + words.length * 0.05);
    hud.line(who, words, seconds);
    await night.wait(seconds);
  }

  function lay({ x, z, ...thing }) {
    const beam = new THREE.Mesh(beamShape, beamLook);
    beam.position.set(x, ground({ x, z }), z);
    scene.add(beam);
    on.things.push({ ...thing, at: { x, z }, beam });
  }
  function pick(thing) {
    scene.remove(thing.beam);
    on.things = on.things.filter((t) => t !== thing);
    remember(on.self);
    hud.mind(on.self.mind);
    sound.take();
    void speak(thing.words, thing.name).then(() => {
      if (!on || on.self.found < NEED || on.homeward) return;
      on.homeward = true;
      void speak(said('home')).catch(() => {});
    }).catch(() => {});
  }

  // the end of it: your own door, and your own hand
  async function knock() {
    on.quiet = true;
    hud.act(null);
    hud.way(null);
    on.face = 0;
    on.homely = true;
    // the camera comes round behind you, facing the door
    view.turn.toYaw = view.turn.yaw + round(Math.PI - view.turn.yaw);
    view.turn.toPitch = -0.08;
    on.body.play('still', { rate: 0.4, fade: 0.4 });
    on.gait = null;
    await speak(said('door'));
    let count = 0, last = now;
    const strike = () => {
      count++;
      last = now;
      sound.knock();
      navigator.vibrate?.(30);
      hud.knocked(count);
      on.body.play('knock', { rate: 2.6, from: 1.1, fade: 0.1 });
    };
    hud.act('Knock', () => {
      if (now - last < 0.28 && count) return;
      strike();
      // the less there is of you, the less your hand listens
      if (Math.random() < slips(on.self)) {
        on.slip = now + 0.34;
        on.slipped = true;
      }
    });
    await night.until(() => {
      if (on.slip && now > on.slip) {
        on.slip = 0;
        strike();
      }
      return count > 7 || (count > 0 && now - last > 1.7);
    });
    hud.act(null);
    hud.knocked(0);
    if (on.slipped && count !== 3) await speak(said('slip'));
    return endOf(on.self, count);
  }

  // ---------- one walk ----------
  // seed: which things lie where. Resolves with how it ended.
  async function run({ look = 0, names = [], who }) {
    on = { me: { x: 0.4, z: -4.6 }, face: Math.PI, self: newSelf(), living: [], others: [], down: [], things: [], calls: 0, gait: null, stagger: 0, quiet: false };
    on.body = put(who || LOOKS.runner[look % LOOKS.runner.length], on.me, on.face);
    on.body.glow(night.eyes);
    on.body.play('idle', { rate: 0.6 });
    Object.assign(view.turn, { yaw: 0, toYaw: 0, pitch: -0.12, toPitch: -0.12 });
    [...LEFT].sort(() => Math.random() - 0.5).slice(0, NEED + 1).forEach(lay);
    for (let i = 0; i < 3; i++) person(LIVING[i], somewhere(on.me, 7.5));
    for (const [i, at] of [...ARRIVE].sort(() => Math.random() - 0.5).slice(0, 5).entries()) other(LOOKS.walker[(i + look) % LOOKS.walker.length], at);
    sound.ready([...LEFT.map((l) => l.words), ...['first', 'again', 'home', 'door', 'slip'].map(said)].map((words) => ['', words]));
    hud.health(100);
    hud.mind(on.self.mind);
    hud.goal('Find what is yours, 0 of 3');
    hud.line('', names.length ? `Left thumb walks. Stay out of the torches. ${names[0]} is out here too.` : 'Left thumb walks. Stay out of the torches.', 5);
    let end = null;
    await night.until(() => (end = endOf(on.self)) || on.arrived);
    if (!end) {
      const asked = knock();
      end = await asked;
    }
    if (end === 'shot') {
      on.quiet = true;
      hud.act(null);
      on.body.play('death', { rate: 1.1, fade: 0.15 });
      on.gait = null;
      await night.wait(2);
    } else await night.wait(0.8);
    return { end, ...on.self, ...ENDS[end] };
  }

  function tick(time) {
    if (!on) return;
    now += time;
    beamLook.uniforms.time.value = now;
    heatLook.uniforms.beat.value = Math.max(0, Math.sin(now * 7)) ** 6 + 0.6 * Math.max(0, Math.sin(now * 7 - 0.9)) ** 6;
    let warm = 99, prey = null;
    for (const p of on.living) {
      const away = watchful(p, time);
      if (away < warm) [warm, prey] = [away, p];
    }
    for (const z of on.others) {
      wander(z, 0.36, time);
      z.body.jaw = 0.2;
      z.body.tick(time);
    }
    // whoever you bit gets up too
    for (const d of on.down) {
      d.body.tick(time);
      if (d.rise && now > d.rise && on.others.length < 9) {
        d.rise = 0;
        d.body.glow(night.eyes);
        d.body.play('walk', { fade: 0.9 });
        on.others.push({ at: d.at, body: d.body, face: d.body.root.rotation.y, goal: null, bored: 0 });
        d.up = true;
      }
    }
    on.down = on.down.filter((d) => !d.up);

    const { me, self } = on, push = on.quiet ? 0 : Math.min(1, Math.hypot(stick.x, stick.y));
    on.stagger = Math.max(0, on.stagger - time);
    if (!on.quiet) fade(self, time, clamp((3.2 - warm) / 3.2, 0, 1));
    if (push > 0.08 && !on.stagger) {
      const s = Math.sin(view.turn.yaw), c = Math.cos(view.turn.yaw), fast = SPEED * push * time;
      let dx = stick.x * c + stick.y * s, dz = -stick.x * s + stick.y * c;
      // hunger leans towards the nearest warm thing
      if (prey && warm < 4 && self.mind < 0.6) {
        const pull = (0.6 - self.mind) * 0.9;
        dx += ((prey.at.x - me.x) / warm) * pull;
        dz += ((prey.at.z - me.z) / warm) * pull;
      }
      me.x += dx * fast;
      me.z += dz * fast;
      slide(me, 0.3);
      on.face += round(Math.atan2(dx, dz) - on.face) * Math.min(1, time * 7);
      if (on.gait !== 'walk' && (on.gait || on.body.over || on.body.clip === 'idle' || on.body.clip === 'still')) on.body.play('walk', { fade: 0.3 });
      on.gait = 'walk';
      on.body.rate = 0.9 + push * 0.9;
      on.stride = (on.stride || 0) + fast;
      if (on.stride > 0.7) {
        on.stride = 0;
        sound.step(push * 0.7, ground(me) === 0.12 ? 'wood' : ground(me) ? 'grass' : 'road');
      }
    } else if (!on.quiet && !on.stagger && on.gait !== 'stand') {
      on.gait = 'stand';
      on.body.play('idle', { rate: 0.7, fade: 0.4 });
    }
    on.body.root.position.set(me.x, ground(me), me.z);
    on.body.root.rotation.y = on.face;
    on.body.jaw = 0.12 + Math.sin(now * 2.1) * 0.05;
    on.body.tick(time);
    hud.mind(self.mind);
    for (const t of on.things) t.beam.rotation.y = Math.atan2(view.position.x - t.at.x, view.position.z - t.at.z);

    // what the button does, and where the arrow points
    if (on.quiet) return;
    const thing = [...on.things].sort((a, b) => between(a.at, me) - between(b.at, me))[0];
    const goal = on.homeward || self.found >= NEED ? { ...HOME, name: 'Your door' } : { ...thing.at, name: 'Something of yours' };
    hud.goal(self.found >= NEED ? 'Go home and knock' : `Find what is yours, ${self.found} of ${NEED}`);
    hud.way(goal.name, between(goal, me), Math.atan2(goal.x - me.x, -(goal.z - me.z)) + view.turn.yaw);
    const near = self.found < NEED && between(thing.at, me) < 1.6 ? ['Remember', () => pick(thing)]
      : self.found >= NEED && between(HOME, me) < 1.7 ? ['Lift your hand', () => { on.arrived = true; }]
        : prey && warm < 1.75 ? ['Bite', () => void take(prey).catch(() => {})] : null;
    if (near?.[0] !== on.label) {
      on.label = near?.[0];
      hud.act(on.label || null, near?.[1]);
    } else if (near) on.use = near[1];
  }

  // over the shoulder, closer when there is a wall behind you
  function camera(cam, time) {
    const { me } = on, yaw = view.turn.yaw, high = ground(me) + 1.62;
    let back = on.homely ? 2.1 : 3;
    const p = { x: 0, z: 0 };
    for (let far = 0.5; far <= back; far += 0.2) {
      p.x = me.x + Math.sin(yaw) * far;
      p.z = me.z + Math.cos(yaw) * far;
      if (!clear(me, p) || Math.hypot(p.x, p.z) < 1.7) {
        back = Math.max(0.75, far - 0.3);
        break;
      }
    }
    // in at once, so it never ends up inside a wall, and out again slowly
    on.back = back < (on.back ?? back) ? back : (on.back ?? back) + (back - (on.back ?? back)) * Math.min(1, time * 3);
    const side = 0.3, pitch = view.turn.pitch;
    eye.set(me.x + Math.sin(yaw) * on.back + Math.cos(yaw) * side, high + 0.12 - Math.sin(pitch) * on.back, me.z + Math.cos(yaw) * on.back - Math.sin(yaw) * side);
    // a dragging step sways the picture
    eye.y += Math.sin(now * 2.2) * 0.012;
    cam.position.copy(eye);
    aim.set(me.x - Math.sin(yaw) * 3 + Math.cos(yaw) * side * 0.6, high - 0.2 + Math.sin(pitch) * 3, me.z - Math.cos(yaw) * 3 - Math.sin(yaw) * side * 0.6);
    cam.lookAt(aim);
    cam.rotateZ(Math.sin(now * 0.7) * 0.02 * (1.2 - on.self.mind));
    world.follow(me.x, me.z);
  }

  function clearUp() {
    if (!on) return;
    for (const p of on.living) {
      gone(p);
      scene.remove(p.body.root);
      p.body.drop();
    }
    for (const b of [...on.others, ...on.down, { body: on.body }]) {
      scene.remove(b.body.root);
      b.body.drop();
    }
    for (const t of on.things) scene.remove(t.beam);
    on = null;
  }

  return {
    run, tick, camera, clearUp,
    get on() { return Boolean(on); },
    get mind() { return on?.self.mind ?? 1; },
    // for the tests
    state: () => on && { me: { ...on.me }, self: { ...on.self }, label: on.label, things: on.things.map((t) => t.at), living: on.living.map((p) => ({ ...p.at, noticed: p.noticed })), quiet: on.quiet },
    to(x, z) { Object.assign(on.me, slide({ x, z }, 0.3)); },
  };
}
