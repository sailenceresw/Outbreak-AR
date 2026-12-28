// Whoever you are, as a whole person: legs from motion capture, and arms worked out here, because no recording knows which
// gun you carry. Both hands really hold it, let go of it to reload, throw or strike, and take it up again.
// Used by the game in third person, by the shop, and at dawn.
import * as THREE from 'three';
import { Body, bodyOf, loadCast, mesh } from './models.js';

const clamp = (v, low, high) => Math.max(low, Math.min(high, v));
const smooth = (k) => k * k * (3 - 2 * k);
const mix = (a, b, k) => a.map((v, i) => v + (b[i] - v) * k);
const turnBy = (from, to) => Math.atan2(Math.sin(to - from), Math.cos(to - from));
const V = (x = 0, y = 0, z = 0) => new THREE.Vector3(x, y, z);
const UP = V(0, 1, 0);

// Where each gun is held, in its own measure: barrel towards -z, up is y. grip: the middle of the handle; fore: under the
// barrel, or null when the left hand closes round the right; feed: where rounds go in; bolt: what is pulled afterwards
const HOLDS = {
  pistol: { grip: [0, -0.042, 0.05], feed: [0, -0.115, 0.056], bolt: [0, 0.05, 0.05], muzzle: [0, 0.032, -0.19], flash: 0.3 },
  revolver: { grip: [0, -0.04, 0.043], feed: [0, 0, -0.045], bolt: null, muzzle: [0, 0.03, -0.23], flash: 0.36 },
  shotgun: { grip: [0, -0.024, 0.062], fore: [0, -0.046, -0.225], feed: [0, -0.05, -0.09], bolt: [0, -0.046, -0.15], muzzle: [0, 0, -0.58], flash: 0.6 },
  smg: { grip: [0, -0.04, 0.05], fore: [0, 0.018, -0.15], feed: [0, -0.13, -0.055], bolt: [0, 0.09, 0], muzzle: [0, 0.05, -0.24], flash: 0.3 },
  crossbow: { grip: [0, -0.034, 0.05], fore: [0, -0.035, -0.26], feed: [0, 0.05, -0.12], bolt: [0, 0.05, 0.02], muzzle: [0, 0.03, -0.48], flash: 0 },
  rifle: { grip: [0, -0.04, 0.06], fore: [0, 0.03, -0.2], feed: [0, -0.13, -0.07], bolt: [0, 0.07, 0.07], muzzle: [0, 0.055, -0.47], flash: 0.34 },
};
// The handle of the gun from the body: right, below the shoulders, ahead; then the barrel's yaw to the left, pitch, roll
const STANCE = {
  short: { aim: [0.17, -0.05, 0.46, 0, 0, 0], ready: [0.1, -0.33, 0.33, 0.2, -0.62, 0.06], load: [0.22, -0.1, 0.31, 0.35, 0.3, 0.45], lift: [0.24, 0.24, 0.12, 0, 1.1, 0], blow: [0, -0.1, 0.56, 0.35, -0.6, 0], blade: 0.38 },
  long: { aim: [0.17, -0.09, 0.25, 0, 0, 0], ready: [0.17, -0.3, 0.19, 0.72, -0.42, 0.18], load: [0.24, -0.16, 0.26, 0.35, 0.32, 0.4], lift: [0.2, 0.12, 0.12, 0.4, 0.9, 0.5], blow: [0.02, -0.12, 0.42, 0.9, -0.2, 0.9], blade: 0.62 },
};
// how far each finger closes, joint by joint: thumb, index, then the other three
const FIST = [[0.25, 0.35, 0.5], [0.5, 0.75, 0.45], [1.0, 1.2, 0.7], [1.05, 1.25, 0.75], [1.1, 1.25, 0.75]];
const CRADLE = [[0.1, 0.2, 0.2], [0.7, 0.75, 0.45], [0.75, 0.8, 0.5], [0.8, 0.85, 0.5], [0.85, 0.9, 0.55]];
const LOOSE = [[0.05, 0.12, 0.12], [0.18, 0.25, 0.15], [0.26, 0.32, 0.2], [0.32, 0.36, 0.24], [0.36, 0.4, 0.26]];

const FLASH = new THREE.PlaneGeometry(1, 1);
const magazineLook = new THREE.MeshStandardMaterial({ color: '#1b1c1e', roughness: 0.5, metalness: 0.6 });

