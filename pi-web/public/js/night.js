// One night at the door, from midnight to dawn. Runs the fight, the knocks, the quiet hour and both endings.
import * as THREE from 'three';
import { GRENADES, GUNS, HOURS, KINDS, KNOCK_AFTER, QUIET_AFTER, STORY_NAMES, buildNight, buildVisitors, dice, scoreOf, skillsOf, turnedFace } from './rules.js';
import { Body, LOOKS, allFiles, bodyOf, everybody, isLoaded, loadCast, loadFaces, mesh, personFor, picture, watch } from './models.js';
import { createRoom } from './room.js';
import { buildGun } from './gun.js';
import { buildWorld } from './world.js';
import { createLens } from './lens.js';
import { createMarks } from './marks.js';
import { createParticles } from './particles.js';
import { fineSurfaces, wetness } from './surface.js';
import { SUPPLIES, TORCHES, finds, newFacts, newKit, take, twistOf } from './extras.js';
import { sound } from './sound.js';
import { createWalk } from './walk.js';
import { createCall, createFilm } from './film.js';
import { createRadar } from './radar.js';
import { createUndead } from './undead.js';
import { createOnline } from './online.js';
import { createSelf } from './self.js';
import { Hero } from './hero.js';
import { Dog, createDog } from './dog.js';
import { BEAT_COUNT, nextFor } from './story.js';
import { ground, indoors, strikeAt } from './town.js';

const EYE_HEIGHT = 1.62,
  RAIL = 1.85;
// how far you can step to either side of your door, how fast, and how wide a bite is
const PORCH = 0.72,
  SIDESTEP = 1.9,
  BITE = 0.55;
const TURN_LIMIT = 1.12,
  TORCH = 120,
  NEAR = 1.5;
// after these hours the street is quiet enough to go out
const OUT_AFTER = [1, 3];
const STREET_FILES = allFiles.filter((name) => /^(street\.bin|s-.*)$/.test(name) && !name.endsWith('-n.webp') && !/^s-(plaster|floor|tile|cloth)\./.test(name));
// the dead who wander behind the title: look, angle, distance
const ON_TITLE = [
  [0, -0.24, 5.6],
  [1, 0.14, 4.3],
  [5, 0.02, 8],
];
class Stopped extends Error {}

const clamp = (v, low, high) => Math.max(low, Math.min(high, v));

// how much each phone is asked to draw, best first. The costly extras go before the sharpness does, and the glow, the
// film colour and smooth edges stay to the end: only the last step, for a phone that would hardly move, gives those up
const LEVELS = [
  { ratio: 2, samples: 4, moon: true, shadow: true, deep: true, fine: true, bits: 1 },
  { ratio: 1.75, samples: 4, moon: true, shadow: true, deep: true, fine: true, bits: 1 },
  { ratio: 1.75, samples: 2, moon: true, shadow: true, deep: false, fine: true, bits: 0.8 },
  { ratio: 1.5, samples: 2, moon: true, shadow: true, deep: false, fine: true, bits: 0.6 },
  { ratio: 1.3, samples: 2, moon: false, shadow: true, deep: false, fine: false, bits: 0.4 },
  { ratio: 1, samples: 0, moon: false, shadow: false, deep: false, fine: false, bits: 0.3 },
];
const WORST = LEVELS.length - 1, LIGHT = 3;
// a phone that saves battery, or shows the game in a frame, draws 30 pictures a second however light they are,
// so only fewer than this count as too slow, and a steady 30 is as good as it gets
const TOO_SLOW = 1 / 25, HARDLY = 1 / 17, STEADY = 1 / 28.5, HITCH = 0.12;
// a new name, because the old one kept phones low that had only stumbled once
const KEPT = 'knocks.sharpness';
// every visit begins one step better than the last one ended, so a bad evening is not for ever
function startLevel() {
  try {
    return clamp((Number(localStorage.getItem(KEPT)) || 0) - 1, 0, LIGHT);
  } catch {
    return 0;
  }
}
function keepLevel(level) {
  try {
    localStorage.setItem(KEPT, level);
  } catch {
    /* a private window forgets, and measures again next time */
  }
}

// the ring and the hot middle a real torch throws
function beamPicture() {
  const c = document.createElement('canvas');
  c.width = c.height = 256;
  const ink = c.getContext('2d'), glow = ink.createRadialGradient(128, 128, 0, 128, 128, 128);
  for (const [at, v] of [[0, 255], [0.16, 236], [0.3, 160], [0.46, 122], [0.6, 128], [0.68, 104], [0.86, 52], [1, 0]]) glow.addColorStop(at, `rgb(${v},${Math.round(v * 0.97)},${Math.round(v * 0.9)})`);
  ink.fillStyle = glow;
  ink.fillRect(0, 0, 256, 256);
  const picture = new THREE.CanvasTexture(c);
  return picture;
}

