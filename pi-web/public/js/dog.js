// Sheru. He has bones but no recorded movement, so his walk, his sitting down and his bark are worked out here.
// On the street he keeps to your side and holds whatever comes for you. On the porch he does it once an hour.
import * as THREE from 'three';
import { mesh, picture } from './models.js';
import { weathered } from './surface.js';
import { clear, ground, slide } from './town.js';

const between = (a, b) => Math.hypot(a.x - b.x, a.z - b.z);
const clamp = (v, low, high) => Math.max(low, Math.min(high, v));
const turnBy = (from, to) => Math.atan2(Math.sin(to - from), Math.cos(to - from));

// the animal itself: call pose with how fast he goes, how far he has sat down, and how wide his mouth is
export class Dog {
  static async load() {
    const [{ geometry, heading }, map] = await Promise.all([mesh('dog'), picture('dog')]);
    return new Dog(geometry, heading, map);
  }
  constructor(geometry, { rest, parents, names }, map) {
    this.root = new THREE.Group();
    this.bones = rest.map((p, i) => {
      const bone = new THREE.Bone();
      bone.position.fromArray(p);
      if (parents[i] >= 0) bone.position.sub(new THREE.Vector3().fromArray(rest[parents[i]]));
      return bone;
    });
    this.bones.forEach((bone, i) => { if (parents[i] >= 0) this.bones[parents[i]].add(bone); });
    this.at = Object.fromEntries(names.map((n, i) => [n, this.bones[i]]));
    this.high = rest[0][1];
    this.skin = new THREE.SkinnedMesh(geometry, weathered(new THREE.MeshStandardMaterial({ map, roughness: 0.85 }), 'skin'));
    this.skin.add(this.bones[0]);
    this.skin.bind(new THREE.Skeleton(this.bones, rest.map((p) => new THREE.Matrix4().makeTranslation(-p[0], -p[1], -p[2]))), new THREE.Matrix4());
    this.skin.castShadow = true;
    this.skin.frustumCulled = false;
    this.root.add(this.skin);
    Object.assign(this, { step: 0, sit: 0, mouth: 0, look: 0, time: 0, pull: 0 });
  }
  // speed in metres a second; sit, bark and pull (teeth in somebody's sleeve) from 0 to 1; look: radians to his left
  pose(time, { speed = 0, sit = 0, bark = 0, look = 0, pull = 0 }) {
    const ease = Math.min(1, time * 7), b = this.at;
    this.time += time;
    this.sit += (sit - this.sit) * Math.min(1, time * 4.5);
    this.mouth += (Math.max(bark, pull * 0.35, speed > 2 ? 0.35 : 0.08) - this.mouth) * Math.min(1, time * 18);
    this.look += (look - this.look) * ease;
    this.pull += (pull - this.pull) * ease;
    this.step += speed * time * 4.6;
    const s = this.sit, p = this.pull, swing = clamp(speed / 3.2, 0, 1) * 0.62 * (1 - s), breath = Math.sin(this.time * (speed > 1 ? 9 : 4.4));
    // sitting: the front stays up on straight legs while the back folds under him
    b.Pelvis.position.y = this.high - s * 0.3 + p * 0.03 - swing * 0.03 + Math.abs(Math.sin(this.step)) * swing * 0.045;
    b.Pelvis.rotation.x = -s * 0.52 + p * 0.1;
    for (const [front, back, phase] of [['L', 'R', 0], ['R', 'L', Math.PI]]) {
      const go = Math.sin(this.step + phase), lift = Math.max(0, Math.cos(this.step + phase));
      b[`${front}UpperArm`].rotation.x = -go * swing + s * 0.42 - p * 0.4;
      b[`${front}Forearm`].rotation.x = lift * swing * 1.5 + s * 0.1 + p * 0.3;
      b[`${front}Hand`].rotation.x = lift * swing * 1.1;
      b[`${back}Thigh`].rotation.x = -go * swing * 0.85 - s * 0.72 + p * 0.3;
      b[`${back}Calf`].rotation.x = lift * swing * 1.1 + s * 1.62;
      b[`${back}Foot`].rotation.x = -lift * swing * 0.7 - s * 1.05;
      b[`${back}Toe0`].rotation.x = s * 0.7;
    }
    b.Spine2.rotation.y = Math.sin(this.step) * swing * 0.05;
    b.Neck.rotation.x = s * 0.24 + p * 0.35;
    b.Neck1.rotation.set(-0.12 + s * 0.1 - this.mouth * 0.16 + breath * 0.008, this.look * 0.5, 0);
    b.Head.rotation.set(s * 0.18 - bark * 0.18, this.look * 0.5 + Math.sin(this.time * 23) * p * 0.22, 0);
    b.Mouth.rotation.x = this.mouth * 0.55 + Math.max(0, breath) * 0.05;
    for (const ear of ['EarL', 'EarR']) b[ear].rotation.x = -clamp(speed / 5, 0, 0.5) - p * 0.3;
    const wag = Math.sin(this.time * (s > 0.5 ? 7 : 5)) * (p > 0.3 ? 0.05 : 0.3);
    b.Tail.rotation.set(s * 0.4 + 0.25 + clamp(speed / 6, 0, 0.5), wag, 0);
    b.Tail1.rotation.y = wag * 0.7;
    b.Tail2.rotation.y = wag * 0.5;
  }
}

const HEEL = { side: 0.5, ahead: 1.7 }, PORCH = { x: -0.8, z: -3.7 };
const FAST = 5.2, HOLD = 1.9, REST = 12;