export class Hero {
  static async load(who) {
    await loadCast([bodyOf(who)]);
    return new Hero(who);
  }
  constructor(who) {
    this.who = who;
    this.body = new Body(bodyOf(who));
    this.root = this.person = this.body.root;
    Object.assign(this, { legs: 0, twist: 0, look: 0, up: 0, kick: 0, flinch: 0, blow: -1, toss: -1, down: false, tense: 0, side: 0, time: 0, gun: null, id: 'pistol' });
    const { rest, names } = this.body.model.heading, at = (n) => V().fromArray(rest[names.indexOf(n)]);
    this.shoulder = at('armR').y;
    this.chest = at('chest');
    this.hip = at('hips').y;
    // the shape of each arm and hand while it rests: which way the fingers point, where the palm looks
    this.arms = Object.fromEntries(['L', 'R'].map((s) => {
      const hand = at(`hand${s}`), fingers = at(`${s}20`).sub(hand).normalize();
      const across = at(`${s}10`).sub(at(`${s}40`));
      across.addScaledVector(fingers, -across.dot(fingers)).normalize();
      const palm = V().crossVectors(fingers, across).multiplyScalar(s === 'R' ? -1 : 1);
      const frame = new THREE.Quaternion().setFromRotationMatrix(new THREE.Matrix4().makeBasis(fingers, across, palm.clone().multiplyScalar(s === 'R' ? -1 : 1)));
      return [s, {
        s, upper: at(`arm${s}`).distanceTo(at(`fore${s}`)), fore: at(`fore${s}`).distanceTo(hand),
        armWay: at(`fore${s}`).sub(at(`arm${s}`)).normalize(), foreWay: hand.clone().sub(at(`fore${s}`)).normalize(),
        unframe: frame.invert(), curl: V().crossVectors(fingers, palm).normalize(), thumb: at(`${s}01`).sub(at(`${s}00`)).normalize(), palm,
        wrist: V(), turn: new THREE.Quaternion(), weight: 0, grip: LOOSE.map((f) => [...f]), wanted: LOOSE,
      }];
    }));
    // what the gun is on its way to, and where it is now
    this.now = { at: V(-0.1, this.shoulder - 0.35, 0.3), turn: new THREE.Quaternion().setFromAxisAngle(UP, Math.PI) };
    this.holder = new THREE.Group();
    this.holder.scale.setScalar(1 / this.body.model.scale);
    this.body.at.handR.add(this.holder);
    this.flash = new THREE.Mesh(FLASH, new THREE.ShaderMaterial({
      transparent: true, depthWrite: false, side: THREE.DoubleSide, blending: THREE.AdditiveBlending, uniforms: { power: { value: 0 }, spin: { value: 0 } },
      vertexShader: 'varying vec2 u; void main(){ u = uv * 2. - 1.; vec4 p = modelViewMatrix * vec4(0., 0., 0., 1.); p.xy += position.xy * length(modelMatrix[0].xyz); gl_Position = projectionMatrix * p; }',
      fragmentShader: 'varying vec2 u; uniform float power, spin; void main(){ float r = length(u), a = atan(u.y, u.x) + spin; float f = max(0., pow(abs(cos(a * 2.5)), 4.) * .7 + .3 - r) * 1.8 + max(0., .35 - r) * 4.; gl_FragColor = vec4(vec3(1., .62, .26) * f * power * 2.4, 1.); }',
    }));
    this.flash.visible = false;
    this.holder.add(this.flash);
    this.spareMag = new THREE.Mesh(new THREE.BoxGeometry(0.024, 0.1, 0.04), magazineLook);
    this.spareMag.visible = false;
    this.bomb = null;
    for (const thing of [this.spareMag]) this.body.at.handL.add(thing);
    this.place(0, 0, 0);
  }

  // gun: a copy that belongs to this person
  carry(gun, id) {
    if (this.gun) this.holder.remove(this.gun);
    this.gun = gun;
    this.id = HOLDS[id] ? id : 'pistol';
    this.hold = HOLDS[this.id];
    this.stance = this.hold.fore ? STANCE.long : STANCE.short;
    if (!gun) return;
    gun.position.set(0, 0, 0);
    gun.quaternion.identity();
    this.holder.add(gun);
    // the pistol's own magazine comes out while reloading
    this.magazine = this.id === 'pistol' ? gun.children[0]?.children[1] : null;
    this.flash.position.fromArray(this.hold.muzzle);
    this.flash.scale.setScalar(this.hold.flash || 0.001);
  }
  async pocket() { this.bombMesh ||= await mesh('grenade'); }

