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
  let stream = null, wanted = false, seenAt = 0, sensed = false, base = null, light = 0.4, nextLook = 0;

  const heading = (q) => { ahead.set(0, 0, -1).applyQuaternion(q); return Math.atan2(-ahead.x, -ahead.z); };
  function onTurn(e) {
    if (e.alpha === null || e.beta === null) return;
    const deg = Math.PI / 180, screen = (window.screen.orientation?.angle ?? window.orientation ?? 0) * deg;
    euler.set(e.beta * deg, e.alpha * deg, -e.gamma * deg, 'YXZ');
    turned.setFromEuler(euler).multiply(upright).multiply(tilt.setFromAxisAngle(along, -screen));
    sensed = true;
    if (base === null) base = heading(turned);
  }

  const camera = () => navigator.mediaDevices.getUserMedia({ video: { facingMode: { ideal: 'environment' }, width: { ideal: 1280 }, height: { ideal: 720 } }, audio: false });
  const end = (old) => old?.getTracks().forEach((track) => track.stop());
  // the camera takes a moment to answer, and the player may have left the room by then: asked says which visit this was for
  let visit = 0;
  async function attach(asked) {
    const next = await camera();
    if (asked !== visit) return void end(next);
    // never two at once
    if (stream !== next) end(stream);
    stream = next;
    video.srcObject = stream;
    // a phone that goes to sleep or takes a call ends the picture without asking
    stream.getVideoTracks()[0].addEventListener('ended', () => { if (wanted && stream === next) void revive(); });
    seenAt = performance.now();
    // some phones never answer this for a video that is out of sight, so don't wait for ever
    await Promise.race([video.play().catch(() => {}), new Promise((resolve) => setTimeout(resolve, 1500))]);
  }
  let reviving = false;
  async function revive() {
    if (reviving || !wanted || document.hidden) return;
    reviving = true;
    try {
      if (stream?.getVideoTracks()[0]?.readyState === 'live') await video.play().catch(() => {});
      else await attach(visit);
    } catch { /* tried again by the next look */ } finally { reviving = false; }
  }
  document.addEventListener('visibilitychange', () => { if (!document.hidden) void revive(); });
  // leaving the page lets the camera go at once
  addEventListener('pagehide', () => { visit++; end(stream); });

  return {
    get on() { return Boolean(stream); },
    // keeps the picture moving: phones stop a video that has been out of sight, and don't start it again by themselves
    watch() {
      if (!wanted) return;
      const now = performance.now();
      if (now - seenAt < 1200) return;
      seenAt = now;
      const track = stream?.getVideoTracks()[0];
      if (!track || track.readyState !== 'live' || video.paused || video.readyState < 2) void revive();
    },
    get picture() { return video.videoWidth > 0 && !video.paused && video.readyState >= 2; },
    get turning() { return Boolean(stream) && sensed; },
    recentre() { base = sensed ? heading(turned) : null; },
    // has to be called from a tap: phones only ask for the camera and movement then
    async start() {
      if (stream) return;
      if (!navigator.mediaDevices?.getUserMedia) throw new Error('This browser does not let games use the camera. You can still play on the street.');
      const motion = window.DeviceOrientationEvent?.requestPermission?.().catch(() => 'denied');
      const asked = ++visit;
      try {
        wanted = true;
        video.muted = video.playsInline = true;
        await attach(asked);
      } catch {
        if (asked !== visit) return;
        wanted = false;
        throw new Error('The camera is not available here. You can still play on the street.');
      }
      await motion;
      // changed their mind while the phone was asking
      if (asked !== visit || !stream) return;
      addEventListener('deviceorientation', onTurn);
      // the phone's own light, where the browser allows it
      stream.getVideoTracks()[0].applyConstraints({ advanced: [{ torch: true }] }).catch(() => {});
    },
    stop() {
      visit++;
      wanted = false;
      end(stream);
      video.pause();
      stream = video.srcObject = null;
      // some phones keep the camera until the video lets go of its last picture
      video.load();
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
