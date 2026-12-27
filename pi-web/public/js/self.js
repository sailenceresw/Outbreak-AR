// You in third person: the survivor you chose, with your own gun in both hands, wherever you hold one.
import * as THREE from 'three';
import { Body, bodyOf, loadCast } from './models.js';
import { clear } from './town.js';

const BACK = 2.6, SIDE = 0.36, UP = 0.12, NEAR = 0.04;
const clamp = (v, low, high) => Math.max(low, Math.min(high, v));
const LONG = { shotgun: 0.3, rifle: 0.26, crossbow: 0.22, smg: 0.14 };

export function createSelf({ scene }) {
  const shoulder = new THREE.Vector3(), goal = new THREE.Vector3(), line = new THREE.Vector3(), pole = new THREE.Vector3(), elbow = new THREE.Vector3(), ahead = new THREE.Vector3(), grip = new THREE.Vector3(), spin = new THREE.Quaternion();
  let body = null, who = 'neighbour', wanted = false, shown = false, amount = 0, back = 0, lean = 0, gun = null, long = 0, kick = 0, flinch = 0, aimed = 0, down = false;

  function drop() {
    if (body) {
      scene.remove(body.root);
      body.drop();
    }
    if (gun) scene.remove(gun);
    body = gun = null;
    shown = false;
  }
  // one arm: shoulder and hand are known, so the elbow can only be in one place
  function reachFor(side, hand) {
    const { rest, names } = body.model.heading, place = (name) => rest[names.indexOf(name + side)];
    const size = (a, b) => Math.hypot(a[0] - b[0], a[1] - b[1], a[2] - b[2]);
    const upper = size(place('arm'), place('fore')), fore = size(place('fore'), place('hand'));
    body.root.worldToLocal(body.at[`arm${side}`].getWorldPosition(shoulder));
    body.root.worldToLocal(goal.copy(hand));
    line.copy(goal).sub(shoulder);
    const far = clamp(line.length(), 0.05, (upper + fore) * 0.995);
    line.normalize();
    pole.set(Math.sign(shoulder.x) * 0.55, -1, -0.1).addScaledVector(line, -pole.dot(line)).normalize();
    const along = (upper * upper - fore * fore + far * far) / (2 * far), out = Math.sqrt(Math.max(0, upper * upper - along * along));
    elbow.copy(shoulder).addScaledVector(line, along).addScaledVector(pole, out);
    body.point(`arm${side}`, line.copy(elbow).sub(shoulder).normalize());
    body.point(`fore${side}`, line.copy(goal).sub(elbow).normalize());
    body.point(`hand${side}`, line);
  }

  return {
    // the body arrives the first time it is worn
    async wear(id) {
      await loadCast([bodyOf(id)]);
      if (id !== who) drop();
      who = id;
    },
    get who() { return who; },
    get wanted() { return wanted; },
    want(yes) { wanted = yes; },
    // the gun in his hands is a copy of the one in yours
    carry(copy, id) {
      if (gun) scene.remove(gun);
      gun = copy;
      long = LONG[id] || 0;
      if (shown) scene.add(gun);
    },
    // across: which side of the picture was tapped, so the gun points where you shot
    fired(across) { kick = 1; aimed = across; },
    bitten() { flinch = 1; },
    get shown() { return shown; },
    // how much of the picture is third person by now, 0 to 1
    get amount() { return amount; },
    drop,
    get distance() { return back; },
    // here: whether this is a moment to be seen at all; posing: seen whatever the player chose, gun lowered; reload: 0 to 1, or
    // -1; fallen: they got you. Returns whether the first-person hands should go
    tick(time, { here, me, floor, stick, yaw, pitch, pace, reload = -1, fallen = false, posing = false }) {
      const on = here && (wanted || posing);
      if (posing) amount = 1;
      amount += ((on ? 1 : 0) - amount) * Math.min(1, time * 6);
      if (!on && amount < 0.02) amount = 0;
      const visible = here && amount > 0.35;
      if (visible !== shown) {
        shown = visible;
        body ||= new Body(bodyOf(who));
        for (const thing of [body.root, gun]) if (thing) visible ? scene.add(thing) : scene.remove(thing);
      }
      if (!shown) return false;
      if (fallen !== down) {
        down = fallen;
        if (down) body.play('death', { once: true, fade: 0.15 });
      }
      if (gun) gun.visible = !down && !posing;
      body.root.position.set(me.x, floor, me.z);
      if (down || posing) {
        body.hold = null;
        body.bend('chest', 0, 0, 0);
        body.bend('head', 0, 0, 0);
        // to be looked at, they face the street
        body.root.rotation.y = posing ? Math.PI - 0.2 : yaw + Math.PI;
        if (posing) body.play('still', { rate: 0.7, fade: 0.3 });
        body.tick(time);
        return true;
      }
      const push = Math.min(1, Math.hypot(stick.x, stick.y)), speed = push > 0.08 ? push * pace : 0;
      const way = Math.atan2(stick.x, -stick.y), away = Math.abs(way) > 1.95;
      // walking backwards the legs run the same clip the other way round
      const turn = speed ? clamp(-(away ? way - Math.sign(way) * Math.PI : way), -1.1, 1.1) : 0;
      lean += (turn - lean) * Math.min(1, time * 8);
      const f = body.woman ? 'F' : '';
      if (speed > 1.9) body.play(`jog${f}`, { rate: ((away ? -1 : 1) * speed) / 3.4, fade: 0.22 });
      else if (speed) body.play(`stroll${f}`, { rate: ((away ? -1 : 1) * speed) / 1.5, fade: 0.25 });
      else body.play('still', { rate: 0.8, fade: 0.3 });
      flinch = Math.max(0, flinch - time * 2.6);
      // the shot goes where you tapped, and the body turns a little with it
      if (!kick) aimed *= 1 - Math.min(1, time * 1.2);
      const to = yaw - aimed * 0.24;
      body.bend('chest', flinch * 0.5, -lean * 0.65, flinch * 0.25);
      body.bend('head', -pitch * 0.5 + flinch * 0.3, -lean * 0.35, 0);
      body.root.rotation.y = to + Math.PI + lean;
      kick = Math.max(0, kick - time * 7);
      ahead.set(-Math.sin(to), 0, -Math.cos(to));
      const busy = reload >= 0 ? Math.sin(Math.min(1, reload) * Math.PI) : 0;
      const tall = body.model.tall;
      grip.set(me.x, body.root.position.y + tall * 0.775 + Math.tan(pitch) * 0.42 + kick * 0.03 - busy * 0.2 - flinch * 0.1, me.z).addScaledVector(ahead, 0.4 - busy * 0.08 - kick * 0.06 - long * 0.35);
      grip.x += Math.cos(to) * 0.07;
      grip.z -= Math.sin(to) * 0.07;
      body.root.updateWorldMatrix(true, false);
      body.at.chest.updateWorldMatrix(true, true);
      // whichever side the bones call right, the hand on that side of the gun takes the grip
      const wrist = pole.copy(grip).addScaledVector(ahead, -0.08).clone();
      wrist.y -= 0.03;
      reachFor('R', wrist);
      reachFor('L', wrist.addScaledVector(ahead, 0.04 + long - busy * 0.1));
      body.tick(time);
      if (gun) {
        gun.position.copy(grip);
        gun.quaternion.setFromEuler(new THREE.Euler(pitch + kick * 0.12 + busy * 0.5, to, busy * 0.35, 'YXZ'));
      }
      return true;
    },
    // moves the camera back over the shoulder. Where a wall is in the way the camera goes through it, and everything
    // between it and you is left out of the picture, so a small room or your own porch is no reason to lose sight of you
    follow(camera, me, open) {
      back = BACK * amount;
      let near = NEAR;
      if (amount) {
        ahead.set(0, 0, 1).applyQuaternion(spin.copy(camera.quaternion)).setY(0).normalize();
        const spare = back + 0.35;
        if (!open && !clear(me, { x: me.x + ahead.x * spare, z: me.z + ahead.z * spare })) near = Math.max(NEAR, back - 0.5);
        camera.translateZ(back);
        camera.translateX(SIDE * amount);
        camera.translateY(UP * amount);
      }
      if (camera.near === near) return;
      camera.near = near;
      camera.updateProjectionMatrix();
    },
  };
}