  fire() {
    this.kick = 1;
    this.tense = 1.7;
    this.flash.material.uniforms.power.value = this.hold.flash ? 1 : 0;
    this.flash.material.uniforms.spin.value = Math.random() * 6;
  }
  strike() { this.blow = 0; this.tense = 1.2; }
  throws(look) {
    this.toss = 0;
    if (!this.bombMesh) return;
    this.bomb ||= new THREE.Mesh(this.bombMesh.geometry, look);
    this.body.at.handL.add(this.bomb);
  }
  bitten() { this.flinch = 1; }
  fall() {
    if (this.down) return;
    this.down = true;
    this.body.play('death', { fade: 0.15 });
  }
  stand() { this.down = false; }
  place(x, y, z) { this.person.position.set(x, y, z); }
  // turns at once, for a first look
  face(yaw) { this.legs = this.look = yaw; this.twist = 0; }

  // Where the left hand is during a reload, k from 0 to 1, as a mix of places
  loading(k, spots) {
    const path = [[0, 'home'], [0.16, 'feed'], [0.34, 'pocket'], [0.42, 'pocket'], [0.58, 'feed'], [0.66, 'feed'], [0.8, spots.bolt ? 'bolt' : 'feed'], [0.88, spots.bolt ? 'pulled' : 'feed'], [1, 'home']];
    const i = Math.max(0, path.findIndex(([t]) => t >= k) - 1), [a, from] = path[i], [b, to] = path[i + 1];
    return [spots[from], spots[to], smooth(clamp((k - a) / (b - a), 0, 1))];
  }

  // aim: { yaw, pitch } in the world to point the gun there, or null to let it hang. walk: { speed, way } with way the
  // direction in the world. facing: where to turn while standing. reload: 0 to 1, or -1
  tick(time, { aim = null, pitch = 0, walk = null, facing = this.look, reload = -1 } = {}) {
    const { body, person: root } = this;
    this.time += time;
    if (this.down) {
      body.hold = null;
      for (const bone of ['chest', 'spine', 'head']) body.bend(bone);
      this.holder.visible = this.body.time < 0.35;
      this.spareMag.visible = false;
      root.rotation.y = this.legs;
      return void body.tick(time);
    }
    this.holder.visible = true;
    const ease = (speed) => 1 - Math.exp(-time * speed);
    this.kick = Math.max(0, this.kick - time * (this.stance === STANCE.long ? 6 : 8));
    this.flinch = Math.max(0, this.flinch - time * 2.4);
    const power = this.flash.material.uniforms.power;
    power.value = Math.max(0, power.value - time * 15);
    this.flash.visible = power.value > 0.02;
    if (this.blow >= 0 && (this.blow += time / 0.55) >= 1) this.blow = -1;
    if (this.toss >= 0 && (this.toss += time / 0.6) >= 1) this.toss = -1;

    const speed = walk?.speed > 0.15 ? walk.speed : 0, step = { aim, pitch, walk, facing, reload, speed, ease };
    const back = this.turnLegs(step);
    this.playLegs(speed, back, step.lag);
    this.turnWaist(step);
    this.moveGun(step);
    this.moveHands(step);
    root.updateWorldMatrix(true, false);
    for (const arm of [this.arms.L, this.arms.R]) this.reach(arm, ease(14), aim);
    body.tick(time);
  }

