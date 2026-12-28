// What the player holds. The PT-9M is always here; the other guns arrive when they are carried. Finishes, kick, reload, muzzle flash, and the throwing arm.
import * as THREE from 'three';
import { mesh, picture } from './models.js';
import { FINISH } from './surface.js';

export const FINISHES = {
  steel: { body: '#8d9196', grip: '#1c1815' },
  firstlight: { body: '#f0b13c', grip: '#2a1a10' },
  ember: { body: '#3b2b28', grip: '#120d0c', glow: '#ff4a16' },
  bone: { body: '#fff0cf', grip: '#6f5e48' },
  midnight: { body: '#3a62c8', grip: '#0a0d18', glow: '#3f7cff' },
  rust: { body: '#b0623a', grip: '#2a1710' },
  jade: { body: '#3f9a72', grip: '#0c1a14', glow: '#28e08a' },
  violet: { body: '#2f8f8a', grip: '#b8683a', glow: '#2fd6c8' },
  marigold: { body: '#f0912a', grip: '#4a2408', glow: '#ff9a1a' },
};

// how far the barrel reaches, how hard it kicks, and where it sits next to the pistol (right, up, back)
const HELD = {
  pistol: { muzzle: -0.23, kick: 1, at: [0, 0, 0] },
  revolver: { muzzle: -0.25, kick: 1.9, at: [0, 0, 0] },
  shotgun: { muzzle: -0.6, kick: 2.1, at: [0.012, -0.012, -0.05] },
  smg: { muzzle: -0.25, kick: 0.6, at: [0.012, -0.03, -0.07] },
  crossbow: { muzzle: -0.4, kick: 0.5, at: [0.012, -0.02, -0.05] },
  rifle: { muzzle: -0.48, kick: 0.9, at: [0.012, -0.035, -0.06] },
};

export async function buildGun() {
  const gun = new THREE.Group();
  const [slideMesh, magMesh, bodyMesh, handMesh, map, surface, normalMap, skin, skinBumps] = await Promise.all([mesh('gun-slide'), mesh('gun-mag'), mesh('gun-body'), mesh('hands'), picture('gun'), picture('gun-s', { data: true }), picture('gun-n', { data: true }), picture('hands'), picture('hands-n', { data: true })]);
  // blue holds metal and green holds roughness, the way the renderer reads them
  const metal = new THREE.MeshStandardMaterial({ map, normalMap, roughnessMap: surface, metalnessMap: surface, metalness: 0.7, roughness: 1, emissive: '#000' });
  const flesh = new THREE.MeshStandardMaterial({ map: skin, normalMap: skinBumps, roughness: 0.72 });
  const pistol = new THREE.Group();
  gun.add(pistol);
  const add = ({ geometry }, material) => { const m = new THREE.Mesh(geometry, material); (material === flesh ? gun : pistol).add(m); return m; };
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

  // the others, each one mesh with its own painted metal
  const others = new Map();
  const bring = async (id) => {
    if (!others.has(id)) {
      const [{ geometry }, paint, rough] = await Promise.all([mesh(`arm-${id}`), picture(`arm-${id}`), picture(`arm-${id}-s`, { data: true })]);
      const look = new THREE.MeshStandardMaterial({ map: paint, roughnessMap: rough, metalnessMap: rough, metalness: 1, roughness: 1, emissive: '#000' });
      const m = new THREE.Mesh(geometry, look);
      m.frustumCulled = false;
      m.visible = false;
      gun.add(m);
      others.set(id, m);
    }
    return others.get(id);
  };

  let kick = 0, away = 0, glow = null, coat = FINISHES.steel, held = HELD.pistol, shown = metal;
  const dress = () => {
    // plain steel leaves the other guns in their own wood and metal
    shown.color.set(shown === metal ? coat.body : coat === FINISHES.steel ? '#ffffff' : coat.body);
    if (shown !== metal && coat !== FINISHES.steel) shown.color.multiplyScalar(2.2);
    glow = coat.glow ? new THREE.Color(coat.glow) : null;
    shown.emissive.set('#000');
  };
  return {
    root: gun,
    // the hands and sleeves of whoever you are
    async wear(who) { flesh.map = await picture(`hands-${who}`); },
    // the gun alone, for somebody seen from outside; it shares its shapes and paint with this one
    copy() {
      const one = new THREE.Group(), other = [...others.values()].find((m) => m.visible);
      one.add((other || pistol).clone());
      one.traverse((m) => { m.castShadow = true; });
      return one;
    },
    finish(id) {
      coat = FINISHES[id] || FINISHES.steel;
      dress();
    },
    async carry(id) {
      const other = id === 'pistol' ? null : await bring(id);
      for (const m of others.values()) m.visible = m === other;
      pistol.visible = !other;
      held = HELD[id];
      shown = other ? other.material : metal;
      flash.position.z = held.muzzle;
      // bursts flash small: a big one three times in a blink is hard on the eyes
      flash.scale.setScalar({ shotgun: 1, revolver: 0.7, smg: 0.4, rifle: 0.45, crossbow: 0.001 }[id] || 0.65);
      dress();
    },
    // where the barrel ends, in the world
    barrel: (to) => flash.getWorldPosition(to),
    // struck: used as a hammer, with no shot in it
    fire(struck) {
      kick = 1;
      if (struck) return;
      flash.material.uniforms.spin.value = Math.random() * 6;
      flash.material.uniforms.power.value = 1;
    },
    // aim: where the last shot or touch was, in screen units; reload runs 0 to 1, or -1 when not reloading
    tick(time, step, aim, reload, lowered) {
      kick = Math.max(0, kick - step * 7 / Math.max(1, held.kick * 0.8));
      flash.material.uniforms.power.value = Math.max(0, flash.material.uniforms.power.value - step * 17);
      flash.visible = flash.material.uniforms.power.value > 0.01;
      away += ((lowered ? 1 : 0) - away) * Math.min(1, step * 7);
      const dip = reload >= 0 ? Math.sin(reload * Math.PI) : 0, push = kick * kick * held.kick, [right, up, back] = held.at;
      gun.position.set(0.062 + right + aim.x * 0.045 + Math.sin(time * 0.9) * 0.002, -0.175 + up + aim.y * 0.03 + Math.sin(time * 1.8) * 0.002 - dip * 0.05 - away * 0.34, -0.36 + back + push * 0.05);
      gun.rotation.set(aim.y * 0.32 + push * 0.24 - dip * 0.35 + 0.02, -aim.x * 0.42 + 0.1, dip * 0.65 - aim.x * 0.06);
      slide.position.z = reload >= 0 && reload < 0.86 ? 0.035 : push * 0.04;
      magazine.position.set(0, reload > 0.12 && reload < 0.62 ? -0.18 : 0, reload > 0.12 && reload < 0.62 ? 0.05 : 0);
      if (glow) shown.emissive.copy(glow).multiplyScalar(0.05 + Math.sin(time * 2.3) * 0.02 + Math.min(1, push) * (shown === metal ? 0.5 : 0.12));
    },
  };
}
