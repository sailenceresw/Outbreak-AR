// Scenes played by the game's own people in the game's own places: where the camera goes, who stands where, what is said.
// Also the faces on the phone, whose mouths move with the voice.
import * as THREE from 'three';
import { Face } from './face.js';
import { Body } from './models.js';

const ease = (k) => k * k * (3 - 2 * k);

export function createFilm({ scene, view, world, sound, key, fill }) {
  const camera = view.clone(false);
  const from = new THREE.Vector3(), to = new THREE.Vector3(), lookFrom = new THREE.Vector3(), lookTo = new THREE.Vector3(), aim = new THREE.Vector3(), head = new THREE.Vector3();
  let shot = null, time = 0, cast = [], close = null, drift = 0;

  function dismiss() {
    for (const { body } of cast) {
      scene.remove(body.root);
      body.drop();
    }
    cast = [];
  }
  // whoever was in the last shot too plays on, so a cut changes the picture and not the person
  function enter([who, part], before) {
    const kept = before.findIndex((c) => c.body.who === who && c.part.clip === part.clip);
    const was = kept < 0 ? null : before.splice(kept, 1)[0], body = was?.body || new Body(who);
    if (!was) body.play(part.clip || 'idle', { rate: part.rate ?? 1, from: part.from ?? Math.random() * 2 });
    const face = was ? was.face : !part.dead && body.wake() ? new Face(body) : null;
    if (face) Object.assign(face, { mood: part.mood || 'plain', tilt: part.head || [0, 0, 0] });
    body.root.position.set(part.at[0], part.y ?? 0, part.at[1]);
    body.root.rotation.y = part.face ?? 0;
    if (part.head) body.bend('head', ...part.head);
    if (part.down) body.root.rotation.x = part.down;
    scene.add(body.root);
    cast.push({ body, part, face });
  }
  function frame(k) {
    const e = shot.steady ? k : ease(k);
    camera.position.lerpVectors(from, to, e);
    aim.lerpVectors(lookFrom, lookTo, e);
    // held in a hand, not on a stand
    camera.position.x += Math.sin(drift * 0.9) * 0.008;
    camera.position.y += Math.sin(drift * 1.3 + 1) * 0.009;
    camera.lookAt(aim);
    camera.rotateZ(Math.sin(drift * 0.6) * 0.004 + (shot.tilt || 0) * (1 - e));
  }

  return {
    camera,
    get on() { return Boolean(shot || close); },
    // one shot: { from, to, look, lookTo, fov, cast, light, seconds }. The clock is moved by tick.
    begin(next) {
      const before = cast;
      cast = [];
      shot = next;
      time = 0;
      from.fromArray(shot.from);
      to.fromArray(shot.to || shot.from);
      lookFrom.fromArray(shot.look);
      lookTo.fromArray(shot.lookTo || shot.look);
      camera.fov = shot.fov || 50;
      for (const part of shot.cast || []) enter(part, before);
      for (const { body } of before) {
        scene.remove(body.root);
        body.drop();
      }
      if (shot.light) {
        const [colour, power, at, towards] = shot.light;
        key.color.set(colour);
        key.intensity = power;
        key.distance = 45;
        key.position.fromArray(at);
        key.target.position.fromArray(towards);
        key.target.updateMatrixWorld();
      }
      frame(0);
    },
    lengthen(seconds) { if (shot) shot.seconds = Math.max(shot.seconds || 0, seconds); },
    // how far through the shot we are, in seconds
    get time() { return time; },
    get shot() { return shot; },
    get over() { return !shot || time >= (shot.seconds || 4); },
    end() {
      dismiss();
      shot = null;
      key.intensity = 0;
      key.distance = 5;
      key.color.set('#ffd9ab');
      key.position.set(0.75, 2.15, -0.1);
      key.target.position.set(0, 1.5, -1.15);
      fill.intensity = 0;
    },
    // moves in on somebody's face while they talk to you
    face(body, eye) {
      close = body && { body, eye: eye.clone(), k: 0 };
      if (!body) return;
      camera.fov = 42;
    },
    tick(step) {
      drift += step;
      if (shot) {
        time += step;
        frame(Math.min(1, time / (shot.seconds || 4)));
        for (const { body, part, face } of cast) {
          if (part.go) {
            body.root.position.x += part.go[0] * step;
            body.root.position.z += part.go[1] * step;
          }
          if (face) face.tick(step, part.talks ? sound.mouth() || '.' : null, part.talks ? sound.loud() : 0);
          else if (part.talks) body.jaw = sound.loud() * 0.24;
          if (part.dead) body.jaw = 0.2 + Math.sin(drift * 3 + part.at[0]) * 0.1;
          if (part.turn) body.root.rotation.y += part.turn * step;
          body.tick(step);
        }
      } else if (close) {
        close.k = Math.min(1, close.k + step / 2.2);
        const { body, eye, k } = close;
        body.root.updateWorldMatrix(true, true);
        body.head.localToWorld(head.copy(body.face));
        aim.copy(eye).sub(head).setY(0).normalize();
        const away = 1.15 - ease(k) * 0.42;
        camera.position.copy(head).addScaledVector(aim, away);
        camera.position.x += aim.z * 0.16 + Math.sin(drift * 0.9) * 0.006;
        camera.position.y += 0.02 + Math.sin(drift * 1.3) * 0.007;
        camera.lookAt(head.x, head.y - 0.05, head.z);
      }
    },
    size(aspect) {
      camera.aspect = aspect;
      camera.updateProjectionMatrix();
    },
  };
}

