// The street outside the player's door: houses, trees, lamp, wreck, sky and weather.
import * as THREE from 'three';
import { dice } from './rules.js';

const SKIES = {
  fog: { fog: '#28343a', near: '#28343a', high: '#0b1216', density: 0.062, moon: 0.5 },
  rain: { fog: '#1a242c', near: '#1c2831', high: '#070c11', density: 0.045, moon: 0.4 },
  clear: { fog: '#172230', near: '#22334a', high: '#060a14', density: 0.026, moon: 1.15 },
  storm: { fog: '#1c2326', near: '#222c2e', high: '#050708', density: 0.05, moon: 0.35 },
};

function paint(size, draw) {
  const canvas = document.createElement('canvas');
  canvas.width = canvas.height = size;
  draw(canvas.getContext('2d'), size);
  const texture = new THREE.CanvasTexture(canvas);
  texture.wrapS = texture.wrapT = THREE.RepeatWrapping;
  texture.colorSpace = THREE.SRGBColorSpace;
  texture.anisotropy = 4;
  return texture;
}

const speckle = (ink, size, roll, count, low, high, tones) => {
  for (let i = 0; i < count; i++) {
    ink.globalAlpha = roll.between(0.08, 0.5);
    ink.fillStyle = roll.pick(tones);
    const r = roll.between(low, high);
    ink.fillRect(roll() * size, roll() * size, r, r);
  }
  ink.globalAlpha = 1;
};