  // which way the legs point; returns -1 when they walk backwards
  turnLegs(step) {
    const { aim, walk, facing, speed, ease } = step;
    this.up += ((aim ? 1 : 0) - this.up) * ease(aim ? 13 : 5);
    if (aim) this.look += turnBy(this.look, aim.yaw) * ease(16);
    let wanted = aim ? aim.yaw - this.stance.blade : facing, back = 1;
    if (speed) {
      wanted = walk.way;
      // with the gun up you walk backwards rather than turn your back on them
      if (aim && Math.abs(turnBy(aim.yaw, walk.way)) > 1.9) {
        wanted = walk.way + Math.PI;
        back = -1;
      }
    }
    const lag = turnBy(this.legs, wanted);
    // standing, small differences are left to the waist
    if (speed || Math.abs(lag) > 0.5 || this.turning) {
      this.turning = Math.abs(lag) > 0.06;
      this.legs += lag * ease(speed ? 11 : 7);
    }
    if (!aim) this.look += turnBy(this.look, speed ? this.legs : facing) * ease(6);
    step.lag = lag;
    return back;
  }
  playLegs(speed, back, lag) {
    const { body } = this;
    const f = body.woman ? 'F' : '';
    if (speed > 1.9) body.play(`jog${f}`, { rate: (back * speed) / 3.4, fade: 0.2 });
    else if (speed) body.play(`stroll${f}`, { rate: (back * speed) / 1.5, fade: 0.22 });
    else if (this.turning && Math.abs(lag) > 0.35) body.play(`stroll${f}`, { rate: 0.9, fade: 0.15 });
    else body.play(`rest${f}`, { rate: 1 + this.up * 0.4, fade: 0.28 });
  }
  turnWaist(step) {
    const { body } = this, { pitch, speed, ease } = step;
    const across = turnBy(this.legs, this.look), waist = clamp(across - this.up * this.stance.blade, -1.25, 1.25) * (0.35 + 0.65 * this.up);
    this.twist += (waist - this.twist) * ease(12);
    const lean = this.up * 0.1 + (speed > 1.9 ? 0.06 : 0) + this.flinch * 0.32 - this.kick * 0.05 + (this.blow >= 0 ? Math.sin(this.blow * Math.PI) * 0.3 : 0);
    body.bend('spine', lean * 0.4, this.twist * 0.4, 0);
    body.bend('chest', lean * 0.6 - pitch * 0.25 * this.up, this.twist * 0.6, this.flinch * 0.16);
    body.bend('head', -lean * 0.8 - pitch * 0.4, clamp(across - this.twist, -1.1, 1.1), -this.up * (this.stance === STANCE.long ? 0.13 : 0.05));
    this.person.rotation.y = this.legs;
    step.across = across;
  }
  // where the gun should be for what is being done with it, and how far into a reload that is
  gunPose(reload) {
    const s = this.stance;
    let pose = mix(s.ready, s.aim, this.up);
    const loads = reload >= 0 ? smooth(clamp(Math.min(reload, 1 - reload) / 0.13, 0, 1)) : 0;
    pose = mix(pose, s.load, loads);
    if (this.blow >= 0) {
      const k = this.blow;
      pose = k < 0.4 ? mix(pose, s.lift, smooth(k / 0.4)) : k < 0.62 ? mix(s.lift, s.blow, smooth((k - 0.4) / 0.22)) : mix(s.blow, pose, smooth((k - 0.62) / 0.38));
    }
    return [pose, loads];
  }
  moveGun(step) {
    const { pitch, across, ease, reload } = step, [pose, loads] = this.gunPose(reload);
    // breathing, the bob of a run, and what the shot does to it
    const bob = V().copy(this.at('chest')).sub(this.chest), k2 = this.kick * this.kick;
    const [right, high, fore, yaw, tilt, roll] = pose, s = this.stance, point = this.up * (1 - loads), turned = this.twist + point * (across - this.twist);
    const spot = V(-right, 0, fore - k2 * (s === STANCE.long ? 0.045 : 0.07)).applyAxisAngle(UP, turned);
    spot.y = this.shoulder + high + point * Math.tan(clamp(pitch, -0.7, 0.7)) * 0.42 + k2 * 0.02 - this.flinch * 0.08 + Math.sin(this.time * 1.7) * 0.004;
    spot.addScaledVector(bob, 0.9);
    const turn = new THREE.Quaternion().setFromEuler(new THREE.Euler(tilt + pitch * point + k2 * (s === STANCE.long ? 0.1 : 0.3), Math.PI + turned + yaw, roll, 'YXZ'));
    const settle = ease(this.blow >= 0 ? 40 : this.kick > 0.3 ? 30 : 15);
    this.now.at.lerp(spot, settle);
    this.now.turn.slerp(turn, settle);
    step.turned = turned;
  }
  // the left hand while it reloads
  loadingHand(reload, home, { on, ahead, above, aside }) {
    const inwards = V().copy(aside).addScaledVector(ahead, 0.35).normalize();
    const bolt = this.hold.bolt && on(this.hold.bolt);
    const spots = {
      home, feed: { at: on(this.hold.feed), way: inwards, palm: above.clone(), deep: 0.09, thick: 0.03 },
      pocket: { at: V(0.2, this.hip + 0.02, 0.1).applyAxisAngle(UP, this.twist * 0.4), way: V(0.05, -0.92, 0.2).normalize(), palm: V(-1, 0, 0), deep: 0.08, thick: 0.02 },
      bolt: bolt && { at: bolt, way: inwards, palm: above.clone().negate(), deep: 0.08, thick: 0.02 },
      pulled: bolt && { at: bolt.clone().addScaledVector(ahead, -0.075), way: inwards, palm: above.clone().negate(), deep: 0.08, thick: 0.02 },
    };
    const [a, b, k] = this.loading(reload, spots);
    return { at: a.at.clone().lerp(b.at, k), way: a.way.clone().lerp(b.way, k).normalize(), palm: a.palm.clone().lerp(b.palm, k).normalize(), deep: a.deep + (b.deep - a.deep) * k, thick: a.thick + (b.thick - a.thick) * k };
  }
  // and while it throws
  throwingHand(home, turned) {
    const k = this.toss, drawn = V(0.34, this.shoulder + 0.12, -0.2), gone = V(0.1, this.shoulder + 0.2, 0.58), low = V(0.16, this.shoulder - 0.3, 0.4);
    const p = k < 0.42 ? home.at.clone().lerp(drawn, smooth(k / 0.42)) : k < 0.68 ? drawn.clone().lerp(gone, smooth((k - 0.42) / 0.26)) : gone.clone().lerp(low, smooth((k - 0.68) / 0.32));
    p.applyAxisAngle(UP, turned);
    return { at: p, way: V(0, k < 0.5 ? 0.9 : 0.35, k < 0.5 ? -0.3 : 0.9).normalize().applyAxisAngle(UP, turned), palm: V(-0.2, k < 0.5 ? 0.3 : -0.9, k < 0.5 ? 0.9 : 0.35).normalize().applyAxisAngle(UP, turned), deep: 0.05, thick: 0.02 };
  }
  moveHands(step) {
    const { aim, speed, ease, reload } = step;
    const { at, turn: q } = this.now, ahead = V(0, 0, -1).applyQuaternion(q), above = V(0, 1, 0).applyQuaternion(q), aside = V(1, 0, 0).applyQuaternion(q);
    // from the middle of the handle to any other place on the gun
    const on = (p) => V().fromArray(p).sub(V().fromArray(this.hold.grip)).applyQuaternion(q).add(at);
    const held = { on, ahead, above, aside, turned: step.turned };
    const { L, R } = this.arms;
    // a pistol hangs in one swinging hand while you run
    const swings = !this.hold.fore && speed > 1.9 && !aim && reload < 0 && this.blow < 0;
    const hang = V().copy(ahead).addScaledVector(above, -0.16).normalize();
    this.wrap(R, at, hang, aside.clone().negate(), 0.078, 0.03);
    R.wanted = FIST;
    this.weigh(R, swings ? 0 : 1, ease(9));
    this.fit(R, q, at);

    const home = this.hold.fore
      ? { at: on(this.hold.fore), way: V().addScaledVector(aside, 0.72).addScaledVector(ahead, 0.6).addScaledVector(above, 0.18).normalize(), palm: above.clone(), deep: 0.078, thick: 0.03 }
      : { at: at.clone().addScaledVector(above, -0.012).addScaledVector(ahead, 0.012), way: V().copy(ahead).addScaledVector(above, -0.3).addScaledVector(aside, 0.22).normalize(), palm: aside.clone(), deep: 0.082, thick: 0.05 };
    let left = home, grip = this.hold.fore ? CRADLE : FIST, weight = swings || (this.blow >= 0 && !this.hold.fore) ? 0 : 1;
    if (reload >= 0) [left, grip, weight] = [this.loadingHand(reload, home, held), FIST, 1];
    if (this.toss >= 0) [left, grip, weight] = [this.throwingHand(home, held.turned), this.toss < 0.6 ? CRADLE : LOOSE, 1];
    if (this.bomb) {
      this.bomb.visible = this.toss >= 0 && this.toss < 0.6;
      this.hang(this.bomb, L, 0.085, 0.035);
    }
    this.spareMag.visible = reload > 0.36 && reload < 0.6 && !['shotgun', 'crossbow', 'revolver'].includes(this.id);
    this.hang(this.spareMag, L, 0.1, 0.03);
    if (this.magazine) this.magazine.visible = !(reload > 0.17 && reload < 0.59);
    L.wanted = weight ? grip : LOOSE;
    this.wrap(L, left.at, left.way, left.palm, left.deep, left.thick);
    this.weigh(L, weight, ease(weight ? 11 : 7));
  }

