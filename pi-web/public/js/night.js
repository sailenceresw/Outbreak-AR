// One night at the door, from midnight to dawn. Runs the fight, the knocks, the quiet hour and both endings.
import * as THREE from 'three';
import { HOURS, KINDS, KNOCK_AFTER, QUIET_AFTER, STORY_NAMES, buildNight, buildVisitors, dice, scoreOf } from './rules.js';
import { bodyMaterial, buildFigure, fall, pose, stand } from './figures.js';
import { buildGun } from './gun.js';
import { buildWorld } from './world.js';
import { sound } from './sound.js';

const EYE_HEIGHT = 1.62, RAIL = 1.85, MAGAZINE = 12, RELOAD_SECONDS = 1.15;
const TURN_LIMIT = 1.12;
class Stopped extends Error {}

const clamp = (v, low, high) => Math.max(low, Math.min(high, v));

export function createStage(canvas, hud) {
  const renderer = new THREE.WebGLRenderer({ canvas, antialias: true, powerPreference: 'high-performance' });
  renderer.toneMapping = THREE.ACESFilmicToneMapping;
  renderer.toneMappingExposure = 1.3;
  renderer.shadowMap.enabled = true;
  const scene = new THREE.Scene();
  const camera = new THREE.PerspectiveCamera(62, 1, 0.04, 90);
  camera.rotation.order = 'YXZ';
  scene.add(camera);
  const world = buildWorld(scene);
  const material = bodyMaterial();

  const torch = new THREE.SpotLight('#ffe6c0', 44, 34, 0.44, 0.75, 1.15);
  torch.castShadow = true;
  torch.shadow.mapSize.set(512, 512);
  torch.shadow.camera.near = 0.6;
  torch.shadow.bias = -0.002;
  torch.position.set(0.42, 0.2, 0.1);
  camera.add(torch, torch.target);
  const near = new THREE.PointLight('#ffdcb0', 0.6, 5, 1.4);
  camera.add(near);
  const muzzle = new THREE.PointLight('#ffb35c', 0, 14, 1.5);
  muzzle.position.set(0, -0.05, -0.7);
  camera.add(muzzle);
  const porchLight = new THREE.SpotLight('#ffd9ab', 0, 5, 0.7, 0.9, 1);
  porchLight.position.set(0.75, 2.15, -0.1);
  porchLight.target.position.set(0, 1.5, -1.15);
  porchLight.castShadow = true;
  porchLight.shadow.mapSize.set(512, 512);
  porchLight.shadow.bias = -0.002;
  scene.add(porchLight, porchLight.target);
  const gun = buildGun();
  camera.add(gun.root);

  // blood, breath and dust share one pool of soft dots
  const DOTS = 260;
  const dots = { at: new Float32Array(DOTS * 3), tint: new Float32Array(DOTS * 4), size: new Float32Array(DOTS), life: [], next: 0 };
  for (let i = 0; i < DOTS; i++) dots.life.push(null);
  const dotShape = new THREE.BufferGeometry();
  dotShape.setAttribute('position', new THREE.BufferAttribute(dots.at, 3));
  dotShape.setAttribute('tint', new THREE.BufferAttribute(dots.tint, 4));
  dotShape.setAttribute('size', new THREE.BufferAttribute(dots.size, 1));
  const dotCloud = new THREE.Points(dotShape, new THREE.ShaderMaterial({
    transparent: true, depthWrite: false, uniforms: { scale: { value: 500 } },
    vertexShader: 'attribute vec4 tint; attribute float size; uniform float scale; varying vec4 c; void main(){ c = tint; vec4 p = modelViewMatrix * vec4(position,1.); gl_PointSize = size * scale / max(.2,-p.z); gl_Position = projectionMatrix * p; }',
    fragmentShader: 'varying vec4 c; void main(){ float d = length(gl_PointCoord - .5) * 2.; gl_FragColor = vec4(c.rgb, c.a * smoothstep(1., .2, d)); }',
  }));
  dotCloud.frustumCulled = false;
  scene.add(dotCloud);
  function dot(where, speed, size, seconds, colour, alpha, weight = 7, grow = 0) {
    dots.life[dots.next] = { p: where.clone(), v: speed, size, seconds, left: seconds, colour, alpha, weight, grow };
    dots.next = (dots.next + 1) % DOTS;
  }
  function moveDots(step) {
    dots.life.forEach((d, i) => {
      if (!d) return;
      d.left -= step;
      d.v.y -= d.weight * step;
      d.p.addScaledVector(d.v, step);
      if (d.weight && d.p.y < 0.03) { d.p.y = 0.03; d.v.set(0, 0, 0); }
      const fade = Math.max(0, d.left / d.seconds);
      dots.at.set([d.p.x, d.p.y, d.p.z], i * 3);
      dots.tint.set([...d.colour, d.alpha * Math.min(1, fade * 2)], i * 4);
      dots.size[i] = fade > 0 ? d.size + d.grow * (1 - fade) : 0;
      if (!fade) dots.life[i] = null;
    });
    for (const name of ['position', 'tint', 'size']) dotShape.attributes[name].needsUpdate = true;
  }
  const BLOOD = [0.2, 0.012, 0.008], MIST = [0.75, 0.8, 0.85];
  const spatter = (where, count, force) => {
    for (let i = 0; i < count; i++) dot(where, new THREE.Vector3((Math.random() - 0.5) * force, Math.random() * force * 0.7, (Math.random() - 0.65) * force), 0.02 + Math.random() * 0.05, 0.5 + Math.random() * 0.7, BLOOD, 0.95);
    dot(where, new THREE.Vector3(0, 0.1, -0.3), 0.2, 0.35, BLOOD, 0.5, 0, 0.35);
  };

  // ---------- the player ----------
  const view = { yaw: 0, pitch: -0.05, toYaw: 0, toPitch: -0.05, shake: 0, sink: 0, roll: 0 };
  const aim = new THREE.Vector2(), ray = new THREE.Raycaster();
  let mode = 'home', time = 0, dead = [], sleepers = [], run = null, frame = 0, last = 0, paused = false;
  let ammo = MAGAZINE, reload = -1, cooldown = 0, health = 100, heartAt = 0, quiet = null, visitor = null, dawning = -1, turning = -1;
  let dressed = 'fog';

  const wait = (seconds) => new Promise((resolve, reject) => sleepers.push({ left: seconds, resolve, reject }));
  const until = (test) => new Promise((resolve, reject) => sleepers.push({ test, resolve, reject }));
  const pan = (x, z) => clamp(Math.sin(Math.atan2(x, -z) + view.yaw) * 1.1, -1, 1);

  function clearDead() {
    for (const z of dead) remove(z.figure);
    dead = [];
  }
  function remove(figure) {
    scene.remove(figure.root);
    figure.root.traverse((m) => {
      if (m.isMesh && m.geometry.attributes.color) m.geometry.dispose();
      if (m.isSprite) { m.material.map.dispose(); m.material.dispose(); }
    });
    figure.eyeMaterial.dispose();
  }

  // a name over a fallen pioneer's head, with their last words when they are close
  function nameTag(name, words) {
    const c = document.createElement('canvas');
    c.width = 512;
    c.height = 128;
    const ink = c.getContext('2d');
    ink.textAlign = 'center';
    ink.shadowColor = '#000';
    ink.shadowBlur = 10;
    ink.fillStyle = '#f0e6d4';
    ink.font = '600 50px Oswald, sans-serif';
    ink.fillText(name, 256, 56, 490);
    ink.font = '500 32px "Barlow Condensed", sans-serif';
    ink.fillStyle = '#e39a7e';
    ink.fillText(words, 256, 104, 500);
    const tag = new THREE.Sprite(new THREE.SpriteMaterial({ map: new THREE.CanvasTexture(c), transparent: true, depthWrite: false, fog: false, opacity: 0 }));
    tag.material.map.colorSpace = THREE.SRGBColorSpace;
    tag.scale.set(1.05, 0.2625, 1);
    return tag;
  }

  function spawn({ kind, angle, look }, pioneer) {
    const figure = buildFigure({ look, kind, material });
    const far = kind === 'runner' ? 17 : kind === 'crawler' ? 11 : 14.5;
    const z = {
      figure, kind, counted: kind, pioneer, angle, far, hp: KINDS[kind].hp, hit: 0, beat: 0, attack: -1, down: -1, way: 1,
      groanAt: time + Math.random() * 3, speed: KINDS[kind].speed * (0.9 + (look % 100) / 500),
    };
    if (pioneer) {
      z.tag = nameTag(pioneer.name, pioneer.words);
      z.tag.position.y = 2.02;
      figure.root.add(z.tag);
      if (pioneer.id) run.met.set(pioneer.id, pioneer);
    }
    pose(figure, 0);
    place(z);
    scene.add(figure.root);
    dead.push(z);
    return z;
  }
  function place(z) {
    z.figure.root.position.set(Math.sin(z.angle) * z.far, 0, -Math.cos(z.angle) * z.far);
    z.figure.root.rotation.y = -z.angle;
  }

  function moveDead(z, step) {
    z.hit = Math.max(0, z.hit - step * 4);
    if (z.down >= 0) {
      z.down += step;
      fall(z.figure, z.down, z.way);
      if (z.tag) z.tag.material.opacity = Math.max(0, 1 - z.down * 1.5);
      if (z.down > 0.8) z.figure.eyeMaterial.color.multiplyScalar(0.9);
      if (z.down > 4) z.figure.root.position.y -= step * 0.25;
      if (z.down > 5.5) { remove(z.figure); z.gone = true; }
      return;
    }
    // hauls itself up on the rail
    if (z.kind === 'crawler' && z.far < 2.5) z.kind = z.figure.kind = 'walker';
    if (z.far > RAIL) {
      const move = z.speed * step * (1 - z.hit * 0.85);
      z.far = Math.max(RAIL, z.far - move);
      z.beat += move * (z.kind === 'runner' ? 2.7 : 3.4);
      for (const other of dead) {
        if (other === z || other.down >= 0 || Math.abs(other.far - z.far) > 0.8) continue;
        const gap = z.angle - other.angle, room = 0.55 / Math.max(z.far, 1.5);
        if (Math.abs(gap) < room) z.angle = clamp(z.angle + (gap >= 0 ? 1 : -1) * step * 0.35, -1.1, 1.1);
      }
      place(z);
    } else {
      z.beat += step * 2;
      z.attack = z.attack < 0 ? 0 : z.attack + step;
      if (z.attack > 1.45) {
        z.attack = 0;
        if (z.hit < 0.3) hurt(KINDS[z.counted].bite, pan(z.figure.root.position.x, z.figure.root.position.z));
      }
    }
    const reach = z.attack >= 0 ? clamp(z.attack - 0.7, 0, 0.75) / 0.75 : clamp(1.6 - z.far * 0.3, 0, 0.6);
    pose(z.figure, z.beat, { hit: z.hit, reach });
    if (z.attack >= 0) z.figure.hips.position.z = reach * 0.22;
    if (z.tag) z.tag.material.opacity = clamp((9 - z.far) / 3, 0, 1);
    if (time > z.groanAt) {
      z.groanAt = time + 2.4 + Math.random() * 4;
      sound.groan(pan(z.figure.root.position.x, z.figure.root.position.z), clamp(1 - z.far / 15, 0.08, 1), z.kind === 'brute' ? 1.7 : 1);
    }
  }

  function hurt(amount, from = 0) {
    if (health <= 0 || mode === 'over') return;
    health = Math.max(0, Math.round(health - amount));
    view.shake = 1;
    sound.bite();
    navigator.vibrate?.(health ? 70 : 300);
    hud.health(health, from);
  }

  // ---------- shooting ----------
  const spot = new THREE.Vector3(), chestAt = new THREE.Vector3(), line = new THREE.Line3(), close = new THREE.Vector3();
  function shoot(x, y) {
    if (mode !== 'fight' || cooldown > 0 || reload >= 0 || health <= 0) return;
    aim.set((x / innerWidth) * 2 - 1, 1 - (y / innerHeight) * 2);
    if (ammo < 1) return void startReload();
    ammo--;
    cooldown = 0.15;
    gun.fire();
    sound.shot();
    muzzle.intensity = 26;
    view.shake = Math.max(view.shake, 0.22);
    // the head follows the hand a little, so a tap near the edge also turns you
    turn(aim.x * -0.13, aim.y * 0.02);
    ray.setFromCamera(aim, camera);
    let best = null;
    for (const z of dead) {
      if (z.down >= 0) continue;
      z.figure.root.updateWorldMatrix(true, true);
      z.figure.head.localToWorld(spot.set(0, 0.02, 0.01));
      z.figure.hips.localToWorld(chestAt.set(0, z.kind === 'crawler' ? -0.2 : -0.45, 0));
      const away = spot.distanceTo(camera.position), size = z.figure.root.scale.x;
      const forgive = away * 0.013;
      let part = null;
      if (Math.sqrt(ray.ray.distanceSqToPoint(spot)) < 0.135 * size + forgive) part = 'head';
      else {
        line.set(chestAt, spot);
        const reach = ray.ray.distanceSqToSegment(line.start, line.end, close);
        if (Math.sqrt(reach) < 0.25 * size + forgive) part = 'body';
      }
      if (part && (!best || away < best.away)) best = { z, part, away, where: (part === 'head' ? spot : close).clone() };
    }
    if (best) wound(best);
    hud.shot(x, y, best?.part, best?.z.down >= 0);
    hud.ammo(ammo, false);
    if (ammo < 1) startReload();
  }
  function wound({ z, part, where, away }) {
    z.hp -= part === 'head' ? 3 : 1;
    z.hit = 1;
    if (z.attack >= 0) z.attack = 0;
    spatter(where, part === 'head' ? 16 : 8, 1.8);
    sound.hit(pan(where.x, where.z), part === 'head');
    if (z.hp > 0) {
      if (z.kind !== 'brute' && away < 9) z.far += 0.14;
      return;
    }
    z.down = 0;
    z.way = part === 'head' ? 1 : -1;
    run.result.kills[z.counted] = (run.result.kills[z.counted] || 0) + 1;
    if (part === 'head') run.result.heads++;
    sound.drop(pan(where.x, where.z));
    hud.score(scoreOf(run.result));
  }
  function startReload() {
    if (reload >= 0 || ammo === MAGAZINE || mode !== 'fight') return;
    reload = 0;
    sound.reload();
    hud.ammo(ammo, true);
  }
  function turn(yaw, pitch) {
    view.toYaw = clamp(view.toYaw + yaw, -TURN_LIMIT, TURN_LIMIT);
    view.toPitch = clamp(view.toPitch + pitch, -0.55, 0.3);
  }

  // ---------- touch: drag to look, tap to shoot ----------
  const fingers = new Map();
  canvas.addEventListener('pointerdown', (e) => {
    sound.wake();
    if (quiet) return void disturb(0.3);
    fingers.set(e.pointerId, { x: e.clientX, y: e.clientY, sx: e.clientX, sy: e.clientY, at: performance.now(), dragged: false });
    canvas.setPointerCapture(e.pointerId);
  });
  canvas.addEventListener('pointermove', (e) => {
    if (quiet) return void (e.pointerType !== 'mouse' && disturb(0.03));
    const f = fingers.get(e.pointerId);
    if (!f) return;
    if (!f.dragged && Math.hypot(e.clientX - f.sx, e.clientY - f.sy) > 12) f.dragged = true;
    if (f.dragged && mode === 'fight') turn((e.clientX - f.x) * 0.0052, (e.clientY - f.y) * 0.0034);
    f.x = e.clientX;
    f.y = e.clientY;
  });
  const lift = (e) => {
    const f = fingers.get(e.pointerId);
    fingers.delete(e.pointerId);
    if (f && !f.dragged && e.type === 'pointerup' && performance.now() - f.at < 450) shoot(e.clientX, e.clientY);
  };
  canvas.addEventListener('pointerup', lift);
  canvas.addEventListener('pointercancel', lift);
  addEventListener('keydown', (e) => {
    if (e.target.closest?.('button,input')) return;
    if (quiet) return void disturb(0.3);
    if (e.key === 'r') startReload();
    if (e.key === 'ArrowLeft') turn(0.2, 0);
    if (e.key === 'ArrowRight') turn(-0.2, 0);
  });

  // ---------- the parts of a night ----------
  async function fight(hour) {
    mode = 'fight';
    hud.hour(hour);
    hud.fighting(true);
    sound.bell();
    const started = time, waiting = [...run.night.hours[hour]].sort((a, b) => a.at - b.at);
    // people who were kept out come back
    for (const lost of run.keptOut.splice(0)) waiting.splice(2, 0, { at: 3, kind: 'walker', angle: 0.2, look: lost.look, pioneer: { name: lost.name, words: 'You heard me knock.' } });
    await until(() => {
      while (waiting.length && time - started > waiting[0].at) {
        const next = waiting.shift();
        const pioneer = next.pioneer || (next.kind !== 'brute' && run.roll() < 0.42 ? run.fallen.shift() : null);
        spawn(next, pioneer);
      }
      return health <= 0 || (!waiting.length && dead.every((z) => z.down >= 0));
    });
    if (health <= 0) throw new Stopped('turned');
    run.result.hour = hour + 1;
    hud.fighting(false);
    hud.score(scoreOf(run.result));
    await wait(1.1);
  }

  async function knocks(count) {
    for (let i = 0; i < count && visitor; i++) {
      sound.knock();
      hud.knock();
      navigator.vibrate?.(35);
      await wait(0.52);
    }
  }

  async function door(index) {
    const guest = run.visitors[index];
    const name = run.names.shift();
    mode = 'door';
    hud.fighting(false);
    hud.dark(true);
    await wait(0.4);
    clearDead();
    Object.assign(view, { toYaw: 0, toPitch: 0.0, yaw: 0, pitch: 0 });
    visitor = { figure: buildFigure({ look: guest.look, dead: false, material }), guest, breathAt: time + 2 };
    // at the door everybody looks like a person: only the knocks, the breath and the stillness tell
    visitor.figure.still = !guest.alive;
    visitor.figure.root.position.set(0, 0, -1.12);
    visitor.figure.root.rotation.y = 0;
    scene.add(visitor.figure.root);
    porchLight.intensity = 9;
    torch.intensity = 3;
    near.intensity = 0.12;
    await wait(0.8);
    await knocks(guest.knocks);
    hud.lens(true);
    hud.dark(false);
    hud.line(name, run.roll.pick(['Please. Open up.', 'I can hear them behind me.', 'It is only me. Let me in.', 'My phone died. Please.']), 4);
    let answer = null;
    hud.ask((open) => { answer = open; });
    const LONG = 10;
    let left = LONG, again = false;
    await until((step) => {
      left -= step;
      hud.clock(left / LONG);
      if (!again && left < 5.4) { again = true; void knocks(guest.knocks).catch(() => {}); }
      return answer !== null || left <= 0;
    });
    hud.ask(null);
    const open = answer === true, right = open === guest.alive;
    if (right) run.result.knocks++;
    if (open) sound.door();
    hud.dark(true);
    await wait(0.4);
    hud.lens(false);
    remove(visitor.figure);
    visitor = null;
    porchLight.intensity = 0;
    torch.intensity = 44;
    near.intensity = 0.6;
    if (open && guest.alive) {
      health = Math.min(100, health + 35);
      hud.health(health);
      hud.line('', `${name} was alive. They bandage your arm.`, 3);
    } else if (open) {
      hurt(35);
      hud.line('', 'It was already dead. It got its teeth in.', 3);
    } else if (guest.alive) {
      run.keptOut.push({ name, look: guest.look });
      hud.line('', `${name} knocked three times. ${name} was alive.`, 3);
    } else hud.line('', guest.knocks === 3 ? 'No breath in the cold. It was dead.' : `${guest.knocks} knocks. The living knock three times.`, 3);
    hud.score(scoreOf(run.result));
    await wait(2.4);
    if (health <= 0) throw new Stopped('turned');
    hud.dark(false);
  }

  // Lights out. Something is on the porch and it hunts by sound: the only right move is none.
  async function quietHour() {
    mode = 'quiet';
    hud.fighting(false);
    clearDead();
    hud.line('', 'Lights out. It hunts by sound.', 3);
    world.lampOn = false;
    torch.intensity = 0;
    near.intensity = 0.05;
    Object.assign(view, { toYaw: 0, toPitch: 0 });
    await wait(1.4);
    hud.line('', 'Hands off the screen.', 7);
    await wait(1.3);
    const listener = buildFigure({ look: run.night.night * 31 + 5, kind: 'walker', material });
    scene.add(listener.root);
    quiet = { heard: 0, left: 9.5, listener, breathAt: 0 };
    hud.heard(0);
    await until(() => !quiet || quiet.left <= 0 || quiet.heard >= 1);
    const caught = quiet.heard >= 1;
    quiet = null;
    hud.heard(null);
    remove(listener);
    if (caught) {
      sound.groan(0, 1);
      hurt(30);
      hud.line('', 'It heard you.', 2.5);
    } else hud.line('', 'It moved on.', 2.5);
    await wait(1.6);
    world.lampOn = true;
    torch.intensity = 44;
    near.intensity = 0.6;
    if (health <= 0) throw new Stopped('turned');
  }
  function disturb(amount) {
    if (quiet && quiet.left < 9.1) quiet.heard = Math.min(1, quiet.heard + amount);
  }

  function tidy() {
    clearDead();
    if (visitor) remove(visitor.figure);
    if (quiet) remove(quiet.listener);
    visitor = quiet = null;
    sleepers = [];
    fingers.clear();
    Object.assign(view, { yaw: 0, pitch: -0.05, toYaw: 0, toPitch: -0.05, shake: 0, sink: 0, roll: 0 });
    ammo = MAGAZINE;
    reload = dawning = turning = -1;
    health = 100;
    world.lampOn = true;
    porchLight.intensity = 0;
    torch.intensity = 44;
    near.intensity = 0.6;
    world.dress(dressed);
  }

  // Plays a whole night. Resolves with what happened, or null if the player left.
  async function play({ night, seed, fallen, survivors, finish, first }) {
    tidy();
    const roll = dice(seed + 99);
    const story = [...STORY_NAMES].sort(() => roll() - 0.5);
    const result = { hour: 0, survived: false, health: 0, knocks: 0, heads: 0, kills: {} };
    run = {
      night: buildNight(night), visitors: buildVisitors(seed), result, roll, met: new Map(), keptOut: [],
      fallen: fallen.filter((f) => !f.mine).sort(() => roll() - 0.5), names: [...survivors.sort(() => roll() - 0.5).slice(0, 2), ...story],
    };
    gun.finish(finish);
    world.dress(dressed = run.night.weather);
    sound.weather(dressed);
    hud.start(MAGAZINE);
    hud.dark(false);
    mode = 'ready';
    try {
      if (first) {
        hud.line('', 'Drag to look. Tap the dead to shoot. Aim for the head.', 6);
        await wait(1.5);
      }
      for (let hour = 0; hour < HOURS; hour++) {
        await fight(hour);
        const knock = KNOCK_AFTER.indexOf(hour + 1);
        if (knock >= 0) {
          if (knock === 0) {
            hud.line('', 'Someone is coming to the door. The living knock three times.', 3.4);
            await wait(3.2);
          }
          await door(knock);
        }
        if (hour + 1 === QUIET_AFTER) await quietHour();
      }
      result.survived = true;
      result.health = health;
      mode = 'over';
      dawning = 0;
      sound.weather(null);
      sound.dawn();
      hud.line('', 'Dawn.', 4);
      await wait(4.6);
    } catch (reason) {
      if (!(reason instanceof Stopped)) throw reason;
      if (reason.message !== 'turned') return null;
      mode = 'over';
      hud.fighting(false);
      hud.dark(false);
      hud.lens(false);
      turning = 0;
      sound.turned();
      hud.turned(true);
      await wait(3.4);
    } finally {
      hud.stop();
      sound.weather(null);
    }
    return { result, met: [...run.met.values()] };
  }

  function leave() {
    const waiting = sleepers;
    sleepers = [];
    waiting.forEach((s) => s.reject(new Stopped('left')));
  }

  // behind the title: a few of the dead cross the street, seen through the peephole
  function home(weather) {
    tidy();
    mode = 'home';
    dressed = weather;
    world.dress(weather);
    run = { met: new Map(), roll: Math.random };
    for (const [look, angle, far] of [[5, -0.32, 6.4], [14, 0.22, 4.6], [33, 0.02, 9.5]]) Object.assign(spawn({ kind: 'walker', angle, look }), { far, idle: true, drift: angle > 0 ? -1 : 1 });
  }

  // ---------- every frame ----------
  let slow = 0, counted = 0, level = 0;
  const ratios = [Math.min(devicePixelRatio, 1.75), Math.min(devicePixelRatio, 1.25), 1, 0.75];
  function size() {
    renderer.setPixelRatio(ratios[level]);
    renderer.setSize(innerWidth, innerHeight, false);
    camera.aspect = innerWidth / innerHeight;
    dotCloud.material.uniforms.scale.value = innerHeight * ratios[level] * 0.8;
  }
  addEventListener('resize', size);
  size();
  // a phone that can't keep up is drawn lighter
  function keepUp(step) {
    if (step > 0.25) return;
    slow += step;
    if (++counted < 75) return;
    if (slow / counted > 1 / 36 && level < 3) {
      level++;
      torch.castShadow = level < 2;
      size();
    }
    slow = counted = 0;
  }

  // the edges glow where something out of view is closing in
  function warnSides() {
    const wide = Math.atan(Math.tan((camera.fov * Math.PI) / 360) * camera.aspect);
    let left = 0, right = 0;
    for (const z of dead) {
      if (z.down >= 0) continue;
      const off = z.angle + view.yaw, danger = clamp(1.25 - z.far / 9, 0.12, 1);
      if (off < -wide) left = Math.max(left, danger);
      if (off > wide) right = Math.max(right, danger);
    }
    hud.sides(left, right);
  }
  // behind the title, back and forth
  function crossStreet(step) {
    for (const z of dead) {
      z.angle += (z.drift * step * 0.42) / z.far;
      if (Math.abs(z.angle) > 0.5) z.drift = z.angle > 0 ? -1 : 1;
      z.beat += step * 1.5;
      place(z);
      z.figure.root.rotation.y = -z.angle + z.drift * 1.15;
      pose(z.figure, z.beat);
    }
  }
  // the living sway, blink and breathe
  function moveVisitor() {
    stand(visitor.figure, time);
    if (visitor.guest.breath && time > visitor.breathAt) {
      visitor.breathAt = time + 2.1;
      visitor.figure.head.localToWorld(spot.set(0, -0.045, 0.1));
      for (let i = 0; i < 9; i++) dot(spot, new THREE.Vector3((Math.random() - 0.5) * 0.09, 0.03 + Math.random() * 0.07, 0.12 + Math.random() * 0.14), 0.03, 1.3 + Math.random() * 0.6, MIST, 0.16, 0, 0.16);
    }
  }
  // it walks along the rail, stops in front of the player, and leaves if nobody makes a sound
  function moveListener(step) {
    quiet.left -= step;
    const t = 1 - quiet.left / 9.5, x = (t - 0.5) * 3.4;
    quiet.listener.root.position.set(x * Math.min(1, Math.abs(x) + 0.35), 0, -1.08);
    const facing = clamp(1.4 - Math.abs(t - 0.5) * 6, 0, 1);
    quiet.listener.root.rotation.y = 1.45 * (1 - facing);
    pose(quiet.listener, t * 13, { reach: 0 });
    quiet.listener.neck.rotation.z = Math.sin(time * 1.4) * 0.4;
    quiet.heard = Math.max(0, quiet.heard - step * 0.045);
    hud.heard(quiet.heard);
    if (time > quiet.breathAt) {
      quiet.breathAt = time + 2.7;
      sound.breath(clamp(x * 0.6, -1, 1), 1 - Math.min(1, Math.abs(x)));
    }
  }
  // eyes, torch and gun follow the hand
  function moveCamera(step) {
    const follow = 1 - Math.exp(-step * 16);
    view.yaw += (view.toYaw - view.yaw) * follow;
    view.pitch += (view.toPitch - view.pitch) * follow;
    view.shake = Math.max(0, view.shake - step * 2.6);
    const jolt = view.shake * view.shake * 0.05, atDoor = mode === 'door', wanted = atDoor ? 58 : 62;
    if (camera.fov !== wanted) camera.fov = wanted;
    camera.updateProjectionMatrix();
    camera.position.set(Math.sin(time * 0.8) * 0.006, EYE_HEIGHT - view.sink + Math.sin(time * 1.6) * 0.006 + (atDoor ? -0.03 : 0), atDoor ? -0.08 : 0);
    camera.rotation.set(view.pitch + Math.sin(time * 61) * jolt, view.yaw + Math.cos(time * 53) * jolt, view.roll);
    // the torch leans towards the last place you touched
    torch.target.position.lerp(spot.set(aim.x * 1.6, aim.y * 2 - 0.1, -6), follow * 0.5);
    gun.root.visible = mode !== 'home' && mode !== 'door';
    gun.tick(time, step, aim, reload, mode === 'quiet' || mode === 'over');
  }

  function tick(step) {
    time += step;
    cooldown -= step;
    if (mode === 'fight') {
      if (reload >= 0 && (reload += step / RELOAD_SECONDS) >= 1) {
        reload = -1;
        ammo = MAGAZINE;
        hud.ammo(ammo, false);
      }
      warnSides();
    }
    if (mode === 'home') {
      crossStreet(step);
    } else {
      for (const z of dead) moveDead(z, step);
      if (dead.some((z) => z.gone)) dead = dead.filter((z) => !z.gone);
    }
    if (visitor) {
      moveVisitor();
    }
    if (quiet) {
      moveListener(step);
    }
    if (run?.result && health > 0 && health <= 40 && mode !== 'over' && time > heartAt) {
      heartAt = time + 0.55 + health / 90;
      sound.heart(1 - health / 60);
    }
    if (dawning >= 0) world.dawn(Math.min(1, (dawning += step / 4)));
    if (turning >= 0) {
      turning += step;
      const k = clamp(turning / 1.5, 0, 1);
      view.sink = k * k * 1.15;
      view.roll = k * k * 0.75;
    }
    if (world.tick(time, step) && mode !== 'home') sound.thunder();
    moveDots(step);
    muzzle.intensity = Math.max(0, muzzle.intensity - step * 330);

    moveCamera(step);
    const due = sleepers;
    sleepers = [];
    for (const s of due) {
      if (s.test ? s.test(step) : (s.left -= step) <= 0) s.resolve();
      else sleepers.push(s);
    }
  }
  function loop(now) {
    frame = requestAnimationFrame(loop);
    const real = (now - last) / 1000;
    last = now;
    if (paused || document.hidden) return;
    tick(Math.min(real, 0.05));
    renderer.render(scene, camera);
    keepUp(real);
  }
  frame = requestAnimationFrame(loop);

  return {
    play, home, leave, startReload,
    pause(on) { paused = on; if (on) sound.sleep(); else sound.wake(); },
    // for the tests and for filming: stop the clock and step it by hand
    debug: {
      hold() { cancelAnimationFrame(frame); },
      step(seconds) { tick(seconds); },
      draw() { renderer.render(scene, camera); },
      state: () => ({ mode, health, ammo, time, reload, dead: dead.filter((z) => z.down < 0).map((z) => ({ far: z.far, angle: z.angle, kind: z.kind, name: z.pioneer?.name })), yaw: view.yaw, quiet: Boolean(quiet), guest: visitor?.guest, result: run?.result }),
      aimAt(i) {
        const z = dead.filter((d) => d.down < 0)[i];
        if (!z) return null;
        turn(-z.angle - view.toYaw, 0);
        view.yaw = view.toYaw;
        camera.rotation.set(view.pitch, view.yaw, 0);
        camera.updateMatrixWorld(true);
        z.figure.root.updateWorldMatrix(true, true);
        const p = z.figure.head.localToWorld(new THREE.Vector3(0, 0.02, 0.01)).project(camera);
        return [((p.x + 1) / 2) * innerWidth, ((1 - p.y) / 2) * innerHeight];
      },
      shoot,
    },
  };
}