export async function createStage(canvas, hud, progress) {
  // see-through, so the camera picture can lie behind it
  const renderer = new THREE.WebGLRenderer({ canvas, antialias: false, alpha: true, powerPreference: 'high-performance' });
  renderer.setClearColor(0, 0);
  renderer.toneMapping = THREE.ACESFilmicToneMapping;
  renderer.toneMappingExposure = 1.45;
  renderer.shadowMap.enabled = true;
  renderer.shadowMap.type = THREE.PCFSoftShadowMap;
  const lens = createLens(renderer);
  const scene = new THREE.Scene();
  const camera = new THREE.PerspectiveCamera(62, 1, 0.04, 90);
  camera.rotation.order = 'YXZ';
  scene.add(camera);
  // the title needs only the street; the people, the gun and the grenade arrive while the player reads
  const seen = watch(STREET_FILES, progress);
  const world = await buildWorld(scene, renderer).finally(seen);
  let gun = null,
    grenadeMesh = null,
    everything = null;
  async function bringEverything() {
    // the three on the title first, so the street isn't empty for long
    await loadCast(ON_TITLE.map(([look]) => LOOKS.walker[look]));
    const [made, bomb, paint] = await Promise.all([buildGun(), mesh('grenade'), picture('grenade'), loadCast(everybody).then(() => loadFaces(everybody)), world.town().then(world.rooms).then(world.detail)]);
    grenadeMesh = bomb;
    grenadeLook.map = paint;
    grenadeLook.needsUpdate = true;
    // unseen until it has been placed, or it fills the screen for a frame
    made.root.visible = false;
    camera.add(made.root);
    gun = made;
  }
  function prepare(tell) {
    const stop = tell && watch(allFiles, tell);
    everything ||= bringEverything().catch((error) => {
      everything = null;
      throw error;
    });
    return everything.finally(() => stop?.());
  }
  const grenadeLook = new THREE.MeshStandardMaterial({ roughness: 0.6 });
  const room = createRoom();
  const poolShape = new THREE.CircleGeometry(0.62, 24).rotateX(-Math.PI / 2);
  const poolLook = new THREE.ShaderMaterial({
    transparent: true,
    depthWrite: false,
    vertexShader: 'varying vec2 at; void main(){ at = uv * 2. - 1.; gl_Position = projectionMatrix * modelViewMatrix * vec4(position,1.); }',
    fragmentShader: 'varying vec2 at; void main(){ gl_FragColor = vec4(0., 0., 0., .72 * pow(max(0., 1. - length(at)), 1.3)); }',
  });
  const eyeshine = new THREE.MeshBasicMaterial({ color: new THREE.Color('#ffd9a0').multiplyScalar(5) });

  const torch = new THREE.SpotLight('#ffe9cc', TORCH, 40, 0.5, 0.6, 1.1);
  torch.castShadow = true;
  torch.shadow.mapSize.set(1024, 1024);
  torch.map = beamPicture();
  torch.shadow.camera.near = 0.6;
  torch.shadow.bias = -0.002;
  torch.position.set(0.42, 0.2, 0.1);
  camera.add(torch, torch.target);
  const near = new THREE.PointLight('#ffe2c0', NEAR, 6, 1.2);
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
  const blast = new THREE.PointLight('#ff9a48', 0, 26, 1.3);
  scene.add(blast);
  const film = createFilm({ scene, view: camera, world, sound, key: porchLight, fill: blast });
  const call = createCall({ renderer, sound });
  const radar = createRadar({ canvas: document.getElementById('radar'), page: document.getElementById('town') });

  const bits = createParticles(scene), marks = createMarks(scene);
  const muzzleAt = new THREE.Vector3(), way = new THREE.Vector3(), UPWARD = new THREE.Vector3(0, 1, 0);
  // thrown away from whoever fired, and what falls stays on the ground
  const spatter = (from, count, force) => {
    const where = from.clone();
    way.subVectors(where, camera.position).setY(0).normalize();
    way.y = 0.25;
    const floor = ground(where);
    bits.blood(where, way.normalize(), count * 2, force * 1.7, floor);
    if (!room.on || mode === 'out') for (let i = count > 12 ? 3 : 2; i--;) marks.blood(spot.set(where.x + way.x * (0.3 + Math.random()) + (Math.random() - 0.5) * 0.5, floor, where.z + way.z * (0.3 + Math.random()) + (Math.random() - 0.5) * 0.5), UPWARD, 0.16 + Math.random() ** 2 * 0.5);
  };

  // ---------- the player ----------
  const view = { yaw: 0, pitch: -0.05, toYaw: 0, toPitch: -0.05, shake: 0, sink: 0, roll: 0 };
  const aim = new THREE.Vector2(),
    ray = new THREE.Raycaster();
  let mode = 'home',
    time = 0,
    dead = [],
    sleepers = [],
    run = null,
    frame = 0,
    last = 0,
    paused = false;
  let gunId = 'pistol',
    arm = GUNS.pistol,
    burst = null;
  // what the survivor you chose is good and bad at
  let skill = skillsOf('neighbour');
  let kit = newKit(),
    facts = newFacts(),
    chain = 0,
    slowed = 0,
    ammo = kit.magazine,
    spare = GUNS.pistol.spare,
    grenades = GRENADES,
    flying = [],
    hurry = 0,
    reload = -1,
    cooldown = 0,
    health = 100,
    heartAt = 0,
    quiet = null,
    visitor = null,
    dawning = -1,
    turning = -1;
  let dressed = 'fog';

  const nearAt = near.position.z,
    STILL = { x: 0, y: 0 },
    WALK = 2.7;
  const wait = (seconds) => new Promise((resolve, reject) => sleepers.push({ left: seconds, resolve, reject }));
  const until = (test) => new Promise((resolve, reject) => sleepers.push({ test, resolve, reject }));
  const pan = (x, z) => clamp(Math.sin(Math.atan2(x - walk.me.x, walk.me.z - z) + view.yaw) * 1.1, -1, 1);
  // in camera mode the phone itself turns the head, but nobody walks through their own walls: outside is always the street
  const phoneTurns = () => room.turning && mode !== 'out' && mode !== 'undead';
  const armed = () => !film.on && mode === 'fight' || (mode === 'out' && !walk.state()?.talking && !online.resting);
  // on your own feet in the street, alone or with others
  const afoot = () => walk.on || online.on;

  function clearDead() {
    for (const z of dead) remove(z.body);
    dead = [];
  }
  // shapes and pictures are shared, so only what belongs to this one body goes
  function remove(body) {
    scene.remove(body.root);
    body.root.traverse((m) => {
      if (m.isSprite) {
        m.material.map.dispose();
        m.material.dispose();
      }
    });
    body.drop();
  }

  // a name over a fallen pioneer's head, with their last words when they are close
  const RIM = { 'frame-gold': '#e9b44a', 'frame-ember': '#ff5a1f', 'frame-marigold': '#ffb52a', 'frame-pioneer': '#2f9c96' };
  function nameTag({ name, words, face = 'face-neighbour', frame, alive = false }) {
    const c = document.createElement('canvas');
    c.width = 640;
    c.height = 128;
    const ink = c.getContext('2d');
    ink.textAlign = 'center';
    ink.shadowColor = '#000';
    ink.shadowBlur = 10;
    ink.fillStyle = '#f0e6d4';
    ink.font = '600 50px Oswald, sans-serif';
    ink.fillText(name, 384, 56, 490);
    ink.font = '500 32px "Barlow Condensed", sans-serif';
    ink.fillStyle = '#e39a7e';
    ink.fillText(words, 384, 104, 500);
    const tag = new THREE.Sprite(new THREE.SpriteMaterial({ map: new THREE.CanvasTexture(c), transparent: true, depthWrite: false, fog: false, opacity: 0 }));
    tag.material.map.colorSpace = THREE.SRGBColorSpace;
    tag.scale.set(1.3125, 0.2625, 1);
    // the face they chose, in the frame they chose
    const picture = new Image();
    picture.onload = () => {
      ink.shadowBlur = 0;
      ink.drawImage(picture, 14, 12, 104, 104);
      if (RIM[frame]) Object.assign(ink, { strokeStyle: RIM[frame], lineWidth: 8 }).strokeRect(14, 12, 104, 104);
      tag.material.map.needsUpdate = true;
    };
    picture.src = `${window.outbreakPictures ?? '/img/'}faces/${alive ? face : turnedFace(face)}.webp`;
    return tag;
  }

  // the clip each kind moves by, and how fast that clip covers ground at normal speed
  const GAIT = { walker: ['walk', 0.36], runner: ['run', 2.7], crawler: ['dash', 1.75], screamer: ['walk', 0.36], brute: ['walk', 0.38], boss: ['walk', 0.36] };
  function stride(z, fade = 0.25) {
    const [clip, covers] = GAIT[z.kind];
    z.body.play(clip, { rate: Math.min(2.6, (z.speed * z.pace * (z.free ? 1 : kit.pace)) / covers), fade, from: z.phase });
  }

  function spawn({ kind, angle, look }, pioneer) {
    // a fallen player comes back as whoever they were
    const theirs = pioneer?.who && pioneer.who !== 'neighbour' && bodyOf(pioneer.who, true);
    const cast = LOOKS[kind],
      body = new Body(theirs && isLoaded(theirs) ? theirs : cast[look % cast.length]);
    const z = {
      body,
      kind,
      counted: kind,
      pioneer,
      angle,
      far: { runner: 16, crawler: 13, boss: 14 }[kind] || 12.5,
      hp: KINDS[kind].hp,
      hit: 0,
      attack: -1,
      down: -1,
      scream: kind === 'screamer' ? 0 : -1,
      pace: 1,
      phase: (look % 97) / 20,
      tilt: ((look % 13) - 6) / 30,
      groanAt: time + Math.random() * 3,
      speed: KINDS[kind].speed * (0.9 + (look % 100) / 500),
    };
    if (kind === 'brute' || kind === 'boss') body.root.scale.multiplyScalar(1.12);
    if (pioneer) {
      z.tag = nameTag(pioneer);
      const size = body.root.scale.x;
      z.tag.position.y = (body.model.tall + 0.26) / size;
      z.tag.scale.multiplyScalar(1 / size);
      body.root.add(z.tag);
      if (pioneer.id) run.met.set(pioneer.id, pioneer);
    }
    // every body darkens the ground it stands on; in the player's own room it is the only shadow there is
    {
      const pool = new THREE.Mesh(poolShape, poolLook);
      pool.position.y = 0.01;
      pool.scale.setScalar(1 / body.root.scale.x);
      body.root.add(pool);
    }
    stride(z);
    body.tick(0);
    place(z);
    scene.add(body.root);
    dead.push(z);
    return z;
  }
  function place(z) {
    const { position } = z.body.root;
    position.set(Math.sin(z.angle) * z.far, 0, -Math.cos(z.angle) * z.far);
    if (!room.on) position.y = ground(position);
    z.body.root.rotation.y = -z.angle;
  }

  function lieDown(z, step) {
    z.down += step;
    z.body.tick(step);
    if (z.tag) z.tag.material.opacity = Math.max(0, 1 - z.down * 1.5);
    if (z.down > 5) z.body.root.position.y -= step * 0.3;
    if (z.down > 6.5) {
      remove(z.body);
      z.gone = true;
    }
  }

  // halfway in, a screamer stops and calls; everything on the street hurries until it is shot or runs out of breath
  function screaming(z) {
    if (z.scream !== 0 || z.far > 8.5) return z.scream > time;
    z.scream = time + 2.8;
    hurry = z.scream + 1.5;
    z.body.play('scream', { fade: 0.15 });
    sound.scream(pan(z.body.root.position.x, z.body.root.position.z));
    if (!run.warned) {
      run.warned = true;
      hud.line('', 'A screamer. It calls the others. Shoot it.', 3);
    }
    return true;
  }

  // in your own room the phone moves with you, so only the porch has a pad
  const guarding = () => mode === 'fight' && !room.on;
  const inReach = (z) => !guarding() || Math.abs(Math.sin(z.angle) * z.far - walk.me.x) < BITE;
  // close up they turn towards you, but slower than you can step; and no two stand in the same place
  function follow(z, step) {
    if (guarding() && z.far < 5) z.angle += clamp(Math.atan2(walk.me.x, z.far) - z.angle, -0.36 * step, 0.36 * step);
    for (const other of dead) {
      if (other === z || other.down >= 0 || Math.abs(other.far - z.far) > 0.8) continue;
      const gap = z.angle - other.angle,
        space = 0.62 / Math.max(z.far, 1.5);
      if (Math.abs(gap) < space) z.angle = clamp(z.angle + (gap >= 0 ? 1 : -1) * step * 0.5, -1.1, 1.1);
    }
  }
  function sidestep(step) {
    if (afoot()) return;
    const { me, stick } = walk;
    if (guarding() && health > 0) me.x = clamp(me.x + stick.x * SIDESTEP * skill.pace * step, -PORCH, PORCH);
    else me.x += (0 - me.x) * Math.min(1, step * 6);
    if (!guarding() && Math.abs(me.x) < 0.005) me.x = 0;
  }

  function moveDead(z, step) {
    z.hit = Math.max(0, z.hit - step * 2.2);
    if (z.down >= 0) return void lieDown(z, step);
    if (z.free) {
      // somebody else's phone moves it
      if (!z.remote) walk.roam(z, step, time);
      return void seem(z, step);
    }
    // hauls itself up on the rail
    if (z.kind === 'crawler' && z.far < 2.6) {
      z.kind = 'walker';
      stride(z, 0.5);
    }
    const pace = hurry > time && z.counted !== 'screamer' ? 1.55 : 1;
    if (screaming(z)) z.wasBusy = true;
    else if (z.far > RAIL) {
      if (z.hit <= 0.05 && (z.wasBusy || z.pace !== pace)) {
        z.wasBusy = false;
        z.pace = pace;
        stride(z);
      }
      z.far = Math.max(RAIL, z.far - z.speed * z.pace * kit.pace * step * (1 - Math.min(1, z.hit * 1.4)));
      follow(z, step);
      place(z);
    } else if (z.hit <= 0.05) {
      if (z.attack < 0) {
        follow(z, step);
        place(z);
      }
      if (z.attack < 0 && inReach(z)) {
        z.attack = 0;
        z.bitten = false;
        z.body.play('attack', { rate: 1.75, fade: 0.2 });
      }
      if (z.attack >= 0) z.attack += step;
      if (z.attack > 0.72 && !z.bitten) {
        z.bitten = true;
        // stepped aside in time
        if (inReach(z)) hurt(KINDS[z.counted].bite, pan(z.body.root.position.x, z.body.root.position.z));
        // it falls forward into the rail and needs a moment
        else z.attack = 0;
      }
      if (z.attack > 1.45) z.attack = -1;
    }
    seem(z, step);
  }
  // the small signs of life, wherever it stands
  function seem(z, step) {
    // jaws work harder the closer they get
    z.body.jaw = 0.16 + Math.sin(time * 3 + z.phase) * 0.1 + clamp(1.2 - z.far * 0.2, 0, 0.35);
    if (z.gait !== 'stare') z.body.bend('head', -0.15, 0, z.tilt);
    z.body.tick(step);
    if (z.tag) z.tag.material.opacity = clamp((9 - z.far) / 3, 0, 1);
    if (time > z.groanAt && !z.calm) {
      z.groanAt = time + 2.4 + Math.random() * 4;
      sound.groan(pan(z.body.root.position.x, z.body.root.position.z), clamp(1 - z.far / 15, 0.08, 1), KINDS[z.counted].hp > 9 ? 1.7 : 1);
    }
  }

  function hurt(amount, from = 0) {
    if (health <= 0 || mode === 'over') return;
    // the boards take it, and crack
    if (kit.boards > 0 && mode === 'fight') {
      kit.boards--;
      view.shake = 0.6;
      sound.boards(from);
      navigator.vibrate?.(40);
      hud.boards(kit.boards);
      return;
    }
    facts.bitten++;
    health = Math.max(0, Math.round(health - amount * skill.bites));
    view.shake = 1;
    sound.bite();
    self.bitten();
    navigator.vibrate?.(health ? 70 : 300);
    hud.health(health, from);
  }

  // ---------- shooting ----------
  const spot = new THREE.Vector3(),
    chestAt = new THREE.Vector3(),
    line = new THREE.Line3(),
    close = new THREE.Vector3();
  // one tap: one round, or a short burst
  function shoot(x, y) {
    if (!armed() || cooldown > 0 || reload >= 0 || health <= 0) return;
    if (ammo < 1) return void (spare > 0 ? startReload() : strike());
    cooldown = arm.gap;
    burst = null;
    const head = round(x, y);
    count(head);
    if (arm.burst > 1 && ammo > 0) burst = { left: arm.burst - 1, next: 0.075, x, y };
  }
  // nothing left to fire: the gun is still made of metal
  function strike() {
    cooldown = 0.7;
    gun.fire(true);
    view.shake = 0.4;
    self.strike(nearest(3.4) ?? Math.PI + view.yaw);
    const near = dead.filter((z) => z.down < 0 && !z.calm && z.far < 2.7 && (!z.free || walk.sees(z))).sort((a, b) => a.far - b.far)[0];
    if (!near) return void hud.line('', 'No rounds left. Let them come close, and hit them.', 2.2);
    wound({ z: near, part: 'body', away: near.far, where: near.body.hips.getWorldPosition(new THREE.Vector3()).setY(1.2) }, (1.2 * skill.strike) / (arm.body * kit.body));
    if (near.down >= 0 || near.remote) return;
    if (near.free) for (let i = 0; i < 4; i++) walk.knockBack(near);
    else near.far += 0.9;
    near.attack = -1;
  }
  function found(rounds) {
    spare += rounds;
    hud.spare(spare);
  }
  // the rest of a burst climbs a little with each round
  function keepFiring(step) {
    if (!burst || (burst.next -= step) > 0) return;
    if (!armed() || ammo < 1 || reload >= 0 || health <= 0) return void (burst = null);
    burst.next = 0.075;
    burst.y -= 5;
    round(burst.x + (Math.random() - 0.5) * 8, burst.y);
    if (--burst.left < 1) burst = null;
  }
  // everybody the shot could touch, nearest first
  function inLine(wide) {
    const found = [];
    for (const z of dead) {
      if (z.down >= 0 || z.calm || (z.free && !walk.sees(z))) continue;
      z.body.root.updateWorldMatrix(true, true);
      z.body.head.localToWorld(spot.copy(z.body.face).multiplyScalar(0.7));
      z.body.hips.localToWorld(chestAt.set(0, z.kind === 'crawler' ? 0 : -0.5, 0));
      // measured from you, not from the camera behind you
      const away = Math.max(0.4, spot.distanceTo(camera.position) - self.distance),
        size = z.body.model.tall / 1.75;
      const forgive = away * 0.013;
      let part = null;
      if (Math.sqrt(ray.ray.distanceSqToPoint(spot)) < 0.14 * size + forgive) part = 'head';
      else {
        line.set(chestAt, spot);
        const reach = ray.ray.distanceSqToSegment(line.start, line.end, close);
        if (Math.sqrt(reach) < 0.25 * size + forgive + away * wide) part = 'body';
      }
      if (part) found.push({ z, part, away, where: (part === 'head' ? spot : close).clone() });
    }
    return found.sort((a, b) => a.away - b.away);
  }
  function round(x, y) {
    aim.set((x / innerWidth) * 2 - 1, 1 - (y / innerHeight) * 2);
    ammo--;
    facts.shots++;
    gun.fire();
    self.fired(aim);
    sound.shot(gunId);
    muzzle.intensity = arm.quiet ? 0 : arm.cone ? 11 : 7;
    view.shake = Math.max(view.shake, { shotgun: 0.6, revolver: 0.45, crossbow: 0.1 }[gunId] || 0.22);
    // the head follows the hand a little, so a tap near the edge also turns you
    turn(aim.x * -0.13, aim.y * 0.02);
    if (!arm.quiet) walk.shotHeard();
    online.fired();
    ray.setFromCamera(aim, camera);
    const all = inLine(arm.cone || 0);
    // pellets reach everybody in front of the barrel; a bolt goes through; a bullet stops in the first
    const hits = arm.cone ? all.filter((h) => h.away < arm.reach * 2) : all.slice(0, arm.through || 1);
    for (const hit of hits) wound(hit, arm.cone ? clamp(1.25 - hit.away / arm.reach, 0.2, 1) : 1);
    leavesBarrel();
    if (!hits.length || arm.cone) for (let i = arm.cone ? 5 : 1; i--;) strikes(arm.cone ? 0.07 : 0);
    const best = hits.find((h) => h.part === 'head') || hits[0];
    if (best) facts.hits++;
    hud.shot(x, y, best?.part, hits.some((h) => h.z.down >= 0));
    hud.ammo(ammo, false);
    if (ammo < 1) startReload();
    return best?.part === 'head';
  }
  // fire and smoke at the barrel, whichever way you are looked at
  function leavesBarrel() {
    if (self.shown) self.barrel(muzzleAt);
    else gun.barrel(muzzleAt);
    bits.muzzle(muzzleAt, ray.ray.direction, Boolean(arm.cone), arm.quiet);
  }
  // where a round ends that met nobody: a hole, and whatever the thing was made of
  function strikes(wide) {
    if (room.on && mode !== 'out') return;
    way.copy(ray.ray.direction);
    if (wide) way.add(spot.set(Math.random() - 0.5, Math.random() - 0.5, Math.random() - 0.5).multiplyScalar(wide * 2)).normalize();
    const end = strikeAt(camera.position, way, self.distance);
    if (!end) return;
    const at = new THREE.Vector3().copy(end.at), face = new THREE.Vector3().copy(end.face), { low } = end, flat = face.y > 0.5, wet = flat && wetness.value > 0.6;
    bits.impact(spot.copy(at).addScaledVector(face, 0.02), face, low ? 'metal' : wet ? 'wet' : flat ? 'ground' : 'wall', ground(at));
    if (!wet) marks.hole(at, face, low ? 0.06 : 0.09);
  }
  // headshots one after another: every third fills the magazine
  function count(head) {
    chain = head ? chain + 1 : 0;
    facts.chain = Math.max(facts.chain, chain);
    if (!head) return void hud.chain(0);
    navigator.vibrate?.(18);
    if (kit.mend && health < 100 && health > 0) hud.health((health = Math.min(100, health + kit.mend)));
    const full = chain % 3 === 0;
    if (full) {
      ammo = kit.magazine;
      reload = -1;
    }
    if (chain > 1) {
      sound.chain(chain);
      hud.chain(chain, full);
    }
  }
  function wound({ z, part, where, away }, power = 1) {
    if (z.remote) return void strikeOther(z, part === 'head' ? 3 : power, where);
    z.hp -= (part === 'head' ? arm.head : arm.body * kit.body) * power;
    z.hit = 1;
    z.attack = -1;
    if (z.scream > time) {
      z.scream = -1;
      hurry = 0;
    }
    spatter(where, part === 'head' ? 16 : 8, 1.8);
    sound.hit(pan(where.x, where.z), part === 'head');
    if (z.hp > 0) {
      if (KINDS[z.counted].hp > 9) z.hit = 0.25;
      else if (z.free) walk.knockBack(z);
      else if (away < 9) z.far += 0.14;
      if (z.kind !== 'crawler' && z.hit === 1) {
        z.body.play('hit', { rate: 2.1, from: 0.12, fade: 0.07 });
        z.wasBusy = true;
      }
      return;
    }
    fell(z, part, where);
  }
  // one of the dead whom another phone keeps: that one decides what comes of it
  function strikeOther(z, amount, where) {
    z.hit = 1;
    spatter(where, amount > 2 ? 16 : 8, 1.8);
    sound.hit(pan(where.x, where.z), amount > 2);
    z.body.play('hit', { rate: 2.1, from: 0.12, fade: 0.07 });
    online.struck(z, amount);
  }
  function fell(z, part, where) {
    z.down = 0;
    z.body.jaw = 0.3;
    if (z.kind === 'crawler') z.body.play('crawl', { rate: 0, fade: 0.35 });
    else z.body.play(part === 'head' ? 'death' : 'dying', { rate: 1.5, from: 0.25, fade: 0.12 });
    sound.drop(pan(where.x, where.z));
    // the score counts the night's own dead, the same ones for everybody
    if (z.free) return;
    run.result.kills[z.counted] = (run.result.kills[z.counted] || 0) + 1;
    if (part === 'head') run.result.heads++;
    hud.score(scoreOf(run.result));
    // the last one of the hour, and Dinesh, go down slowly
    if (z.counted === 'boss') slowed = 1.1;
    else if (run.coming === 0 && dead.every((d) => d.down >= 0)) slowed = 0.6;
  }
  // ---------- grenades ----------
  const SWING = 0.36;
  function throwGrenade() {
    if (!armed() || grenades < 1 || health <= 0) return;
    walk.shotHeard();
    grenades--;
    facts.thrown++;
    hud.grenades(grenades);
    // towards the nearest one in front, or a little way down the path
    const front = dead.filter((z) => z.down < 0 && Math.abs(Math.sin((z.angle + view.yaw) / 2)) < 0.25).sort((a, b) => a.far - b.far);
    const far = clamp(front[1]?.far ?? front[0]?.far ?? 6, 3, 11),
      angle = front[0] ? front[0].angle : -view.yaw;
    const m = new THREE.Mesh(grenadeMesh.geometry, grenadeLook);
    m.castShadow = true;
    scene.add(m);
    // seen from outside, it leaves when the arm has swung
    m.visible = !self.shown;
    if (self.shown) self.throws(grenadeLook, Math.PI - angle);
    flying.push({ m, t: self.shown ? -SWING : 0, from: new THREE.Vector3(0.2, -0.1, -0.4).applyMatrix4(camera.matrixWorld), to: new THREE.Vector3(walk.me.x + Math.sin(angle) * far, 0.06, walk.me.z - Math.cos(angle) * far) });
    sound.toss();
  }
  function moveGrenades(step) {
    for (const g of flying) {
      const waiting = g.t < 0;
      g.t += step;
      if (g.t < 0) continue;
      if (waiting) {
        if (self.shown) self.hand(g.from);
        g.m.visible = true;
      }
      const k = Math.min(1, g.t / 0.75);
      g.m.position.lerpVectors(g.from, g.to, k);
      g.m.position.y += Math.sin(k * Math.PI) * 1.5;
      g.m.rotation.set(g.t * 9, g.t * 5, 0);
      if (g.t < 1.05) continue;
      g.done = true;
      scene.remove(g.m);
      explode(g.to);
    }
    if (flying.some((g) => g.done)) flying = flying.filter((g) => !g.done);
  }
  function explode(at) {
    blast.position.copy(at).setY(1);
    blast.intensity = 80;
    view.shake = 1;
    sound.blast(pan(at.x, at.z), clamp(1.2 - at.distanceTo(camera.position) / 14, 0.3, 1));
    bits.blast(at, ground(at));
    if (!room.on || mode === 'out') marks.hole(spot.copy(at).setY(ground(at)), UPWARD, 2.6);
    let caught = 0;
    for (const z of dead) {
      if (z.down >= 0) continue;
      const away = z.body.root.position.distanceTo(at);
      if (away > 3.4) continue;
      caught++;
      if (z.remote) {
        strikeOther(z, away < 2.2 ? 3 : 1, z.body.hips.getWorldPosition(new THREE.Vector3()));
        continue;
      }
      z.hp -= away < 2.2 ? 7 : 3;
      z.hit = 1;
      z.attack = -1;
      const where = z.body.hips.getWorldPosition(new THREE.Vector3());
      spatter(where, 10, 2.6);
      if (z.hp <= 0) fell(z, 'body', where);
      else {
        z.wasBusy = true;
        if (z.kind !== 'crawler') z.body.play('hit', { rate: 1.6, fade: 0.08 });
      }
    }
    facts.blast = Math.max(facts.blast, caught);
  }

  function startReload() {
    if (reload >= 0 || ammo === kit.magazine || spare < 1 || !armed()) return;
    reload = 0;
    sound.reload();
    hud.ammo(ammo, true);
  }
  function turn(yaw, pitch, dragged) {
    // in camera mode the phone itself does the turning; dragging still shifts the scene around you
    if (phoneTurns()) {
      if (dragged) view.toYaw += yaw;
      return;
    }
    view.toYaw += yaw;
    if (mode !== 'out' && mode !== 'undead') view.toYaw = clamp(view.toYaw, -TURN_LIMIT, TURN_LIMIT);
    view.toPitch = clamp(view.toPitch + pitch, -0.55, 0.3);
  }

  // ---------- touch: drag to look, tap to shoot; outside, the left thumb walks ----------
  const STICK = 56;
  const fingers = new Map();
  canvas.addEventListener('pointerdown', (e) => {
    sound.wake();
    if (quiet) return void disturb(0.3);
    fingers.set(e.pointerId, { x: e.clientX, y: e.clientY, sx: e.clientX, sy: e.clientY, at: performance.now(), dragged: false, walks: (mode === 'out' || mode === 'undead' || guarding()) && e.clientX < innerWidth * 0.46 && e.clientY > innerHeight * 0.38 && ![...fingers.values()].some((f) => f.walks) });
    canvas.setPointerCapture(e.pointerId);
  });
  canvas.addEventListener('pointermove', (e) => {
    if (quiet) return void (e.pointerType !== 'mouse' && disturb(0.03));
    const f = fingers.get(e.pointerId);
    if (!f) return;
    if (!f.dragged && Math.hypot(e.clientX - f.sx, e.clientY - f.sy) > 12) f.dragged = true;
    if (f.walks) {
      const dx = e.clientX - f.sx,
        dy = e.clientY - f.sy,
        far = Math.max(STICK, Math.hypot(dx, dy));
      walk.stick.x = dx / far;
      walk.stick.y = dy / far;
      hud.stick(f.sx, f.sy, walk.stick.x * STICK, walk.stick.y * STICK);
    } else if (f.dragged && mode === 'fight') turn((e.clientX - f.x) * 0.0052, (e.clientY - f.y) * 0.0034, true);
    else if (f.dragged && (mode === 'out' || mode === 'undead')) turn((e.clientX - f.x) * -0.0075, (e.clientY - f.y) * -0.004, true);
    f.x = e.clientX;
    f.y = e.clientY;
  });
  const lift = (e) => {
    const f = fingers.get(e.pointerId);
    fingers.delete(e.pointerId);
    if (f?.walks) {
      walk.stick.x = walk.stick.y = 0;
      hud.stick(null);
    }
    if (f && !f.dragged && e.type === 'pointerup' && performance.now() - f.at < 450) shoot(e.clientX, e.clientY);
  };
  canvas.addEventListener('pointerup', lift);
  canvas.addEventListener('pointercancel', lift);
  addEventListener('keydown', (e) => {
    if (e.target.closest?.('button,input')) return;
    if (quiet) return void disturb(0.3);
    if (e.key === 'r') startReload();
    if (e.key === 'g') throwGrenade();
    if (e.key === 'ArrowLeft') turn(0.2, 0);
    if (e.key === 'ArrowRight') turn(-0.2, 0);
    if (e.key === 'e' || e.key === 'Enter') hud.press();
    steer(e, 1);
  });
  addEventListener('keyup', (e) => steer(e, 0));
  const held = {};
  function steer(e, down) {
    if (!'wasd'.includes(e.key) || !(mode === 'out' || mode === 'undead' || guarding())) return;
    held[e.key] = down;
    const x = (held.d || 0) - (held.a || 0),
      y = (held.s || 0) - (held.w || 0),
      size = (e.shiftKey ? 2.2 : 1) * (Math.hypot(x, y) || 1);
    walk.stick.x = x / size;
    walk.stick.y = y / size;
  }

  // ---------- the parts of a night ----------
  async function fight(hour) {
    mode = 'fight';
    hud.hour(hour);
    hud.fighting(true, !room.on);
    dog.rested();
    sound.bell();
    const started = time,
      waiting = [...run.night.hours[hour]].sort((a, b) => a.at - b.at);
    if (hour === 2) {
      grenades++;
      hud.grenades(grenades);
    }
    // people who were kept out come back
    for (const lost of run.keptOut.splice(0)) waiting.splice(2, 0, { at: 3, kind: 'walker', angle: 0.2, look: lost.look, pioneer: { name: lost.name, words: 'You heard me knock.' } });
    await until(() => {
      while (waiting.length && time - started > waiting[0].at) {
        const next = waiting.shift();
        if (next.kind === 'boss') hud.line('Dinesh Karki', 'Patient Zero followed your light.', 4);
        const pioneer = next.pioneer || (KINDS[next.kind].hp < 9 && run.roll() < 0.42 ? run.fallen.shift() : null);
        spawn(next, pioneer);
      }
      run.coming = waiting.length;
      return health <= 0 || (!waiting.length && dead.every((z) => z.down >= 0));
    });
    if (health <= 0) throw new Stopped('turned');
    run.result.hour = hour + 1;
    // a box turns up after every hour
    if (hour + 1 < HOURS) found(arm.box);
    if (skill.heal && health < 100) hud.health((health = Math.min(100, health + skill.heal)));
    hud.fighting(false);
    hud.score(scoreOf(run.result));
    await wait(1.1);
  }

  // what the last hour left within reach: the street waits while you choose
  async function supplies(hour) {
    mode = 'ready';
    hud.fighting(false);
    hud.chain(0);
    const id = await hud.pick(finds(run.night.night, hour, kit.taken, health > 90, spare < arm.rounds * 1.5).map((name) => [name, SUPPLIES[name]]), until);
    take(kit, id);
    sound.pickup();
    health = Math.min(100, health + kit.heal);
    grenades += kit.grenades;
    found(arm.box * kit.boxes);
    kit.heal = kit.grenades = kit.boxes = 0;
    // the quiet between hours is enough to reload, from what you carry
    const topped = Math.min(kit.magazine - ammo, spare);
    ammo += topped;
    found(-topped);
    reload = -1;
    hud.kit(kit.magazine, grenades, health, kit.boards);
    hud.ammo(ammo, false);
    await wait(0.35);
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
    visitor = { body: new Body(personFor(name, guest.look)), guest, breathAt: time + 2 };
    // at the door everybody looks like a person: only the knocks, the breath and the stillness tell
    const { body } = visitor;
    if (guest.alive) body.play(body.woman ? 'nervousF' : 'nervous', { from: (guest.look % 40) / 10 });
    else {
      body.play('still', { rate: 0 });
      body.bend('neck', 0, 0, 0.1);
      body.bend('head', 0.04, 0, 0.12);
    }
    body.tick(0);
    body.root.position.set(0, 0, -1.15);
    scene.add(body.root);
    // the peephole always looks onto the street
    world.room(false);
    hud.room(false);
    porchLight.intensity = 9;
    torch.intensity = 3;
    near.intensity = 0.12;
    await wait(0.8);
    await knocks(guest.knocks);
    hud.lens(true);
    hud.dark(false);
    hud.line(name, run.roll.pick(['Please. Open up.', 'I can hear them behind me.', 'It is only me. Let me in.', 'My phone died. Please.']), 4);
    let answer = null;
    hud.ask((open) => {
      answer = open;
    });
    const LONG = 10;
    let left = LONG,
      again = false;
    await until((step) => {
      left -= step;
      hud.clock(left / LONG);
      if (!again && left < 5.4) {
        again = true;
        void knocks(guest.knocks).catch(() => {});
        if (guest.alive) body.play('knock', { rate: 1.5 });
      }
      return answer !== null || left <= 0;
    });
    hud.ask(null);
    const open = answer === true,
      right = open === guest.alive;
    if (right) run.result.knocks++;
    if (open) sound.door();
    hud.dark(true);
    await wait(0.4);
    hud.lens(false);
    remove(visitor.body);
    visitor = null;
    world.room(room.on);
    hud.room(room.on);
    porchLight.intensity = 0;
    torch.intensity = TORCH;
    near.intensity = NEAR;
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

  // out or in: staying in is safe, and the story waits
  function offer(beat) {
    mode = 'ready';
    hud.line('', beat ? `The street is quiet for now. ${beat.goal}${beat.goal.endsWith('.') ? '' : '.'}` : 'The street is quiet for now. There may be something out there you can use.', 30);
    return hud.choose('Go outside', 'Stay in', (check) => until(check)).finally(() => hud.line('', '', 0));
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
    const listener = new Body('girl');
    listener.glow(eyeshine);
    listener.play('walk', { rate: 1.1 });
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
    world.lampOn = !kit.dark;
    torch.intensity = TORCH;
    near.intensity = NEAR;
    if (health <= 0) throw new Stopped('turned');
  }
  function disturb(amount) {
    if (quiet && quiet.left < 9.1) quiet.heard = Math.min(1, quiet.heard + amount);
  }

  // something found, in a box or a drawer
  function gain(what) {
    if (what === 'boards') {
      hud.boards(++kit.boards);
      return void hud.line('', 'Boards and nails. The door will hold one more bite.', 2.4);
    }
    if (what === 'rounds') {
      found(arm.box);
      return void hud.line('', `${arm.box} rounds.`, 1.8);
    }
    if (what === 'grenade') hud.grenades(++grenades);
    else hud.health((health = Math.min(100, health + 25)));
    hud.line('', what === 'grenade' ? 'One more grenade.' : 'You bind the worst of it.', 1.8);
  }

  // ---------- outside ----------
  const walk = createWalk({
    scene,
    camera,
    view,
    hud,
    night: {
      until,
      wait,
      clearDead,
      stride,
      dead: () => dead,
      pace: () => skill.pace,
      hush: () => skill.hush,
      health: () => health,
      spawn: (kind, pioneer) => spawn({ kind, angle: 0, look: Math.floor(Math.random() * 1e6) }, pioneer),
      groan: (z) => sound.groan(pan(z.at.x, z.at.z), 0.9),
      bite: (z) => hurt(KINDS[z.counted].bite, pan(z.at.x, z.at.z)),
      grenade: () => new THREE.Mesh(grenadeMesh.geometry, grenadeLook),
      fire() {
        gun.fire();
        sound.shot(gunId);
        muzzle.intensity = arm.quiet ? 0 : 7;
      },
      film,
      perform,
      finish,
      you: () => (isLoaded(bodyOf(self.who)) ? bodyOf(self.who) : null),
      // whoever a scene needs; it is played without waiting long for them
      fetch: (names) => Promise.race([loadCast(names).then(() => loadFaces(names)).catch(() => {}), new Promise((resolve) => setTimeout(resolve, 4000))]),
      call(who) {
        call.show(who);
        hud.call(call.on ? who : null);
      },
      face(body) {
        film.face(body, camera.position);
        hud.scene(Boolean(body));
      },
      inside(name, lit) {
        world.inside(name, lit);
        sound.weather(name ? null : dressed);
      },
      gain: (what) => gain(what),
    },
  });
  const self = createSelf({ scene });
  const dog = createDog({
    scene,
    night: {
      me: walk.me,
      yaw: () => view.yaw,
      dead: () => dead,
      level: () => room.on,
      bark: (at) => sound.bark(pan(at.x, at.z)),
      growl: (at) => sound.growl(pan(at.x, at.z)),
      // while he has it by the sleeve it can neither walk nor bite
      hold(z, step, held) {
        z.hit = 1;
        z.attack = -1;
        if (held <= step) z.body.play('hit', { rate: 0.8, fade: 0.1 });
        if (!z.free) z.far += 1.7 * step;
        z.hp = Math.max(0.5, z.hp - step * 0.9);
      },
      free(z) {
        z.hit = 0.3;
        z.wasBusy = true;
        z.gait = null;
      },
    },
  });
  // everything about the player that is not the gun: body, sleeves, strengths, dog
  async function dress({ who = 'neighbour', dog: comes = false, behind = false }) {
    skill = skillsOf(who);
    self.want(behind);
    dog.owned(comes);
    await Promise.all([gun.wear(who), self.wear(who), comes && dog.bring()]);
    // your own face, for the scenes you are in; the night does not wait for it
    void loadFaces([bodyOf(who)]).catch(() => {});
    self.carry(gun.copy(), gunId);
  }
  // the fallen who were somebody else: their bodies may arrive during the night
  const fetchFallen = (fallen) => loadCast([...new Set(fallen.filter((f) => !f.mine && f.who && f.who !== 'neighbour').map((f) => bodyOf(f.who, true)))].slice(0, 4)).catch(() => {});
  // from the door to the street and back. story: { state, night, tell } from the screens
  async function goOut(story, bell) {
    const beat = story && nextFor(story.state(), story.night);
    hud.dark(true);
    hud.fighting(false);
    await wait(0.4);
    clearDead();
    world.room(false);
    hud.room(false);
    mode = 'out';
    Object.assign(view, { yaw: 0, toYaw: 0, pitch: -0.05, toPitch: -0.05 });
    torch.intensity = TORCH;
    reload = -1;
    hud.ammo(ammo, false);
    hud.fighting(true);
    const chapter = beat?.chapter ?? Math.floor((story?.state().beat ?? 0) / BEAT_COUNT) * 2;
    const ending = await walk.out({ beat, bell, chapter, fallen: run.fallen, told: (choice) => story.tell(choice), hint: story.hint(), keep: story.keep, kept: story.kept, boards: bell > 0 });
    hud.fighting(false);
    if (health <= 0) throw new Stopped('turned');
    mode = 'fight';
    Object.assign(view, { yaw: 0, toYaw: 0, pitch: -0.05, toPitch: -0.05 });
    world.follow(0, 0);
    world.room(room.on);
    hud.room(room.on);
    return ending;
  }
  // Scenes: shots one after another, each held for as long as its line takes to say. Resolves early if skipped.
  let skipped = false;
  async function show(shots, lines) {
    await prepare();
    tidy();
    mode = 'film';
    skipped = false;
    run = null;
    torch.intensity = near.intensity = 0;
    hud.scene(true);
    sound.ready(lines.map((words) => ['', words]));
    sound.music(true);
    let where;
    try {
      for (const [i, words] of lines.entries()) {
        const shot = shots[i % shots.length], place = shot.place === 'street' ? null : shot.place;
        if (where !== place || !i) world.inside(place);
        where = place;
        if (!place) {
          world.dress(shot.dawn ? 'clear' : dressed);
          if (shot.dawn) world.dawn(shot.dawn);
        }
        film.begin({ ...shot });
        hud.dark(false);
        sound.cut();
        hud.caption('');
        const said = await sound.say('', words);
        if (skipped) break;
        film.lengthen(said ? said + 0.8 : 2 + words.length * 0.055);
        hud.caption(words);
        for (const at of shot.knocks || []) sound.knock(at);
        await until(() => skipped || film.over);
        if (skipped) break;
      }
    } finally {
      sound.hush();
      film.end();
      hud.scene(false);
      hud.caption('');
      home(dressed);
    }
  }
  const skip = () => { skipped = true; sound.hush(); };
  let hurried = false;
  const next = () => { hurried = true; sound.hush(); };
  // A conversation as a film: each line is a take of one or two shots, held for as long as it takes to say.
  // place: told whenever the picture moves indoors (its name) or back to the street (null)
  let set = null;
  async function perform(takes, { hold = false, place = () => {} } = {}) {
    skipped = false;
    // the last choice may have been made in a room
    if (set) place(set);
    hud.scene(true, true);
    try {
      for (const { black, who, words, shots, far } of takes) {
        if (black) {
          hud.caption('');
          hud.dark(true);
          hud.black(true);
          if (!skipped) await wait(1.2);
          continue;
        }
        if (skipped) continue;
        hurried = false;
        if (far) sound.radio();
        const said = await sound.say(who, words);
        if (skipped) continue;
        const long = said ? said + 0.4 : 1.9 + words.length * 0.05;
        hud.caption(words, who);
        for (const [i, shot] of shots.entries()) {
          const where = shot.place === 'street' ? null : shot.place, seconds = shots.length > 1 ? long * (i ? 0.46 : 0.54) : long;
          if (where !== set) {
            world.inside((set = where));
            place(where);
          }
          film.begin({ ...shot, seconds });
          hud.dark(false);
          for (const at of shot.knocks || []) sound.knock(at);
          await until(() => skipped || hurried || film.over);
          if (skipped || hurried) break;
        }
      }
    } catch (error) {
      finish();
      throw error;
    } finally {
      hud.caption('');
      sound.hush();
    }
    // a choice is made looking at whoever asked
    if (!hold || !film.on) finish();
    if (set === null) place(null);
  }
  function finish() {
    film.end();
    if (set) world.inside(null);
    set = null;
    hud.scene(false);
  }

  // a walk of its own, with no night around it and nothing to lose but the walk
  async function stroll({ story, fallen, finish, gun: carried, ...me }) {
    await prepare();
    await carry(carried);
    await dress(me);
    void fetchFallen(fallen);
    tidy();
    run = { result: { hour: 0, survived: false, health: 0, knocks: 0, heads: 0, kills: {} }, roll: Math.random, met: new Map(), fallen: fallen.filter((f) => !f.mine) };
    gun.finish(finish);
    world.dress((dressed = buildNight(story.night).weather));
    sound.weather(dressed);
    hud.start(kit.magazine, grenades, spare);
    try {
      const ending = await goOut(story, 0);
      return { ending };
    } catch (reason) {
      if (!(reason instanceof Stopped)) throw reason;
      if (reason.message !== 'turned') return null;
      mode = 'over';
      turning = 0;
      sound.turned();
      hud.turned(true);
      await wait(2.6);
      return { fell: true };
    } finally {
      hud.stop();
      hud.dark(false);
      sound.weather(null);
    }
  }

  // the gun for the next night; its model comes down the first time it is carried
  async function carry(id) {
    const wanted = GUNS[id] ? id : 'pistol';
    await gun.carry(wanted);
    gunId = wanted;
    arm = GUNS[wanted];
  }

  // the walk after you fall. person: which look and which of tonight's fallen share the street
  const undead = createUndead({
    scene, hud, world, stick: walk.stick,
    view: { position: camera.position, quaternion: camera.quaternion, turn: view },
    night: {
      until, wait, eyes: eyeshine,
      shotFrom(at, away) {
        sound.shot(away > 5 ? 'pistol' : 'revolver');
        view.shake = Math.max(view.shake, 0.7);
        blast.position.set(at.x, 1.5, at.z);
        blast.intensity = 45;
        const { me } = undead.state();
        spatter(spot.set(me.x, 1.25, me.z), 9, 1.6);
        navigator.vibrate?.(50);
      },
    },
  });
  async function turned({ look, names, night, who }) {
    await prepare();
    // you get up as whoever you were
    const mine = who && bodyOf(who, true);
    if (mine) await loadCast([mine]);
    tidy();
    run = null;
    mode = 'undead';
    world.dress((dressed = buildNight(night).weather));
    sound.weather(dressed);
    sound.music(true);
    hud.start(0, 0, 0);
    hud.undead(true);
    torch.color.set('#a9c9dc');
    try {
      return await undead.run({ look, names, who: mine });
    } catch (reason) {
      if (!(reason instanceof Stopped)) throw reason;
      return null;
    } finally {
      hud.undead(false);
      hud.stop();
      sound.hush();
      torch.color.set(torchColour);
      undead.clearUp();
      home(dressed);
    }
  }
  let torchColour = TORCHES.warm.colour;

  // a street with other players on it. Everybody carries the same pistol and is equally strong: nothing bought helps here
  const online = createOnline({
    scene, hud, world, view, walk,
    night: {
      until, wait, nameTag, eyes: eyeshine,
      gun: () => gun.copy(),
      health: () => health,
      spawn: (look, pioneer) => spawn({ kind: 'walker', angle: 0, look }, pioneer),
      take(z) {
        remove(z.body);
        dead = dead.filter((other) => other !== z);
      },
      falls: (z) => fell(z, 'body', z.body.hips.getWorldPosition(new THREE.Vector3())),
      hurt(amount, from, left) {
        hurt(amount, pan(from.x, from.z));
        health = left;
      },
      gain: (what) => gain(what),
      inside(name, lit) {
        world.inside(name, lit);
        sound.weather(name ? null : dressed);
      },
      side(side) {
        const living = side === 'h';
        mode = living ? 'out' : 'undead';
        health = 100;
        hud.fighting(false);
        hud.undead(!living);
        if (living) {
          hud.walking(true);
          hud.fighting(true);
        }
        torch.color.set(living ? torchColour : '#a9c9dc');
      },
      refill() {
        reload = -1;
        ammo = kit.magazine;
        spare = arm.spare;
        grenades = 1;
        hud.kit(kit.magazine, grenades, 100, 0);
        hud.spare(spare);
      },
    },
  });
  async function together({ night, finish, who, behind, ...match }) {
    await prepare();
    await carry('pistol');
    await dress({ who, behind });
    skill = skillsOf('neighbour');
    tidy();
    run = { result: { hour: 0, survived: false, health: 0, knocks: 0, heads: 0, kills: {} }, roll: Math.random, met: new Map(), fallen: [] };
    gun.finish(finish);
    world.dress((dressed = buildNight(night).weather));
    sound.weather(dressed);
    hud.start(kit.magazine, grenades, spare);
    hud.match({ left: null, living: 0, dead: 0 });
    try {
      return await online.run(match);
    } catch (reason) {
      if (!(reason instanceof Stopped)) throw reason;
      return online.state();
    } finally {
      online.clearUp();
      hud.match(null);
      hud.turned(false);
      hud.undead(false);
      hud.fighting(false);
      hud.stop();
      hud.dark(false);
      sound.weather(null);
      torch.color.set(torchColour);
    }
  }

  function tidy() {
    online.clearUp();
    walk.clearUp();
    undead.clearUp();
    // somebody may have left in the middle of a scene
    film.end();
    hud.card(null);
    hud.scene(false);
    film.face(null);
    call.show(null);
    hud.call(null);
    world.follow(0, 0);
    if (visitor) remove(visitor.body);
    for (const g of flying) scene.remove(g.m);
    flying = [];
    marks.clear();
    if (quiet) remove(quiet.listener);
    visitor = quiet = null;
    sleepers = [];
    fingers.clear();
    Object.assign(view, { yaw: 0, pitch: -0.05, toYaw: 0, toPitch: -0.05, shake: 0, sink: 0, roll: 0 });
    kit = newKit(arm.rounds);
    burst = null;
    facts = newFacts();
    chain = slowed = 0;
    ammo = kit.magazine;
    spare = Math.round(arm.spare * skill.spare);
    kit.boards += skill.boards;
    reload = dawning = turning = -1;
    health = 100;
    grenades = GRENADES + skill.grenades;
    hurry = blast.intensity = 0;
    room.recentre();
    world.lampOn = true;
    porchLight.intensity = 0;
    torch.intensity = TORCH;
    near.intensity = NEAR;
    world.dress(dressed);
    world.room(false);
    hud.room(false);
  }

  // Plays a whole night. Resolves with what happened, or null if the player left.
  let posing = false;
  async function play({ night, seed, fallen, survivors, finish, first, story, gun: carried, ...me }) {
    await prepare();
    await carry(carried);
    await dress(me);
    void fetchFallen(fallen);
    tidy();
    const roll = dice(seed + 99);
    const neighbours = [...STORY_NAMES].sort(() => roll() - 0.5);
    const result = { hour: 0, survived: false, health: 0, knocks: 0, heads: 0, kills: {} };
    run = {
      night: buildNight(night),
      visitors: buildVisitors(seed),
      result,
      roll,
      met: new Map(),
      keptOut: [],
      fallen: fallen.filter((f) => !f.mine).sort(() => roll() - 0.5),
      names: [...survivors.sort(() => roll() - 0.5).slice(0, 2), ...neighbours],
    };
    gun.finish(finish);
    const twist = twistOf(night);
    twist.use(kit);
    ammo = kit.magazine;
    grenades += kit.grenades;
    kit.grenades = 0;
    world.lampOn = !kit.dark;
    world.dress((dressed = run.night.weather));
    world.room(room.on);
    hud.room(room.on);
    sound.weather(room.on ? 'fog' : dressed);
    hud.start(kit.magazine, grenades, spare);
    hud.boards(kit.boards);
    hud.dark(false);
    mode = 'ready';
    try {
      if (first) {
        hud.line('', room.on ? `${room.turning ? 'Turn with your phone' : 'Drag to look'}. Tap the dead to shoot. Aim for the head.` : 'Left thumb steps aside from bites. Right thumb looks. Tap to shoot, and aim for the head.', 7);
        await wait(1.5);
      } else if (twist.id !== 'plain') {
        hud.line(twist.name, twist.about, 4.5);
        await wait(2.4);
      }
      if (kit.early) await supplies(HOURS);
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
        if (OUT_AFTER.includes(hour + 1)) {
          const next = nextFor(story.state(), story.night);
          if ((await offer(next)) === 'yes') result.ending = (await goOut(story, 75)) || result.ending;
          hud.dark(false);
          if (result.ending) hud.black(false);
        }
        if (hour + 1 < HOURS) await supplies(hour);
      }
      result.survived = true;
      result.health = health;
      mode = 'over';
      dawning = 0;
      sound.weather(null);
      sound.dawn();
      hud.line('', 'Dawn.', 4);
      // the morning finds you still at the rail. In your own room there is nowhere to look from
      if (!room.on) {
        hud.fighting(false);
        hud.chain(0);
        posing = true;
        film.begin({ from: [1.1, 1.75, -3.3], to: [-0.5, 1.6, -2.7], look: [0, 1.32, 0], fov: 40, seconds: 4.6, light: ['#ffd9ae', 26, [1.8, 2.6, -3.2], [0, 1.2, 0]] });
      }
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
      if (posing) film.end();
      posing = false;
      hud.stop();
      sound.weather(null);
    }
    return { result, facts, met: [...run.met.values()] };
  }

  function leave() {
    const waiting = sleepers;
    sleepers = [];
    waiting.forEach((s) => s.reject(new Stopped('left')));
  }

  // the wardrobe: one survivor, or the dog, alone under the porch light. The shop's own page lies over the lower half
  // at rest, then aiming, two shots, a reload, and at rest again
  let showing = 0;
  function demonstrate(step) {
    const was = showing;
    showing = (showing + step) % 11;
    for (const at of [5.2, 5.7]) if (was < at && showing >= at) model.fire();
    model.tick(step, { facing: 0, aim: showing > 4 && showing < 8.4 ? { yaw: 0.35 } : null, reload: showing > 6.2 && showing < 7.9 ? (showing - 6.2) / 1.7 : -1 });
  }
  let model = null,
    asked = null,
    spun = 0;
  function undress() {
    if (!model) return;
    scene.remove(model.root);
    model.drop?.();
    model = null;
  }
  async function dressing(what) {
    asked = what;
    if (!what) {
      undress();
      return void home(dressed);
    }
    const animal = what === 'sheru';
    const made = animal ? await Dog.load() : await Hero.load(what);
    // tapped past it before it arrived
    if (asked !== what) return void made.drop?.();
    if (mode !== 'dress') {
      tidy();
      mode = 'dress';
      run = null;
      torch.intensity = near.intensity = 0;
      world.inside(null);
    }
    undress();
    model = made;
    spun = 0.35;
    showing = 0;
    if (!animal) {
      if (gun) model.carry(gun.copy(), gunId);
      else model.carry(null, 'pistol');
      // on a turntable, because they turn themselves as well
      const person = model.root;
      model.root = new THREE.Group();
      model.root.add(person);
    }
    model.root.position.set(0, ground({ x: 0, z: -6.4 }), -6.4);
    const pool = new THREE.Mesh(poolShape, poolLook);
    pool.position.y = 0.01;
    pool.scale.setScalar(0.9 / model.root.scale.x);
    model.root.add(pool);
    scene.add(model.root);
    const high = animal ? 0.42 : 0.95, back = animal ? 3 : 4.4;
    film.begin({ from: [0.1, high + 0.2, -6.4 + back], look: [0, high - back * 0.155, -6.4], fov: 40, seconds: 1, light: ['#ffe2c2', 30, [1.9, 3.2, -3.4], [0, 1, -6.4]] });
  }

  // behind the title: a few of the dead cross the street, seen through the peephole
  let visit = 0;
  function home(weather) {
    tidy();
    mode = 'home';
    // look a little down, so the peephole near the top of the screen frames the street
    view.pitch = view.toPitch = -0.2;
    dressed = weather;
    world.dress(weather);
    // in your own room the title is your own room, so you can see that the camera works
    if (room.on) {
      view.pitch = view.toPitch = -0.06;
      world.room(true);
    }
    hud.room(room.on);
    near.intensity = room.on ? 1.2 : 0.5;
    run = { met: new Map(), roll: Math.random };
    const here = (visit += 1);
    loadCast(ON_TITLE.map(([look]) => LOOKS.walker[look])).then(
      () => {
        if (mode !== 'home' || here !== visit) return;
        for (const [look, angle, far] of ON_TITLE) Object.assign(spawn({ kind: 'walker', angle, look }), { far: room.on ? far * 0.72 + 0.8 : far, drift: angle > 0 ? -1 : 1 });
      },
      () => {
        /* an empty street is still a street */
      },
    );
  }

  // ---------- every frame ----------
  let slow = 0,
    counted = 0,
    patience = 3,
    easy = 0,
    tried = false,
    ceiling = 0,
    fixed = null,
    settling = 4,
    level = startLevel();
  function size() {
    const { ratio, samples, moon, shadow, deep, fine, bits: rate } = LEVELS[level], dots = Math.min(devicePixelRatio, ratio);
    renderer.setPixelRatio(dots);
    renderer.setSize(innerWidth, innerHeight, false);
    lens.size(canvas.width, canvas.height, samples, deep);
    bits.rate = rate;
    fineSurfaces(fine);
    world.shadows(moon);
    torch.castShadow = shadow;
    world.specks.material.uniforms.tall.value = canvas.height;
    camera.aspect = innerWidth / innerHeight;
    film.size(camera.aspect);
    bits.uniforms.tall.value = canvas.height * 0.83;
  }
  addEventListener('resize', size);
  size();
  function setLevel(next) {
    level = next;
    patience = 3;
    easy = slow = counted = 0;
    // surfaces built anew take a moment, which says nothing about the phone
    settling = 2;
    size();
  }
  // a phone that can't keep up is drawn lighter
  function keepUp(step) {
    // things still arriving, or a pause, say nothing about the phone either
    if (fixed !== null || step > HITCH || !gun || (mode !== 'fight' && mode !== 'out' && mode !== 'undead')) return;
    if (settling > 0) return void (settling -= step);
    slow += step;
    if (++counted < 75) return;
    const each = slow / counted;
    slow = counted = 0;
    // one bad stretch is a phone doing something else; three in a row is a phone that needs help
    patience = each > TOO_SLOW ? patience - 1 : 3;
    easy = each < STEADY ? easy + 1 : 0;
    if (!patience && (level < WORST - 1 || (level < WORST && each > HARDLY))) {
      // it was tried and did not work, so this is where it stays today
      if (tried) ceiling = level + 1;
      tried = false;
      setLevel(level + 1);
    } else if (easy > 7 && level > ceiling) {
      tried = true;
      setLevel(level - 1);
    } else return void (patience ||= 1);
    keepLevel(level);
  }
  // what the player asked for: 'best', 'light', or 'auto', which finds out for itself
  function quality(what) {
    fixed = { best: 0, light: LIGHT }[what] ?? null;
    const next = fixed ?? startLevel();
    if (next !== level) setLevel(next);
  }

  // the edges glow where something out of view is closing in
  function warnSides() {
    const wide = Math.atan(Math.tan((camera.fov * Math.PI) / 360) * camera.aspect);
    let left = 0,
      right = 0;
    for (const z of dead) {
      if (z.down >= 0 || (z.free && !z.awake)) continue;
      const round = z.angle + view.yaw,
        off = Math.atan2(Math.sin(round), Math.cos(round)),
        danger = clamp(1.25 - z.far / 9, 0.12, 1);
      if (off < -wide) left = Math.max(left, danger);
      if (off > wide) right = Math.max(right, danger);
    }
    hud.sides(left, right);
  }
  // behind the title, back and forth
  function crossStreet(step) {
    for (const z of dead) {
      z.angle += (z.drift * step * 0.36) / z.far;
      if (Math.abs(z.angle) > 0.5) z.drift = z.angle > 0 ? -1 : 1;
      z.body.play('walk', { rate: 1 });
      z.body.jaw = 0.2;
      place(z);
      // turns round slowly at the ends of its walk
      z.facing = (z.facing ?? z.drift) + (z.drift - (z.facing ?? z.drift)) * Math.min(1, step * 1.2);
      z.body.root.rotation.y = -z.angle + z.facing * 1.25;
      z.body.tick(step);
    }
  }
  // the living sway, blink and breathe
  function moveVisitor(step) {
    visitor.body.tick(step);
    if (visitor.body.over) visitor.body.play(visitor.body.woman ? 'nervousF' : 'nervous', { fade: 0.4 });
    if (visitor.guest.breath && time > visitor.breathAt) {
      visitor.breathAt = time + 2.1;
      visitor.body.head.localToWorld(spot.copy(visitor.body.face)).add(new THREE.Vector3(0, -0.075, 0.05));
      bits.breath(spot, way.set(0, 0, 1));
    }
  }
  // it walks along the rail, stops in front of the player, and leaves if nobody makes a sound
  function moveListener(step) {
    quiet.left -= step;
    const t = 1 - quiet.left / 9.5,
      x = (t - 0.5) * 3.4;
    quiet.listener.root.position.set(x * Math.min(1, Math.abs(x) + 0.35), 0, -1.3);
    const facing = clamp(1.4 - Math.abs(t - 0.5) * 6, 0, 1);
    quiet.listener.root.rotation.y = 1.45 * (1 - facing);
    quiet.listener.rate = 1.1 - facing;
    quiet.listener.bend('head', -0.35 - facing * 0.45, Math.sin(time * 0.9) * 0.25, Math.sin(time * 1.4) * 0.35);
    quiet.listener.tick(step);
    quiet.heard = Math.max(0, quiet.heard - step * 0.045);
    hud.heard(quiet.heard);
    if (time > quiet.breathAt) {
      quiet.breathAt = time + 2.7;
      sound.breath(clamp(x * 0.6, -1, 1), 1 - Math.min(1, Math.abs(x)));
    }
  }
  // eyes, torch and gun follow the hand
  // which way the closest of the dead is from you, if any is within this many metres
  function nearest(within) {
    let best = null;
    for (const z of dead) if (z.down < 0 && !z.calm && z.far < (best?.far ?? within) && (!z.free || (z.awake && walk.sees(z)))) best = z;
    const at = best?.body.root.position;
    return at ? Math.atan2(at.x - walk.me.x, at.z - walk.me.z) : null;
  }

  function moveCamera(step) {
    const follow = 1 - Math.exp(-step * 16);
    view.yaw += (view.toYaw - view.yaw) * follow;
    view.pitch += (view.toPitch - view.pitch) * follow;
    view.shake = Math.max(0, view.shake - step * 2.6);
    const jolt = view.shake * view.shake * 0.05,
      atDoor = mode === 'door',
      wanted = atDoor ? 58 : mode === 'home' ? 46 : 62;
    if (camera.fov !== wanted) camera.fov = wanted;
    camera.updateProjectionMatrix();
    camera.position.set(walk.me.x + Math.sin(time * 0.8) * 0.006, walk.me.y + EYE_HEIGHT - view.sink * (1 - self.amount) + Math.sin(time * 1.6) * 0.006 + walk.bobbing * 0.028 + (atDoor ? -0.03 : 0), walk.me.z + (atDoor ? -0.08 : 0));
    // the sky and the lamps go where the picture is
    if (film.on && !world.within) world.follow(film.camera.position.x, film.camera.position.z);
    else if (walk.on) world.follow(walk.me.x, walk.me.z);
    // everywhere you hold a gun you can be seen holding it. The peephole and the quiet hour stay behind your own eyes
    const abroad = mode === 'out', guard = mode === 'fight' || mode === 'ready' || (mode === 'over' && Boolean(run?.result));
    const outside = self.tick(step, {
      here: (abroad && !film.on) || (guard && (posing || !film.on)), posing, me: walk.me, floor: room.on && !abroad ? 0 : ground(walk.me),
      stick: walk.talking || mode === 'over' ? STILL : abroad ? walk.stick : { x: walk.stick.x, y: 0 },
      threat: mode === 'over' ? null : nearest(abroad ? 6.5 : 9), yaw: view.yaw, pitch: view.pitch, pace: abroad ? WALK * skill.pace : SIDESTEP * skill.pace, reload, fallen: turning >= 0,
    });
    if (phoneTurns() && !atDoor) {
      view.yaw = room.aim(camera, view.toYaw);
      camera.rotateX(Math.sin(time * 61) * jolt);
      camera.rotateZ(view.roll);
    } else camera.rotation.set(view.pitch + Math.sin(time * 61) * jolt, view.yaw + Math.cos(time * 53) * jolt, view.roll * (1 - self.amount));
    self.follow(camera, walk.me, room.on && !abroad);
    // the light stays in your hands, in front of your own back
    torch.position.z = 0.1 - (self.distance ? self.distance + 0.4 : 0);
    // and the small one comes with you, or your own back would be a hole in the picture
    near.position.z = nearAt - self.distance * 0.62;
    muzzle.position.z = -0.7 - self.distance;
    if (room.on && mode !== 'out' && mode !== 'undead') {
      world.brightness(room.brightness(time));
      hud.beam(aim, mode === 'quiet');
    }
    // eyes adapt: a pale face or a bare wall at arm's length would be nothing but glare
    if (mode === 'fight' || mode === 'out' || mode === 'home') {
      const closest = dead.reduce((low, z) => (z.down < 0 ? Math.min(low, z.far) : low), 9);
      const full = afoot() ? (walk.indoors() ? clamp(walk.ahead() / 14, 0.025, 0.3) : 0.85) : 1;
      if (afoot()) near.intensity += ((film.on ? 0.35 : walk.indoors() ? clamp(walk.ahead() / 3, 0.15, 0.8) : NEAR) - near.intensity) * follow * 0.4;
      if (film.on) torch.intensity += (5 - torch.intensity) * follow * 0.6;
      else torch.intensity += (TORCH * Math.min(full, clamp((closest - 0.6) / 8, 0.1, 1)) - torch.intensity) * follow * 0.4;
    }
    // the torch leans towards the last place you touched
    torch.target.position.lerp(spot.set(aim.x * 1.6, aim.y * 2 - 0.1, -6), follow * 0.5);
    if (undead.on || online.dead) {
      (undead.on ? undead : online).camera(camera, step);
      // dead eyes need little light, and what there is of it is cold
      torch.intensity = film.on ? 0 : 60;
      near.intensity = 0.7;
    }
    if (gun) gun.root.visible = mode !== 'home' && mode !== 'door' && mode !== 'undead' && !film.on && !outside;
    gun?.tick(time, step, aim, reload, mode === 'quiet' || mode === 'over');
  }

  function tick(step) {
    time += step;
    cooldown -= step;
    keepFiring(step);
    if (mode === 'fight' || mode === 'out') {
      if (reload >= 0 && (reload += step / (arm.reload * kit.reload * skill.reload)) >= 1) {
        reload = -1;
        const taken = Math.min(kit.magazine - ammo, spare);
        ammo += taken;
        found(-taken);
        hud.ammo(ammo, false);
      }
      warnSides();
    }
    walk.tick(step, time);
    undead.tick(step);
    online.tick(step);
    // he waits inside while somebody is at the door, and while something listens
    dog.stay(film.on || online.on ? null : mode === 'out' ? 'walk' : mode === 'fight' || mode === 'ready' ? 'porch' : null);
    dog.tick(step, time);
    sidestep(step);
    film.tick(step);
    call.tick(step);
    room.watch();
    if (model) {
      model.root.rotation.y = spun + Math.sin(time * 0.35) * 0.25;
      if (model.pose) model.pose(step, { sit: Math.sin(time * 0.4) > 0.2 ? 1 : 0, look: Math.sin(time * 0.7) * 0.5, bark: Math.sin(time * 0.9) > 0.995 ? 1 : 0 });
      else demonstrate(step);
    }
    if (mode === 'home') {
      crossStreet(step);
    } else {
      for (const z of dead) moveDead(z, step);
      if (dead.some((z) => z.gone)) dead = dead.filter((z) => !z.gone);
    }
    if (visitor) {
      moveVisitor(step);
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
    weatherBits(step);
    marks.tick(time);
    marks.shown = !(room.on && mode !== 'out');
    moveGrenades(step);
    blast.intensity = Math.max(0, blast.intensity - step * 190);
    muzzle.intensity = Math.max(0, muzzle.intensity - step * 90);

    moveCamera(step);
    look();
    const due = sleepers;
    sleepers = [];
    for (const s of due) {
      if (s.test ? s.test(step) : (s.left -= step) <= 0) s.resolve();
      else sleepers.push(s);
    }
  }
  // the radar: who is about, seen from above. And whether the picture is taken from under a roof
  function look() {
    const bare = room.on && mode !== 'out' && mode !== 'undead', eye = film.on ? film.camera.position : walk.me, on = !film.on && (mode === 'fight' || (mode === 'out' && (walk.on || online.on)) || undead.on);
    if (mode === 'out' && !world.within) world.sheltered(indoors(eye));
    hud.radar(on);
    if (!on) return;
    const marks = online.on ? online.marks() : undead.on ? undead.marks() : walk.on ? walk.marks() : [];
    if (!online.on && !undead.on) for (const z of dead) if (z.down < 0 && !z.gone) marks.push({ x: z.body.root.position.x, z: z.body.root.position.z, kind: !z.calm && (z.free ? z.awake : z.far < 8) ? 'awake' : 'dead' });
    radar.draw(time, { me: undead.on ? undead.state().me : walk.me, yaw: view.yaw, marks, bare, room: online.on ? online.room : walk.room });
  }
  // rain that lands, and what your own feet throw up
  let owed = 0, walked = 0, where = null;
  const feet = new THREE.Vector3();
  function weatherBits(step) {
    const outdoors = mode !== 'door' && !(room.on && mode !== 'out');
    if (outdoors && world.raining) for (owed = Math.min(12, owed + step * 170); owed >= 1; owed--) {
      const far = 0.8 + Math.random() ** 0.7 * 9, turn = view.yaw + (Math.random() - 0.5) * 1.9;
      spot.set(walk.me.x - Math.sin(turn) * far, 0, walk.me.z - Math.cos(turn) * far);
      if (indoors(spot)) continue;
      bits.splash(spot.setY(ground(spot) + 0.015));
    }
    // a room is another place: what lies on the street must not show up on its floor
    if (where !== world.within) marks.clear();
    where = world.within;
    const { me } = walk, moved = Math.hypot(me.x - feet.x, me.z - feet.z);
    if (moved > 1.5) walked = 0;
    else if ((walked += moved) > 0.78) {
      walked = 0;
      if (outdoors) bits.step(spot.set(me.x, ground(me) + 0.03, me.z), world.raining);
    }
    feet.set(me.x, 0, me.z);
    bits.tick(time);
  }
  // where the lights are, as this camera sees them
  const beamEdge = Math.cos(0.5);
  function light(a, eye) {
    const back = eye.matrixWorldInverse, lit = torch.intensity / TORCH, [beam, halo] = world.mist;
    a.torchAt.value.setFromMatrixPosition(torch.matrixWorld).applyMatrix4(back);
    a.torchTo.value.setFromMatrixPosition(torch.target.matrixWorld).applyMatrix4(back).sub(a.torchAt.value).normalize();
    a.torchPower.value.set(lit, beamEdge);
    a.lampAt.value.setFromMatrixPosition(world.lamp.matrixWorld);
    if (a.moist) {
      a.lampAt.value.applyMatrix4(back);
      // from your own eyes the beam is only a veil; from behind you it is a shape
      a.moist.value.set(beam * (0.12 + 0.4 * (film.on ? 0.5 : self.amount)), halo, 0);
    }
    a.lampPower.value = world.lamp.intensity / 60;
  }
  function lightBits(eye) {
    const u = bits.uniforms;
    light(u, eye);
    u.torchPower.value.x *= 2.4;
    u.lampPower.value *= 7;
    const big = blast.intensity > 1;
    u.burstAt.value.copy(big ? blast.position : muzzleAt);
    u.burstPower.value = big ? blast.intensity * 0.05 : muzzle.intensity * 0.12;
  }
  const callBox = document.getElementById('call');
  const draw = () => {
    const eye = film.on ? film.camera : camera;
    eye.updateMatrixWorld();
    lightBits(eye);
    lens.draw(scene, eye, { time, light, hurt: undead.on ? clamp(0.95 - undead.mind, 0, 0.9) : run?.result ? clamp(1 - health / 45, 0, 1) : 0, through: room.on && mode !== 'out' && mode !== 'film' && mode !== 'undead' });
    if (call.on) call.draw(callBox.getBoundingClientRect());
  };
  function loop(now) {
    frame = requestAnimationFrame(loop);
    const real = (now - last) / 1000;
    last = now;
    if (paused || document.hidden) return;
    // a moment of slow motion is measured in the player's time, not the street's
    slowed = Math.max(0, slowed - real);
    tick(Math.min(real, 0.05) * (slowed > 0 ? 0.25 : 1));
    draw();
    keepUp(real);
  }
  frame = requestAnimationFrame(loop);

  return {
    play,
    stroll,
    show,
    skip,
    next,
    // the whole town on one page; false where there is no town to show
    map: () => radar.open(),
    get shared() { return Boolean(online.on); },
    home,
    // through your own eyes, or from behind
    behind: (on) => self.want(on),
    dressing,
    spin: (by) => { spun += by; },
    leave,
    startReload,
    throwGrenade,
    prepare,
    turned,
    together,
    quality,
    torch: (id) => torch.color.set((torchColour = (TORCHES[id] || TORCHES.warm).colour)),
    room,
    pause(on) {
      paused = on;
      if (on) sound.sleep();
      else sound.wake();
    },
    // for the tests and for filming: stop the clock and step it by hand
    debug: {
      hold() {
        cancelAnimationFrame(frame);
      },
      step(seconds) {
        tick(seconds);
      },
      draw,
      state: () => ({
        mode,
        health,
        ammo,
        spare,
        level,
        time,
        reload,
        grenades,
        triangles: renderer.info.render.triangles,
        calls: renderer.info.render.calls,
        dead: dead.filter((z) => z.down < 0).map((z) => ({ far: z.far, angle: z.angle, attack: z.attack, kind: z.kind, name: z.pioneer?.name })),
        yaw: view.yaw,
        me: walk.me.x,
        quiet: Boolean(quiet),
        guest: visitor?.guest,
        result: run?.result,
        walk: walk.state(),
        undead: undead.state(),
        online: online.state(),
        dog: dog.state(),
        self: { who: self.who, back: self.distance },
      }),
      aimAt(i) {
        const z = dead.filter((d) => d.down < 0)[i];
        if (!z) return null;
        turn(-z.angle - view.toYaw, 0);
        view.yaw = view.toYaw;
        camera.rotation.set(view.pitch, view.yaw, 0);
        camera.updateMatrixWorld(true);
        z.body.root.updateWorldMatrix(true, true);
        const p = z.body.head.localToWorld(z.body.face.clone().multiplyScalar(0.7)).project(camera);
        return [((p.x + 1) / 2) * innerWidth, ((1 - p.y) / 2) * innerHeight];
      },
      shoot,
      to: (x, z) => (online.on ? online.to(x, z) : undead.on ? undead.to(x, z) : walk.to(x, z)),
      stick: walk.stick,
      look(yaw) {
        view.toYaw = view.yaw = yaw;
      },
    },
  };
}