  // a bone's place as the body itself sees it
  at(name) { return this.person.worldToLocal(this.body.at[name].getWorldPosition(V())); }
  weigh(arm, to, ease) { arm.weight += (to - arm.weight) * ease; if (Math.abs(to - arm.weight) < 0.004) arm.weight = to; }
  // turns a hand so its fingers go this way and its palm looks that way, with the palm on the point
  wrap(arm, point, fingers, palm, deep, thick) {
    const p = palm.clone().addScaledVector(fingers, -palm.dot(fingers)).normalize(), third = p.clone().multiplyScalar(arm.s === 'R' ? -1 : 1);
    const across = V().crossVectors(third, fingers).normalize();
    arm.turn.setFromRotationMatrix(new THREE.Matrix4().makeBasis(fingers, across, third)).multiply(arm.unframe);
    arm.wrist.copy(point).addScaledVector(fingers, -deep).addScaledVector(p, -thick);
  }
  // the gun lies in the right hand and goes wherever the hand goes
  fit(arm, q, at) {
    const back = arm.turn.clone().invert(), scale = this.holder.scale.x;
    this.holder.quaternion.copy(back).multiply(q);
    const origin = V().fromArray(this.hold.grip).multiplyScalar(scale).applyQuaternion(q).negate().add(at);
    this.holder.position.copy(origin.sub(arm.wrist).applyQuaternion(back));
  }
  // something small in the palm
  hang(thing, arm, deep, thick) {
    const { s } = arm, { rest, names } = this.body.model.heading, way = V().fromArray(rest[names.indexOf(`${s}20`)]).sub(V().fromArray(rest[names.indexOf(`hand${s}`)])).normalize();
    thing.position.copy(way).multiplyScalar(deep).addScaledVector(arm.palm, thick);
  }
  // one arm: the shoulder and the wrist are known, so the elbow can only be in one place
  reach(arm, ease, aim) {
    const { s, upper, fore } = arm, { body } = this;
    arm.grip.forEach((finger, i) => finger.forEach((v, j) => { finger[j] += (arm.wanted[i][j] - v) * ease; }));
    for (let i = 0; i < 5; i++) for (let j = 0; j < 3; j++) body.curl(`${s}${i}${j}`, i ? arm.curl : j ? arm.curl : arm.thumb, i || j ? arm.grip[i][j] : (s === 'R' ? 1 : -1) * arm.grip[0][0]);
    const shoulder = this.at(`arm${s}`), way = arm.wrist.clone().sub(shoulder), far = clamp(way.length(), 0.08, (upper + fore) * 0.992);
    way.normalize();
    const out = s === 'R' ? -1 : 1;
    const pole = V(out * (aim ? 0.55 : 0.75), -1, -0.25).applyAxisAngle(UP, this.twist);
    pole.addScaledVector(way, -pole.dot(way)).normalize();
    const along = (upper * upper - fore * fore + far * far) / (2 * far), off = Math.sqrt(Math.max(0, upper * upper - along * along));
    const elbow = shoulder.clone().addScaledVector(way, along).addScaledVector(pole, off), wrist = shoulder.clone().addScaledVector(way, far);
    const armTurn = new THREE.Quaternion().setFromUnitVectors(arm.armWay, elbow.clone().sub(shoulder).normalize());
    // the forearm follows from the upper arm, then takes half the turn of the wrist, as bones do
    const lay = V().copy(arm.foreWay).applyQuaternion(armTurn), to = wrist.sub(elbow).normalize();
    const foreTurn = new THREE.Quaternion().setFromUnitVectors(lay, to).multiply(armTurn);
    const rest = foreTurn.clone().invert().multiply(arm.turn), about = arm.foreWay, d = rest.x * about.x + rest.y * about.y + rest.z * about.z;
    const spin = 2 * Math.atan2(d, rest.w), half = Math.atan2(Math.sin(spin), Math.cos(spin)) * 0.6;
    foreTurn.multiply(new THREE.Quaternion().setFromAxisAngle(about, half));
    body.holds(`arm${s}`, armTurn, arm.weight);
    body.holds(`fore${s}`, foreTurn, arm.weight);
    body.holds(`hand${s}`, arm.turn, arm.weight);
  }
  // where the left hand is, for whatever leaves it
  hand(to) { return this.body.at.L20.getWorldPosition(to); }
  barrel(to) { return this.flash.getWorldPosition(to); }
  drop() {
    this.root.removeFromParent();
    this.flash.material.dispose();
    this.spareMag.geometry.dispose();
    this.body.drop();
  }
}