// ---------- the face on the phone ----------
const CALLERS = { Mira: 'mira', Suraj: 'suraj', Asha: 'asha', Kamala: 'town1' };
export const canCall = (who) => Boolean(CALLERS[who]);
export function createCall({ renderer, sound }) {
  const booth = new THREE.Scene(), eye = new THREE.PerspectiveCamera(30, 1, 0.05, 6);
  booth.background = new THREE.Color('#10161a');
  booth.add(new THREE.HemisphereLight('#9fb8cc', '#3a2a20', 1.5));
  const lamp = new THREE.DirectionalLight('#ffe0bd', 2.4);
  lamp.position.set(0.8, 0.9, 1.2);
  booth.add(lamp);
  const faces = {}, head = new THREE.Vector3();
  let who = null, time = 0;
  return {
    show(name) {
      who = CALLERS[name] || null;
      for (const f of Object.values(faces)) f.root.visible = false;
      if (!who) return;
      if (!faces[who]) {
        faces[who] = new Body(who);
        faces[who].play('still', { rate: 0.7 });
        if (faces[who].wake()) faces[who].life = new Face(faces[who]);
        booth.add(faces[who].root);
      }
      faces[who].root.visible = true;
    },
    get on() { return Boolean(who); },
    tick(step) {
      if (!who) return;
      time += step;
      const body = faces[who], loud = sound.loud();
      if (body.life) body.life.tick(step, sound.mouth() || '.', loud);
      else body.jaw = loud * 0.26;
      if (!body.life) body.bend('head', -0.05 + Math.sin(time * 1.1) * 0.03 - loud * 0.07, Math.sin(time * 0.7) * 0.09, Math.sin(time * 0.5) * 0.04);
      body.tick(step);
      body.root.updateWorldMatrix(true, true);
      body.head.localToWorld(head.copy(body.face));
      eye.position.set(head.x + 0.05 + Math.sin(time * 0.8) * 0.006, head.y + 0.03, head.z + 0.72);
      eye.lookAt(head.x, head.y - 0.03, head.z);
    },
    // box: where on the screen, in CSS pixels
    draw(box) {
      if (!who || !box.width) return;
      const auto = renderer.autoClear;
      renderer.autoClear = true;
      renderer.setScissorTest(true);
      renderer.setScissor(box.left, innerHeight - box.bottom, box.width, box.height);
      renderer.setViewport(box.left, innerHeight - box.bottom, box.width, box.height);
      eye.aspect = box.width / box.height;
      eye.updateProjectionMatrix();
      renderer.render(booth, eye);
      renderer.setScissorTest(false);
      renderer.setViewport(0, 0, innerWidth, innerHeight);
      renderer.autoClear = auto;
    },
  };
}
