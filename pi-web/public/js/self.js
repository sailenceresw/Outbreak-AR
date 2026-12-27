// You, seen from behind while you walk the street: the survivor you chose, with your own gun in both hands.
import * as THREE from 'three';
import { Body, bodyOf, loadCast } from './models.js';
import { clear, ground } from './town.js';

const BACK = 2.6, SIDE = 0.36, UP = 0.12;
const clamp = (v, low, high) => Math.max(low, Math.min(high, v));
const LONG = { shotgun: 0.3, rifle: 0.26, crossbow: 0.22, smg: 0.14 };

export function createSelf({ scene }) {
  const shoulder = new THREE.Vector3(), goal = new THREE.Vector3(), line = new THREE.Vector3(), pole = new THREE.Vector3(), elbow = new THREE.Vector3(), ahead = new THREE.Vector3(), grip = new THREE.Vector3(), spin = new THREE.Quaternion();
  let body = null, who = 'neighbour', wanted = false, shown = false, amount = 0, back = 0, lean = 0, gun = null, long = 0, kick = 0;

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
    fired() { kick = 1; },
    drop,
    get distance() { return back; },
    // here: whether this is a moment to be seen at all. Returns whether the first-person hands should go
    tick(time, { here, me, stick, yaw, pitch, pace }) {
      const on = here && wanted;
      amount += ((on ? 1 : 0) - amount) * Math.min(1, time * 6);
      if (!on && amount < 0.02) amount = 0;
      const visible = here && amount > 0.35;
      if (visible !== shown) {
        shown = visible;
        body ||= new Body(bodyOf(who));
        for (const thing of [body.root, gun]) if (thing) visible ? scene.add(thing) : scene.remove(thing);
      }
      if (!shown) return false;
      const push = Math.min(1, Math.hypot(stick.x, stick.y)), speed = push > 0.08 ? push * pace : 0;
      const way = Math.atan2(stick.x, -stick.y), away = Math.abs(way) > 1.95;
      // walking backwards the legs run the same clip the other way round
      const turn = speed ? clamp(-(away ? way - Math.sign(way) * Math.PI : way), -1.1, 1.1) : 0;
      lean += (turn - lean) * Math.min(1, time * 8);
      const f = body.woman ? 'F' : '';
      if (speed > 1.9) body.play(`jog${f}`, { rate: ((away ? -1 : 1) * speed) / 3.4, fade: 0.22 });
      else if (speed) body.play(`stroll${f}`, { rate: ((away ? -1 : 1) * speed) / 1.5, fade: 0.25 });
      else body.play('still', { rate: 0.8, fade: 0.3 });
      body.bend('chest', 0, -lean * 0.65, 0);
      body.bend('head', -pitch * 0.5, -lean * 0.35, 0);
      body.root.position.set(me.x, ground(me), me.z);
      body.root.rotation.y = yaw + Math.PI + lean;
      kick = Math.max(0, kick - time * 7);
      ahead.set(-Math.sin(yaw), 0, -Math.cos(yaw));
      const tall = body.model.tall;
      grip.set(me.x, body.root.position.y + tall * 0.775 + Math.tan(pitch) * 0.42 + kick * 0.03, me.z).addScaledVector(ahead, 0.4 - kick * 0.06 - long * 0.35);
      grip.x += Math.cos(yaw) * 0.07;
      grip.z -= Math.sin(yaw) * 0.07;
      body.root.updateWorldMatrix(true, false);
      body.at.chest.updateWorldMatrix(true, true);
      // whichever side the bones call right, the hand on that side of the gun takes the grip
      const wrist = pole.copy(grip).addScaledVector(ahead, -0.08).clone();
      wrist.y -= 0.03;
      reachFor('R', wrist);
      reachFor('L', wrist.addScaledVector(ahead, 0.04 + long));
      body.tick(time);
      if (gun) {
        gun.position.copy(grip);
        gun.quaternion.setFromEuler(new THREE.Euler(pitch + kick * 0.12, yaw, 0, 'YXZ'));
      }
      return true;
    },
    // moves the camera back over the shoulder, and closer again when a wall is in the way
    follow(camera, me, time) {
      if (!amount) return void (back = 0);
      let room = 0.35;
      ahead.set(0, 0, 1).applyQuaternion(spin.copy(camera.quaternion)).setY(0).normalize();
      while (room < BACK && clear(me, { x: me.x + ahead.x * (room + 0.35), z: me.z + ahead.z * (room + 0.35) })) room += 0.12;
      const far = Math.min(BACK, room) * amount;
      back = far < back ? far : back + (far - back) * Math.min(1, time * 5);
      camera.translateZ(back);
      camera.translateX(SIDE * amount * Math.min(1, back / 1.2));
      camera.translateY(UP * amount);
    },
  };
}
