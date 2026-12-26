// The PT-9M in the player's hands: finishes, kick, reload, muzzle flash, and the throwing arm.
import * as THREE from 'three';
import { mesh, picture } from './models.js';
import { FINISH } from './surface.js';

export const FINISHES = {
  steel: { body: '#8d9196', grip: '#1c1815' },
  firstlight: { body: '#f0b13c', grip: '#2a1a10' },
  ember: { body: '#3b2b28', grip: '#120d0c', glow: '#ff4a16' },
  bone: { body: '#fff0cf', grip: '#6f5e48' },
  midnight: { body: '#3a62c8', grip: '#0a0d18', glow: '#3f7cff' },
};

export async function buildGun() {
  const gun = new THREE.Group();
  const [slideMesh, magMesh, bodyMesh, handMesh, map, surface, normalMap, skin, skinBumps] = await Promise.all([mesh('gun-slide'), mesh('gun-mag'), mesh('gun-body'), mesh('hands'), picture('gun'), picture('gun-s', { data: true }), picture('gun-n', { data: true }), picture('hands'), picture('hands-n', { data: true })]);
  // blue holds metal and green holds roughness, the way the renderer reads them
  const metal = new THREE.MeshStandardMaterial({ map, normalMap, roughnessMap: surface, metalnessMap: surface, metalness: 0.7, roughness: 1, emissive: '#000' });
  const flesh = new THREE.MeshStandardMaterial({ map: skin, normalMap: skinBumps, roughness: 0.72 });
  const add = ({ geometry }, material) => { const m = new THREE.Mesh(geometry, material); gun.add(m); return m; };
  const slide = add(slideMesh, metal), magazine = add(magMesh, metal);
  add(bodyMesh, metal);
  add(handMesh, flesh);

  const flash = new THREE.Mesh(
    new THREE.PlaneGeometry(0.42, 0.42),
    new THREE.ShaderMaterial({
      transparent: true, depthWrite: false, depthTest: false, blending: THREE.AdditiveBlending,
      uniforms: { spin: { value: 0 }, power: { value: 0 } },
      vertexShader: 'varying vec2 u; void main(){ u = uv * 2. - 1.; gl_Position = projectionMatrix * modelViewMatrix * vec4(position,1.); }',
      fragmentShader: `varying vec2 u; uniform float spin, power; void main(){ float r = length(u), a = atan(u.y,u.x) + spin; float star = pow(abs(cos(a*2.5)), 5.) * .75 + .25; float f = max(0., star - r) * 1.7 + max(0., .3 - r) * 3.; vec3 c = vec3(1.,.66,.3) * f * power + vec3(1.) * max(0.,.18-r) * 4. * power; float seen = clamp(max(c.r, max(c.g, c.b)), 0., 1.); gl_FragColor = vec4(c / max(seen, .001) * 5., seen);${FINISH} }`,
    }),
  );
  flash.position.set(0, 0.032, -0.23);
  gun.add(flash);
  gun.traverse((m) => { m.frustumCulled = false; });

  let kick = 0, away = 0, glow = null;
  return {
    root: gun,
    finish(id) {
      const f = FINISHES[id] || FINISHES.steel;
      metal.color.set(f.body);
      glow = f.glow ? new THREE.Color(f.glow) : null;
      metal.emissive.set('#000');
    },
    fire() {
      kick = 1;
      flash.material.uniforms.spin.value = Math.random() * 6;
      flash.material.uniforms.power.value = 1;
    },
    // aim: where the last shot or touch was, in screen units; reload runs 0 to 1, or -1 when not reloading
    tick(time, step, aim, reload, lowered) {
      kick = Math.max(0, kick - step * 7);
      flash.material.uniforms.power.value = Math.max(0, flash.material.uniforms.power.value - step * 17);
      flash.visible = flash.material.uniforms.power.value > 0.01;
      away += ((lowered ? 1 : 0) - away) * Math.min(1, step * 7);
      const dip = reload >= 0 ? Math.sin(reload * Math.PI) : 0, push = kick * kick;
      gun.position.set(0.062 + aim.x * 0.045 + Math.sin(time * 0.9) * 0.002, -0.175 + aim.y * 0.03 + Math.sin(time * 1.8) * 0.002 - dip * 0.05 - away * 0.34, -0.36 + push * 0.05);
      gun.rotation.set(aim.y * 0.32 + push * 0.24 - dip * 0.35 + 0.02, -aim.x * 0.42 + 0.1, dip * 0.65 - aim.x * 0.06);
      slide.position.z = reload >= 0 && reload < 0.86 ? 0.035 : push * 0.04;
      magazine.position.set(0, reload > 0.12 && reload < 0.62 ? -0.18 : 0, reload > 0.12 && reload < 0.62 ? 0.05 : 0);
      if (glow) metal.emissive.copy(glow).multiplyScalar(0.05 + Math.sin(time * 2.3) * 0.02 + push * 0.5);
    },
  };
}
