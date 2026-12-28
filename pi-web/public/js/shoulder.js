// The camera of the dead: over the shoulder, closer when there is a wall behind you.
import * as THREE from 'three';
import { clear, ground } from './town.js';

// turn: { yaw, pitch }, where the player looks
export function createShoulder(turn) {
  const eye = new THREE.Vector3(), aim = new THREE.Vector3(), SIDE = 0.3;
  let now = 0, back = null;
  // far: how many metres behind; sway: how unsteady it is on its feet
  return (cam, time, { me, now: at, far, sway }) => {
    // a new walk starts where it should be, not where the last one ended
    if (at < now) back = null;
    now = at;
    const { yaw, pitch } = turn, high = ground(me) + 1.62, p = { x: 0, z: 0 };
    for (let off = 0.5; off <= far; off += 0.2) {
      p.x = me.x + Math.sin(yaw) * off;
      p.z = me.z + Math.cos(yaw) * off;
      if (!clear(me, p) || Math.hypot(p.x, p.z) < 1.7) {
        far = Math.max(0.75, off - 0.3);
        break;
      }
    }
    // in at once, so it never ends up inside a wall, and out again slowly
    back = back === null || far < back ? far : back + (far - back) * Math.min(1, time * 3);
    eye.set(me.x + Math.sin(yaw) * back + Math.cos(yaw) * SIDE, high + 0.12 - Math.sin(pitch) * back, me.z + Math.cos(yaw) * back - Math.sin(yaw) * SIDE);
    // a dragging step sways the picture
    eye.y += Math.sin(now * 2.2) * 0.012;
    cam.position.copy(eye);
    aim.set(me.x - Math.sin(yaw) * 3 + Math.cos(yaw) * SIDE * 0.6, high - 0.2 + Math.sin(pitch) * 3, me.z - Math.cos(yaw) * 3 - Math.sin(yaw) * SIDE * 0.6);
    cam.lookAt(aim);
    cam.rotateZ(Math.sin(now * 0.7) * 0.02 * sway);
  };
}