// night: what night.js lends him: dead(), hold(one, seconds), free(one), me, yaw(), bark(at), growl(at)
export function createDog({ scene, night }) {
  let dog = null, asked = false, place = null, next = 0, target = null, held = 0, idle = 0, facing = 0, speed = 0, bark = 0, warned = 0, fresh = true;
  const at = { x: 0, z: 0 };

  function shout(now) {
    bark = 1;
    night.bark(at);
    warned = now + 3.2;
  }
  // runs towards a point and says how far it still is
  function run(to, most, time) {
    const away = between(at, to), wanted = Math.min(most, away * 4.5);
    speed += (wanted - speed) * Math.min(1, time * 8);
    if (away > 0.06) {
      const go = Math.min(away, speed * time);
      facing += turnBy(facing, Math.atan2(to.x - at.x, to.z - at.z)) * Math.min(1, time * 9);
      at.x += ((to.x - at.x) / away) * go;
      at.z += ((to.z - at.z) / away) * go;
    }
    return away;
  }
  const alive = (z) => z.down < 0 && !z.gone && !z.calm;

  function choose(now) {
    if (now < next) return null;
    if (place === 'porch') return fresh ? night.dead().filter((z) => alive(z) && !z.free && z.far < 2.9 && z.counted !== 'boss').sort((a, b) => a.far - b.far)[0] : null;
    return night.dead().filter((z) => alive(z) && z.free && z.awake && z.far < 5.2 && clear(at, z.at)).sort((a, b) => a.far - b.far)[0];
  }

  return {
    async bring() { dog ||= await Dog.load(); },
    get here() { return Boolean(place); },
    // where he is wanted: 'walk', 'porch' or null
    stay(where) {
      const wanted = dog && asked ? where : null;
      if (wanted === place) return;
      if (target) night.free(target);
      target = null;
      if (dog) wanted ? scene.add(dog.root) : scene.remove(dog.root);
      place = wanted;
      speed = held = 0;
      if (place === 'porch') Object.assign(at, PORCH);
      else if (place) Object.assign(at, { x: night.me.x + HEEL.side, z: night.me.z - HEEL.ahead });
      facing = Math.PI;
    },
    owned(yes) { asked = yes; },
    // a new hour, and he is ready again
    rested() { fresh = true; },
    tick(time, now) {
      if (!place) return;
      const { me } = night, yaw = night.yaw();
      bark = Math.max(0, bark - time * 4.5);
      if (target && (!alive(target) || !night.dead().includes(target))) { target = null; next = now + 3; }
      if (!target && (target = choose(now) || null)) { shout(now); held = 0; }
      let pull = 0, look = 0, sit = 0;
      if (target) {
        const p = target.body.root.position;
        // stops at arm's length, on his own side of it
        const gap = between(at, p) || 1, spot = { x: p.x + ((at.x - p.x) / gap) * 0.62, z: p.z + ((at.z - p.z) / gap) * 0.62 };
        // once he has it he doesn't let go because it staggers
        if (run(spot, FAST, time) < (held ? 0.9 : 0.35)) {
          pull = 1;
          facing += turnBy(facing, Math.atan2(p.x - at.x, p.z - at.z)) * Math.min(1, time * 10);
          if (!held) night.growl(at);
          held += time;
          night.hold(target, time, held);
          if (held > HOLD) {
            night.free(target);
            target = null;
            next = now + REST;
            if (place === 'porch') fresh = false;
          }
        } else if (between(at, me) > 9) target = null;
      } else {
        const s = Math.sin(yaw), c = Math.cos(yaw);
        const home = place === 'porch' ? PORCH : { x: me.x + HEEL.side * c - HEEL.ahead * s, z: me.z - HEEL.side * s - HEEL.ahead * c };
        // a door closed between you, or you ran: he is simply there again
        if (place === 'walk' && between(at, me) > 7) Object.assign(at, slide({ x: me.x + s * 0.8, z: me.z + c * 0.8 }, 0.25));
        const away = between(at, home);
        if (away > (speed > 0.2 ? 0.12 : 0.5)) { run(home, place === 'porch' ? 2.4 : 4.4, time); idle = 0; }
        else {
          speed *= 1 - Math.min(1, time * 10);
          idle += time;
          const near = night.dead().filter(alive).sort((a, b) => a.far - b.far)[0], to = near && near.far < 8 ? near.body.root.position : null;
          const ahead = to ? Math.atan2(to.x - at.x, to.z - at.z) : yaw + Math.PI;
          facing += turnBy(facing, ahead) * Math.min(1, time * 3);
          look = clamp(turnBy(facing, ahead), -0.7, 0.7);
          // tells you about one you may not have seen
          if (near && now > warned && near.far < (place === 'porch' ? 4 : 7) && Math.abs(turnBy(yaw + Math.PI, Math.atan2(near.body.root.position.x - me.x, near.body.root.position.z - me.z))) > 0.6) shout(now);
          sit = idle > (place === 'porch' ? 0.4 : 2.2) && !(near && near.far < 3) ? 1 : 0;
        }
      }
      if (place === 'walk') {
        slide(at, 0.25);
        // never under your feet
        const near = between(at, me);
        if (near < 0.55 && near > 0.01) { at.x += ((at.x - me.x) / near) * (0.55 - near); at.z += ((at.z - me.z) / near) * (0.55 - near); }
      }
      dog.root.position.set(at.x, place === 'porch' && night.level() ? 0 : ground(at), at.z);
      dog.root.rotation.y = facing;
      dog.pose(time, { speed, sit, bark, look, pull });
    },
    state: () => place && { place, x: at.x, z: at.z, holding: Boolean(target && held), fresh, speed },
  };
}
