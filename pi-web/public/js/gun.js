// The pistol in the player's hands: an original shape, its finishes, kick, reload and muzzle flash.
import * as THREE from 'three';

export const FINISHES = {
  steel: { body: '#33373b', grip: '#1c1815', rough: 0.36, metal: 0.75 },
  firstlight: { body: '#b98a35', grip: '#2a1a10', rough: 0.24, metal: 0.85 },
  ember: { body: '#1a1413', grip: '#120d0c', rough: 0.55, metal: 0.4, glow: '#ff4a16' },
  bone: { body: '#cbbd9f', grip: '#6f5e48', rough: 0.72, metal: 0.05 },
  midnight: { body: '#16264f', grip: '#0a0d18', rough: 0.14, metal: 0.85, glow: '#3f7cff' },
};

const plate = (points, depth, bevel = 0.004) => {
  const shape = new THREE.Shape(points.map(([z, y]) => new THREE.Vector2(z, y)));
  const g = new THREE.ExtrudeGeometry(shape, { depth: depth - bevel * 2, bevelSize: bevel, bevelThickness: bevel, bevelSegments: 2, curveSegments: 6 });
  g.translate(0, 0, -(depth - bevel * 2) / 2);
  g.rotateY(Math.PI / 2);
  return g;
};

export function buildGun() {
  const gun = new THREE.Group();
  const body = new THREE.MeshStandardMaterial(), grip = new THREE.MeshStandardMaterial({ roughness: 0.9 });
  const inlay = new THREE.MeshBasicMaterial({ color: '#000' }), black = new THREE.MeshStandardMaterial({ color: '#08080a', roughness: 0.6 });
  const add = (geometry, material, parent = gun) => { const m = new THREE.Mesh(geometry, material); parent.add(m); return m; };
  // +x of each outline points down the barrel
  const slide = new THREE.Group();
  gun.add(slide);
  add(plate([[-0.085, 0.012], [0.12, 0.012], [0.12, 0.036], [0.112, 0.046], [-0.08, 0.046], [-0.088, 0.036]], 0.03), body, slide);
  for (let i = 0; i < 6; i++) {
    const cut = add(new THREE.BoxGeometry(0.0312, 0.024, 0.0028), black, slide);
    cut.position.set(0, 0.029, 0.045 + i * 0.0062);
    cut.rotation.x = 0.25;
  }
  const sight = add(new THREE.BoxGeometry(0.005, 0.008, 0.008), black, slide);
  sight.position.set(0, 0.05, -0.108);
  for (const x of [-0.009, 0.009]) add(new THREE.BoxGeometry(0.007, 0.009, 0.01), black, slide).position.set(x, 0.05, 0.075);
  for (const x of [-0.0153, 0.0153]) {
    add(new THREE.BoxGeometry(0.0012, 0.003, 0.1), inlay, slide).position.set(x, 0.021, -0.045);
  }
  const barrel = add(new THREE.CylinderGeometry(0.0085, 0.0085, 0.02, 14), black);
  barrel.rotation.x = Math.PI / 2;
  barrel.position.set(0, 0.031, -0.125);
  add(plate([[-0.08, -0.008], [0.105, -0.008], [0.112, 0.01], [-0.085, 0.01]], 0.027), body);
  add(plate([[-0.078, -0.004], [-0.022, -0.004], [-0.034, -0.05], [-0.052, -0.118], [-0.108, -0.112], [-0.09, -0.05]], 0.032, 0.006), grip);
  const magazine = add(plate([[-0.104, -0.115], [-0.054, -0.121], [-0.056, -0.13], [-0.107, -0.124]], 0.028), body);
  // trigger guard
  const guard = add(new THREE.TorusGeometry(0.021, 0.0035, 6, 16, Math.PI * 1.25), body);
  guard.rotation.set(0, Math.PI / 2, Math.PI * 0.9);
  guard.position.set(0, -0.018, 0.002);
  add(new THREE.BoxGeometry(0.004, 0.018, 0.005), black).position.set(0, -0.017, 0.006);

  // both hands, gloved: knuckles round the grip
  const glove = new THREE.MeshStandardMaterial({ color: '#3b2a20', roughness: 0.95 }), sleeve = new THREE.MeshStandardMaterial({ color: '#2a2f33', roughness: 1 });
  const capsule = (r, l, x, y, z, rx, ry, rz, material = glove) => {
    const m = add(new THREE.CapsuleGeometry(r, l, 5, 10), material);
    m.position.set(x, y, z);
    m.rotation.set(rx, ry, rz);
    return m;
  };
  for (let i = 0; i < 3; i++) {
    capsule(0.0105, 0.036, 0.004, -0.04 - i * 0.021, 0.029 + i * 0.008, 0.1, 0.2, Math.PI / 2);
    capsule(0.0105, 0.04, -0.006, -0.046 - i * 0.02, 0.018 + i * 0.008, 0, -0.2, Math.PI / 2);
  }
  capsule(0.01, 0.045, 0.021, -0.006, 0.02, Math.PI / 2 + 0.1, 0.1, 0);
  capsule(0.011, 0.05, -0.021, -0.002, 0.03, Math.PI / 2, -0.1, 0);
  capsule(0.027, 0.045, 0.016, -0.068, 0.083, 0.35, 0, -0.1);
  capsule(0.025, 0.04, -0.021, -0.078, 0.07, 0.4, 0.3, 0.3);
  capsule(0.036, 0.22, 0.05, -0.145, 0.22, 1.05, 0, 0.3, sleeve);
  capsule(0.036, 0.22, -0.075, -0.16, 0.2, 1.05, 0, -0.45, sleeve);

  const flash = new THREE.Mesh(
    new THREE.PlaneGeometry(0.34, 0.34),
    new THREE.ShaderMaterial({
      transparent: true, depthWrite: false, depthTest: false, blending: THREE.AdditiveBlending,
      uniforms: { spin: { value: 0 }, power: { value: 0 } },
      vertexShader: 'varying vec2 u; void main(){ u = uv * 2. - 1.; gl_Position = projectionMatrix * modelViewMatrix * vec4(position,1.); }',
      fragmentShader: 'varying vec2 u; uniform float spin, power; void main(){ float r = length(u), a = atan(u.y,u.x) + spin; float star = pow(abs(cos(a*2.5)), 5.) * .75 + .25; float f = max(0., star - r) * 1.7 + max(0., .3 - r) * 3.; gl_FragColor = vec4(vec3(1.,.66,.3) * f * power + vec3(1.) * max(0.,.18-r) * 4. * power, 1.); }',
    }),
  );
  flash.position.set(0, 0.031, -0.17);
  gun.add(flash);
  gun.traverse((m) => { m.frustumCulled = false; });

  let kick = 0, away = 0, glow = null;
  return {
    root: gun,
    finish(id) {
      const f = FINISHES[id] || FINISHES.steel;
      body.color.set(f.body);
      body.roughness = f.rough;
      body.metalness = f.metal;
      grip.color.set(f.grip);
      glow = f.glow ? new THREE.Color(f.glow) : null;
      inlay.color.set(f.glow || '#050505');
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
      away += ((lowered ? 1 : 0) - away) * Math.min(1, step * 7);
      const dip = reload >= 0 ? Math.sin(reload * Math.PI) : 0, push = kick * kick;
      gun.position.set(0.055 + aim.x * 0.05 + Math.sin(time * 0.9) * 0.002, -0.15 + aim.y * 0.035 + Math.sin(time * 1.8) * 0.002 - dip * 0.05 - away * 0.3, -0.36 + push * 0.045);
      gun.rotation.set(aim.y * 0.32 + push * 0.24 - dip * 0.35 + 0.02, -aim.x * 0.42 + 0.1, dip * 0.65 - aim.x * 0.06);
      slide.position.z = reload >= 0 && reload < 0.86 ? 0.03 : push * 0.035;
      magazine.position.y = reload > 0.12 && reload < 0.62 ? -0.16 : 0;
      if (glow) inlay.color.copy(glow).multiplyScalar(0.75 + Math.sin(time * 2.3) * 0.25 + push);
    },
  };
}