export function buildWorld(scene) {
  const roll = dice(4242);
  const world = new THREE.Group();
  scene.add(world);

  const asphalt = paint(512, (ink, size) => {
    ink.fillStyle = '#3a3a3b';
    ink.fillRect(0, 0, size, size);
    speckle(ink, size, roll, 9000, 1, 4, ['#1d1c1c', '#5d5b58', '#2a2928', '#47443f']);
    ink.strokeStyle = '#141313';
    for (let i = 0; i < 9; i++) {
      ink.lineWidth = roll.between(1, 3);
      ink.beginPath();
      let x = roll() * size, y = roll() * size;
      ink.moveTo(x, y);
      for (let s = 0; s < 14; s++) ink.lineTo((x += roll.between(-26, 26)), (y += roll.between(-6, 30)));
      ink.stroke();
    }
  });
  asphalt.repeat.set(14, 14);
  const wet = new THREE.MeshStandardMaterial({ map: asphalt, bumpMap: asphalt, bumpScale: 1.5, roughness: 0.62, metalness: 0.05 });
  const ground = new THREE.Mesh(new THREE.PlaneGeometry(90, 90), wet);
  ground.rotation.x = -Math.PI / 2;
  ground.receiveShadow = true;
  world.add(ground);

  const wood = paint(256, (ink, size) => {
    ink.fillStyle = '#5a4636';
    ink.fillRect(0, 0, size, size);
    for (let i = 0; i < 260; i++) {
      ink.globalAlpha = roll.between(0.1, 0.5);
      ink.fillStyle = roll.pick(['#2c2019', '#7b6249', '#3d2d22']);
      ink.fillRect(0, roll() * size, size, roll.between(0.5, 3));
    }
    ink.globalAlpha = 1;
    speckle(ink, size, roll, 400, 1, 5, ['#1a120d']);
  });
  const timber = new THREE.MeshStandardMaterial({ map: wood, bumpMap: wood, bumpScale: 2, roughness: 0.9 });
  const box = (w, h, d, x, y, z, material, parent = world) => {
    const m = new THREE.Mesh(new THREE.BoxGeometry(w, h, d), material);
    m.position.set(x, y, z);
    m.castShadow = m.receiveShadow = true;
    parent.add(m);
    return m;
  };

  // the porch the player stands on: a rail the dead have to lean over
  const porch = new THREE.Group();
  world.add(porch);
  for (let i = 0; i < 11; i++) {
    const angle = -1.25 + i * 0.25;
    const post = box(0.055, 0.8, 0.055, Math.sin(angle) * 1.45, 0.4, -Math.cos(angle) * 1.45, timber, porch);
    post.rotation.set(roll.between(-0.06, 0.06), -angle, roll.between(-0.07, 0.07));
    if (i < 10) {
      const mid = angle + 0.125;
      for (const [y, h] of [[0.83, 0.06], [0.34, 0.045]]) {
        if (h < 0.05 && roll() < 0.3) continue;
        const rail = box(0.39, h, 0.075, Math.sin(mid) * 1.45, y, -Math.cos(mid) * 1.45, timber, porch);
        rail.rotation.set(0, -mid, roll.between(-0.035, 0.035));
      }
    }
  }

  // houses across the street, some windows still lit
  const wall = (tone) => new THREE.MeshStandardMaterial({ color: tone, map: wood, bumpMap: wood, bumpScale: 1, roughness: 0.95 });
  const walls = ['#8d8578', '#6e7a80', '#8a6f60', '#77806f'].map(wall);
  const roofs = new THREE.MeshStandardMaterial({ color: '#231f20', roughness: 0.9 });
  const lit = new THREE.MeshBasicMaterial({ color: '#d08a3c' }), dark = new THREE.MeshStandardMaterial({ color: '#0a0d10', roughness: 0.55 });
  const dim = new THREE.MeshBasicMaterial({ color: '#5a3416' });
  for (let i = 0; i < 9; i++) {
    const angle = -1.3 + i * 0.325, far = 20 + roll.between(0, 5) + (i % 2) * 2;
    const house = new THREE.Group();
    house.position.set(Math.sin(angle) * far, 0, -Math.cos(angle) * far);
    house.rotation.y = -angle + roll.between(-0.12, 0.12);
    world.add(house);
    const w = roll.between(5, 6.6), h = roll.between(3.4, 5.6);
    box(w, h, 5, 0, h / 2, 0, walls[i % 4], house);
    const roof = new THREE.Mesh(new THREE.ConeGeometry(w * 0.82, roll.between(1.6, 2.6), 4), roofs);
    roof.rotation.y = Math.PI / 4;
    roof.position.y = h + 0.9;
    house.add(roof);
    box(0.95, 2, 0.1, roll.between(-0.6, 0.6), 1, 2.52, dark, house);
    for (const y of h > 4.4 ? [1.5, 3.6] : [1.6]) for (const x of [-w * 0.32, w * 0.32]) {
      const glow = roll() < 0.3 ? (roll() < 0.5 ? dim : lit) : dark;
      const pane = box(1, 1.05, 0.06, x, y, 2.52, glow, house);
      pane.castShadow = false;
      box(1.14, 0.07, 0.1, x, y, 2.56, roofs, house);
      box(0.06, 1.1, 0.1, x, y, 2.56, roofs, house);
    }
  }

  // bare trees
  const bark = new THREE.MeshStandardMaterial({ color: '#2a2420', map: wood, roughness: 1 });
  const branch = (parent, length, thick, depth) => {
    const m = new THREE.Mesh(new THREE.CylinderGeometry(thick * 0.6, thick, length, 6), bark);
    m.position.y = length / 2;
    m.castShadow = depth > 1;
    const g = new THREE.Group();
    g.add(m);
    parent.add(g);
    if (depth) for (let i = 0; i < 3; i++) {
      const next = branch(g, length * roll.between(0.55, 0.75), thick * 0.58, depth - 1);
      next.position.y = length * roll.between(0.65, 1);
      next.rotation.set(roll.between(-0.8, 0.8), roll() * 6, roll.between(-0.9, 0.9));
    }
    return g;
  };
  for (const [angle, far, size] of [[-0.86, 11, 2.3], [0.62, 13.5, 2.7], [1.12, 9.5, 2], [-0.3, 17, 2.5]]) {
    const tree = branch(world, size, 0.17, 3);
    tree.position.set(Math.sin(angle) * far, 0, -Math.cos(angle) * far);
  }

  // a wreck, hazard lights still going
  const car = new THREE.Group();
  car.position.set(4.4, 0, -9.4);
  car.rotation.set(0, 0.7, 0.03);
  world.add(car);
  const shell = new THREE.MeshStandardMaterial({ color: '#4b1f1b', map: asphalt, roughness: 0.42, metalness: 0.45 });
  const side = (points, width) => {
    const shape = new THREE.Shape(points.map(([x, y]) => new THREE.Vector2(x, y)));
    const geometry = new THREE.ExtrudeGeometry(shape, { depth: width, bevelSize: 0.06, bevelThickness: 0.06, bevelSegments: 2 });
    geometry.translate(0, 0, -width / 2);
    return geometry;
  };
  const add = (geometry, material) => { const m = new THREE.Mesh(geometry, material); m.castShadow = true; car.add(m); return m; };
  add(side([[-2.05, 0.32], [2.05, 0.32], [2.1, 0.62], [1.95, 0.8], [1.0, 0.92], [-1.5, 0.95], [-2.08, 0.86]], 1.62), shell);
  add(side([[-1.4, 0.93], [0.95, 0.9], [0.35, 1.36], [-0.95, 1.4]], 1.36), dark);
  add(side([[-0.98, 1.38], [0.38, 1.35], [0.28, 1.42], [-0.88, 1.46]], 1.3), shell);
  for (const x of [-1.3, 1.32]) for (const z of [-0.82, 0.82]) {
    const wheel = add(new THREE.CylinderGeometry(0.33, 0.33, 0.2, 16), roofs);
    wheel.rotation.x = Math.PI / 2;
    wheel.position.set(x, x > 0 && z > 0 ? 0.24 : 0.33, z);
  }
  const blinkers = new THREE.MeshBasicMaterial({ color: '#ff8a1e' });
  for (const z of [-0.68, 0.68]) {
    const bulb = add(new THREE.BoxGeometry(0.05, 0.1, 0.24), blinkers);
    bulb.position.set(2.13, 0.66, z);
  }
  const blink = new THREE.PointLight('#ff7a1a', 0, 7, 1.6);
  blink.position.set(6, 0.8, -7.9);
  world.add(blink);

  // one street lamp, not well
  box(0.09, 4.6, 0.09, -3.7, 2.3, -8.6, roofs);
  box(0.9, 0.07, 0.1, -3.3, 4.58, -8.6, roofs);
  const bulbGlow = new THREE.MeshBasicMaterial({ color: '#ffcf8a' });
  box(0.34, 0.06, 0.16, -2.95, 4.52, -8.6, bulbGlow).castShadow = false;
  const lamp = new THREE.PointLight('#ffb463', 26, 15, 1.7);
  lamp.position.set(-2.95, 4.3, -8.6);
  world.add(lamp);
  const cone = new THREE.Mesh(
    new THREE.ConeGeometry(2.5, 4.5, 28, 1, true),
    new THREE.ShaderMaterial({
      transparent: true, depthWrite: false, side: THREE.DoubleSide, blending: THREE.AdditiveBlending,
      uniforms: { strength: { value: 1 } },
      vertexShader: 'varying float h; varying float e; void main(){ h = uv.y; vec3 n = normalize(normalMatrix * normal); vec4 p = modelViewMatrix * vec4(position,1.); e = abs(dot(n, normalize(-p.xyz))); gl_Position = projectionMatrix * p; }',
      fragmentShader: 'varying float h; varying float e; uniform float strength; void main(){ gl_FragColor = vec4(vec3(1.,.68,.36) * pow(h, 2.2) * pow(e, 1.6) * .2 * strength, 1.); }',
    }),
  );
  cone.position.set(-2.95, 2.25, -8.6);
  world.add(cone);

  // sky dome, brightening towards the houses; dawn raises it
  const sky = new THREE.Mesh(
    new THREE.SphereGeometry(60, 32, 20),
    new THREE.ShaderMaterial({
      side: THREE.BackSide, depthWrite: false, fog: false,
      uniforms: { near: { value: new THREE.Color() }, high: { value: new THREE.Color() }, dawn: { value: 0 }, moon: { value: 1 }, flash: { value: 0 } },
      vertexShader: 'varying vec3 toSky; void main(){ toSky = position; gl_Position = projectionMatrix * modelViewMatrix * vec4(position,1.); }',
      fragmentShader: `varying vec3 toSky; uniform vec3 near, high; uniform float dawn, moon, flash;
        float hash(vec2 p){ return fract(sin(dot(p, vec2(12.98,78.23))) * 43758.5); }
        float noise(vec2 p){ vec2 i=floor(p), f=fract(p); f = f*f*f*(f*(f*6.-15.)+10.); return mix(mix(hash(i),hash(i+vec2(1,0)),f.x), mix(hash(i+vec2(0,1)),hash(i+vec2(1,1)),f.x), f.y); }
        void main(){
          vec3 d = normalize(toSky);
          float up = max(d.y, 0.);
          vec3 c = mix(near, high, smoothstep(0., .5, up));
          vec3 m = normalize(vec3(.12,.4,-.9));
          float a = dot(d, m);
          vec2 q = d.xz / (up + .3) * 1.7;
          q = mat2(.87,.5,-.5,.87) * q + vec2(3.7, 11.3);
          q += vec2(noise(q * 1.7 + 5.), noise(q * 1.7 - 7.)) * .9;
          mat2 turn = mat2(.8,.6,-.6,.8);
          float cloud = noise(q) * .42 + noise(turn * q * 2.1 + 3.) * .3 + noise(turn * turn * q * 4.3) * .18 + noise(q * 9.1) * .1;
          float disc = smoothstep(.9988, .9991, a) * (.55 + noise(d.xy * 60.) * .3);
          c += moon * (vec3(.9,.93,1.) * disc + vec3(.24,.3,.4) * pow(max(a,0.), 90.) + vec3(.05,.07,.11) * pow(max(a,0.), 14.)) * (1. - smoothstep(.35, .95, cloud));
          c *= .7 + cloud * .6;
          c = mix(c, mix(vec3(1.,.5,.22), vec3(.32,.42,.6), smoothstep(0., .4, up)) * (.6 + cloud * .5), dawn);
          gl_FragColor = vec4(c + flash * vec3(.5,.55,.65) * (cloud + .2), 1.);
          #include <tonemapping_fragment>
          #include <colorspace_fragment>
        }`,
    }),
  );
  scene.add(sky);

  const moonlight = new THREE.DirectionalLight('#8fb2dd', 1);
  moonlight.position.set(6, 9, -15);
  scene.add(moonlight);
  const fill = new THREE.HemisphereLight('#5f7c96', '#1c1613', 0.55);
  scene.add(fill);
  const fogColour = new THREE.Color(), dawnFog = new THREE.Color('#a9826a');
  scene.fog = new THREE.FogExp2('#000', 0.04);

  // rain as short falling lines that wrap round the player
  const DROPS = 700;
  const drops = new Float32Array(DROPS * 6);
  for (let i = 0; i < DROPS; i++) {
    const x = roll.between(-9, 9), y = roll.between(0, 9), z = roll.between(-15, -1.6);
    drops.set([x, y, z, x + 0.015, y + 0.32, z], i * 6);
  }
  const rainShape = new THREE.BufferGeometry();
  rainShape.setAttribute('position', new THREE.BufferAttribute(drops, 3));
  const rain = new THREE.LineSegments(rainShape, new THREE.LineBasicMaterial({ color: '#9fb6c6', transparent: true, opacity: 0.24 }));
  rain.frustumCulled = false;
  scene.add(rain);

  let look = SKIES.fog, weather = 'fog', dawn = 0, flash = 0, nextFlash = 6;
  const api = {
    lampOn: true,
    dress(name) {
      weather = name;
      look = SKIES[name];
      sky.material.uniforms.near.value.set(look.near);
      sky.material.uniforms.high.value.set(look.high);
      sky.material.uniforms.moon.value = look.moon;
      rain.visible = name === 'rain' || name === 'storm';
      wet.roughness = rain.visible ? 0.3 : 0.72;
      api.dawn(0);
    },
    dawn(amount) {
      dawn = amount;
      sky.material.uniforms.dawn.value = amount;
      fogColour.set(look.fog).lerp(dawnFog, amount);
      scene.fog.color.copy(fogColour);
      scene.fog.density = look.density * (1 - amount * 0.35);
      moonlight.color.set('#8fb2dd').lerp(new THREE.Color('#ffb27a'), amount);
      moonlight.intensity = look.moon * 1.7 + amount * 3;
      fill.intensity = 0.5 + amount * 1.5;
    },
    // returns true on the frame lightning strikes
    tick(time, step) {
      const buzz = api.lampOn && !(Math.sin(time * 1.7) > 0.93 && Math.sin(time * 47) > -0.2) ? 1 : 0.06;
      lamp.intensity = 26 * buzz * (1 - dawn * 0.8);
      cone.material.uniforms.strength.value = buzz * (1 - dawn);
      bulbGlow.color.set('#ffcf8a').multiplyScalar(0.15 + buzz * 0.85);
      const on = time % 1.1 < 0.55 && api.lampOn;
      blinkers.color.set(on ? '#ff9a2e' : '#3a1503');
      blink.intensity = on ? 7 : 0;
      if (rain.visible) {
        const p = rainShape.attributes.position.array;
        for (let i = 0; i < p.length; i += 6) {
          let y = p[i + 1] - step * 12;
          if (y < 0) y += 9;
          p[i + 1] = y;
          p[i + 4] = y + 0.32;
        }
        rainShape.attributes.position.needsUpdate = true;
      }
      let struck = false;
      if (weather === 'storm' && (nextFlash -= step) < 0) {
        flash = 1;
        nextFlash = 7 + Math.random() * 11;
        struck = true;
      }
      flash = Math.max(0, flash - step * 2.6);
      const pulse = flash * (Math.sin(flash * 40) > -0.3 ? 1 : 0.2);
      sky.material.uniforms.flash.value = pulse;
      if (flash > 0) moonlight.intensity = look.moon * 1.7 + pulse * 7;
      return struck;
    },
  };
  api.dress('fog');
  return api;
}
