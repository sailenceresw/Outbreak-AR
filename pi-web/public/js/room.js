// The player's own room: the back camera behind the scene, and the phone's movement as their head.
// A browser can't find floors or furniture the way the phone app does, so the dead stand on a level floor.
import * as THREE from 'three';

export function createRoom() {
  const video = document.getElementById('room');
  const small = document.createElement('canvas');
  small.width = small.height = 12;
  const ink = small.getContext('2d', { willReadFrequently: true });
  const turned = new THREE.Quaternion(), upright = new THREE.Quaternion(-Math.SQRT1_2, 0, 0, Math.SQRT1_2), tilt = new THREE.Quaternion(), offset = new THREE.Quaternion();
  const euler = new THREE.Euler(), up = new THREE.Vector3(0, 1, 0), along = new THREE.Vector3(0, 0, 1), ahead = new THREE.Vector3();
  let stream = null, sensed = false, base = null, light = 0.4, nextLook = 0;

  const heading = (q) => { ahead.set(0, 0, -1).applyQuaternion(q); return Math.atan2(-ahead.x, -ahead.z); };
  function onTurn(e) {
    if (e.alpha === null || e.beta === null) return;
    const deg = Math.PI / 180, screen = (window.screen.orientation?.angle ?? window.orientation ?? 0) * deg;
    euler.set(e.beta * deg, e.alpha * deg, -e.gamma * deg, 'YXZ');
    turned.setFromEuler(euler).multiply(upright).multiply(tilt.setFromAxisAngle(along, -screen));
    sensed = true;
    if (base === null) base = heading(turned);
  }

  return {
    get on() { return Boolean(stream); },
    get turning() { return Boolean(stream) && sensed; },
    recentre() { base = sensed ? heading(turned) : null; },
    // has to be called from a tap: phones only ask for the camera and movement then
    async start() {
      if (stream) return;
      if (!navigator.mediaDevices?.getUserMedia) throw new Error('This browser does not let games use the camera. You can still play on the street.');
      const motion = window.DeviceOrientationEvent?.requestPermission?.().catch(() => 'denied');
      try {
        stream = await navigator.mediaDevices.getUserMedia({ video: { facingMode: 'environment', width: { ideal: 1280 }, height: { ideal: 720 } }, audio: false });
      } catch {
        throw new Error('The camera is not available here. You can still play on the street.');
      }
      await motion;
      video.srcObject = stream;
      await video.play().catch(() => {});
      addEventListener('deviceorientation', onTurn);
      // the phone's own light, where the browser allows it
      stream.getVideoTracks()[0].applyConstraints({ advanced: [{ torch: true }] }).catch(() => {});
    },
    stop() {
      stream?.getTracks().forEach((track) => track.stop());
      stream = video.srcObject = null;
      sensed = false;
      base = null;
      removeEventListener('deviceorientation', onTurn);
    },
    // points the game's camera where the phone points; returns how far round that is
    aim(camera, shift) {
      camera.quaternion.copy(turned).premultiply(offset.setFromAxisAngle(up, shift - (base ?? 0)));
      return heading(camera.quaternion);
    },
    // how light the real room is, looked at once a second
    brightness(time) {
      if (time > nextLook && video.videoWidth) {
        nextLook = time + 1;
        ink.drawImage(video, 0, 0, 12, 12);
        const { data } = ink.getImageData(0, 0, 12, 12);
        let sum = 0;
        for (let i = 0; i < data.length; i += 4) sum += data[i] + data[i + 1] + data[i + 2];
        light += (sum / (144 * 765) - light) * 0.5;
      }
      return light;
    },
  };
}
