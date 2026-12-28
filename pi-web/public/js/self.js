// You in third person, and the camera over your shoulder. The camera goes round you as you drag; you turn only when you walk,
// shoot, or when one of the dead comes close, so there is a front and a side to see as well as a back.
import * as THREE from 'three';
import { bodyOf, loadCast } from './models.js';
import { Hero } from './hero.js';
import { clear } from './town.js';

const BACK = 2.75, SIDE = 0.34, WIDE = 0.54, UP = 0.14, NEAR = 0.04, HOT = 1.5, EASE = 0.75;
const OPEN = Math.tan((31 * Math.PI) / 180);

export function createSelf({ scene }) {
  const behind = new THREE.Vector3(), spin = new THREE.Quaternion();
  let hero = null, who = 'neighbour', wanted = false, shown = false, amount = 0, back = 0, gun = null, gunId = 'pistol', facing = 0, hot = 0, wide = 0, posed = false;
  const shot = { yaw: 0, pitch: 0 }, look = { yaw: 0, pitch: 0 };

  function drop() {
    hero?.drop();
    hero = null;
    shown = false;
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
    // a copy of the gun in your own hands
    carry(copy, id) {
      [gun, gunId] = [copy, id];
      hero?.carry(gun, gunId);
    },
    // aim: where the picture was touched, from -1 to 1, so the gun points at what you shot
    fired(aim) {
      shot.yaw = look.yaw + Math.PI - Math.atan(aim.x * OPEN * (innerWidth / innerHeight));
      shot.pitch = look.pitch + Math.atan(aim.y * OPEN);
      hot = HOT;
      hero?.fire();
    },
    strike(yaw) {
      Object.assign(shot, { yaw, pitch: 0 });
      hot = 0.9;
      hero?.strike();
    },
    throws(material, yaw) {
      Object.assign(shot, { yaw, pitch: 0.1 });
      hot = 0.9;
      hero?.throws(material);
    },
    // where a grenade leaves the hand
    hand: (to) => hero.hand(to),
    barrel: (to) => hero.barrel(to),
    bitten() { hero?.bitten(); },
    get shown() { return shown; },
    // how much of the picture is third person by now, 0 to 1
    get amount() { return amount; },
    drop,
    get distance() { return back; },
    // here: whether this is a moment to be seen at all; posing: seen whatever the player chose, at rest; threat: the way to the
    // nearest of the dead, or null; reload: 0 to 1, or -1; fallen: they got you. Returns whether the first-person hands should go
    tick(time, { here, me, floor, stick, yaw, pitch, pace, threat = null, reload = -1, fallen = false, posing = false }) {
      const on = here && (wanted || posing);
      Object.assign(look, { yaw, pitch });
      if (posing) amount = 1;
      amount += ((on ? 1 : 0) - amount) * Math.min(1, time * 6);
      if (!on && amount < 0.02) amount = 0;
      const visible = here && amount > 0.35;
      hot = Math.max(0, hot - time);
      if (visible !== shown) {
        shown = visible;
        if (visible) {
          if (!hero) {
            hero = new Hero(who);
            hero.carry(gun, gunId);
            void hero.pocket();
          }
          scene.add(hero.root);
          facing = yaw + Math.PI;
          hero.face(facing - EASE);
        } else hero?.root.removeFromParent();
      }
      if (!shown) return false;
      if (fallen) hero.fall();
      else hero.stand();
      hero.place(me.x, floor, me.z);
      if (posing) {
        // to be looked at, they face the street
        if (!posed) hero.face(Math.PI - 0.15);
        posed = true;
        hero.tick(time, { facing: Math.PI - 0.15 });
        return true;
      }
      posed = false;
      const push = Math.min(1, Math.hypot(stick.x, stick.y)), walk = push > 0.08 && { speed: push * pace, way: yaw + Math.PI - Math.atan2(stick.x, -stick.y) };
      const aim = hot > 0 ? shot : threat === null ? null : { yaw: threat, pitch: 0 };
      // further out over the shoulder in a fight, to see past your own arms
      wide += ((aim ? 1 : 0) - wide) * Math.min(1, time * 4);
      if (walk) facing = walk.way;
      if (aim) facing = aim.yaw;
      // at ease they stand half turned, so what they hold can be seen from behind them
      hero.tick(time, { aim, pitch: aim?.pitch || 0, walk: walk || null, facing: facing - (aim || walk ? 0 : EASE), reload });
      return true;
    },
    // moves the camera back over the shoulder. Where a wall is in the way the camera goes through it, and everything
    // between it and you is left out of the picture, so a small room or your own porch is no reason to lose sight of you
    follow(camera, me, open) {
      back = BACK * amount;
      let near = NEAR;
      if (amount) {
        behind.set(0, 0, 1).applyQuaternion(spin.copy(camera.quaternion)).setY(0).normalize();
        const spare = back + 0.35;
        if (!open && !clear(me, { x: me.x + behind.x * spare, z: me.z + behind.z * spare })) near = Math.max(NEAR, back - 0.75);
        camera.translateZ(back);
        camera.translateX((SIDE + (WIDE - SIDE) * wide) * amount);
        camera.translateY(UP * amount);
      }
      if (camera.near === near) return;
      camera.near = near;
      camera.updateProjectionMatrix();
    },
  };
}
