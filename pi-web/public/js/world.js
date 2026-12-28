// The street outside the player's door, modelled in Blender (art/street.py), under a sky with weather.
// In the player's own room (camera mode) all of it steps aside and only the light is left.
import * as THREE from 'three';
import { dice } from './rules.js';
import { picture, place } from './models.js';
import { ROOMS } from './rooms.js';
import { layGround } from './town.js';
import { FINISH, clock, reflections, weathered, wetness } from './surface.js';

const SKIES = {
  fog: { fog: '#28343a', near: '#28343a', high: '#0b1216', density: 0.062, moon: 0.5 },
  rain: { fog: '#1a242c', near: '#1c2831', high: '#070c11', density: 0.045, moon: 0.4 },
  clear: { fog: '#172230', near: '#22334a', high: '#060a14', density: 0.026, moon: 1.15 },
  storm: { fog: '#1c2326', near: '#222c2e', high: '#050708', density: 0.05, moon: 0.35 },
};


const ROUGH = { asphalt: 0.72, glass: 0.12, car: 0.32, metal: 0.45, stone: 0.85, paint: 0.7, gloss: 0.42 };
const SOFT = { metal: [0.7, 0.7] };
// what the weather has got at, and how
const WEATHER = { siding: 'wall', brick: 'wall', paint: 'wall', door: 'wall', asphalt: 'ground', stone: 'ground', line: 'ground', car: 'car', plaster: 'inner', roof: 'roof' };
const PLAIN = { car: '#ffffff', rubber: '#0b0b0c', gloss: '#e8e4da', bulb: null, blink: null, tail: null, line: '#6f6c60', dim: null };

export async function buildWorld(scene, renderer) {
  const roll = dice(4242);
  const world = new THREE.Group();
  scene.add(world);
  const glow = { bulb: new THREE.MeshBasicMaterial({ color: '#ffd9a0' }), blink: new THREE.MeshBasicMaterial({ color: '#ff8a1e' }), tail: new THREE.MeshStandardMaterial({ color: '#2c0403', roughness: 0.18 }) };
  let rust = null;
  const bumps = [];
  const build = (parts, into = world) => Promise.all(parts.map(async ({ name, geometry }) => {
    let material = glow[name] || made[name];
    if (!material) {
      const lit = name === 'lit' || name === 'dim' || name === 'sign', bare = name in PLAIN && !lit;
      const map = bare ? null : await picture(`s-${lit && name !== 'sign' ? 'lit' : name}`, { repeat: true });
      if (lit) material = new THREE.MeshBasicMaterial({ map, color: new THREE.Color(name === 'dim' ? '#4d443c' : '#ffffff').multiplyScalar({ dim: 1, sign: 1.25 }[name] || 1.9) });
      else {
        material = new THREE.MeshStandardMaterial({ map, normalScale: new THREE.Vector2(...(SOFT[name] || [1, 1])), vertexColors: true, color: PLAIN[name] || '#ffffff', roughness: ROUGH[name] ?? 0.92, metalness: name === 'car' ? 0.12 : name === 'metal' ? 0.4 : 0 });
        if (map || WEATHER[name]) weathered(material, WEATHER[name] || 'bare', { depth: name === 'asphalt' || name === 'line' ? 1 : 0.35 });
      }
    }
    if (!made[name] && !glow[name] && !(name in PLAIN) && !['lit', 'glass', 'sign'].includes(name)) bumps.push([name, material]);
    if (name === 'car') rust = material;
    made[name] = material;
    const m = new THREE.Mesh(geometry, material);
    m.receiveShadow = true;
    m.castShadow = !['asphalt', 'grass', 'stone', 'line', 'lit', 'dim', 'sign'].includes(name);
    into.add(m);
  }));
  const made = {};
  const street = await place('street');
  layGround(street.filter(({ name }) => ['asphalt', 'grass', 'stone'].includes(name)).map(({ geometry }) => ({ position: geometry.attributes.position.array, index: geometry.index.array })));
  await build(street);
  // rust eats the wreck's paint
  rust.map = await picture('s-metal', { repeat: true });
  const { bulb: bulbGlow, blink: blinkers } = glow;
  const blink = new THREE.PointLight('#ff7a1a', 0, 7, 1.6);
  blink.position.set(3.2, 0.75, -9.2);
  world.add(blink);
  // two lamps are lit at a time: these on the first street, those on the back road
  const LAMP = [-3.78, 5.6, -14.35], LAMPS = [[LAMP, [13.9, 5.6, -14.35]], [[-27.4, 3.1, -44], [-13.2, 3.6, -47.8]], [[15.6, 4.4, -44.8], [-4.98, 5.6, -40.95]]];
  const lamp = new THREE.PointLight('#ffb463', 60, 20, 1.6);
  lamp.position.set(...LAMP);
  world.add(lamp);
  const far = new THREE.PointLight('#ffb463', 40, 18, 1.6);
  far.position.set(13.9, 5.6, -14.35);
  world.add(far);
  const cone = new THREE.Mesh(
    new THREE.ConeGeometry(2.9, 5.6, 28, 1, true),
    new THREE.ShaderMaterial({
      transparent: true, depthWrite: false, side: THREE.DoubleSide, blending: THREE.AdditiveBlending,
      uniforms: { strength: { value: 1 } },
      vertexShader: 'varying float h; varying float e; void main(){ h = uv.y; vec3 n = normalize(normalMatrix * normal); vec4 p = modelViewMatrix * vec4(position,1.); e = abs(dot(n, normalize(-p.xyz))); gl_Position = projectionMatrix * p; }',
      fragmentShader: `varying float h; varying float e; uniform float strength; void main(){ gl_FragColor = vec4(vec3(1.,.68,.36) * pow(max(h, 0.), 2.2) * pow(max(e, 0.), 1.6) * .12 * strength, 1.);${FINISH} }`,
    }),
  );
  cone.position.set(LAMP[0], 2.85, LAMP[2]);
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
          c += moon * (vec3(1.7,1.76,1.9) * disc + vec3(.24,.3,.4) * pow(max(a,0.), 90.) + vec3(.05,.07,.11) * pow(max(a,0.), 14.)) * (1. - smoothstep(.35, .95, cloud));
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
  scene.add(moonlight, moonlight.target);
  // the moon never moves, so its shadows are drawn once and kept
  moonlight.position.set(9, 17, -17);
  Object.assign(moonlight.shadow.camera, { left: -44, right: 44, top: 34, bottom: -34, near: 1, far: 90 });
  moonlight.shadow.mapSize.set(2048, 2048);
  moonlight.shadow.bias = -0.0008;
  moonlight.shadow.normalBias = 0.06;
  moonlight.shadow.autoUpdate = false;
  const fill = new THREE.HemisphereLight('#5f7c96', '#1c1613', 0.3);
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

  // specks of ash that drift past, bright where the torch finds them
  const SPECKS = 150, speckAt = new Float32Array(SPECKS * 3);
  for (let i = 0; i < SPECKS * 3; i++) speckAt[i] = roll.between(0, 1);
  const specks = new THREE.Points(
    new THREE.BufferGeometry().setAttribute('position', new THREE.BufferAttribute(speckAt, 3)),
    new THREE.ShaderMaterial({
      transparent: true, depthWrite: false, blending: THREE.AdditiveBlending,
      uniforms: { time: { value: 0 }, tall: { value: 800 }, torch: { value: 1 } },
      vertexShader: `uniform float time, tall, torch; varying float lit;
        void main(){
          vec3 room = vec3(7., 3.4, 7.);
          vec3 p = position * room + vec3(sin(time * .31 + position.y * 40.) * .35 + time * .11, -time * (.05 + position.x * .06), cos(time * .23 + position.z * 40.) * .35);
          p = mod(p - cameraPosition, room) - room * .5 + cameraPosition;
          vec4 v = viewMatrix * vec4(p, 1.);
          float far = max(.05, -v.z);
          float beam = smoothstep(.46, .1, length(v.xy) / far) * torch;
          lit = (.03 + beam * .55) * smoothstep(3.5, 2.2, far) * smoothstep(.25, .8, far);
          gl_PointSize = clamp(tall * .0065 * (.5 + position.z) / far, 1.5, 9.);
          gl_Position = projectionMatrix * v;
        }`,
      fragmentShader: `varying float lit; void main(){ float d = length(gl_PointCoord - .5) * 2.; gl_FragColor = vec4(vec3(1.,.86,.68) * lit * smoothstep(1., .1, d), 1.);${FINISH} }`,
    }),
  );
  specks.frustumCulled = false;
  scene.add(specks);

  const mirrors = {}, rooms = {}, quarter = new THREE.Group();
  world.add(quarter);
  let part = 0;
  // the lamps and the moon's shadows belong to the part of town you are in
  function near(next) {
    part = next;
    const [a, b] = LAMPS[part];
    lamp.position.set(...a);
    far.position.set(...b);
    cone.visible = !part;
    moonlight.position.set(9, 17, part ? -57 : -17);
    moonlight.target.position.set(0, 0, part ? -40 : 0);
    moonlight.target.updateMatrixWorld();
    moonlight.shadow.needsUpdate = moonlight.castShadow;
  }
  let within = null;
  let look = SKIES.fog, weather = 'fog', dawn = 0, flash = 0, nextFlash = 6, inRoom = false, daylight = 0.5;
  const api = {
    lampOn: true,
    specks,
    // moonlight shadows are the first thing a slower phone gives up
    shadows(on) {
      moonlight.castShadow = on;
      moonlight.shadow.needsUpdate = on;
    },
    // camera mode: the street steps aside, and light follows how bright the real room is (0 to 1)
    room(on) {
      inRoom = on;
      within = null;
      for (const r of Object.values(rooms)) r.visible = false;
      near(part);
      world.visible = sky.visible = specks.visible = !on;
      api.dress(weather);
    },
    // behind a door: the street goes, the room comes, and its two lamps are the only light but yours
    inside(name, lit = true) {
      api.room(false);
      if (!name) return;
      within = { name, lit };
      for (const [other, r] of Object.entries(rooms)) r.visible = other === name;
      world.visible = sky.visible = rain.visible = false;
      const [a, b] = ROOMS[name].lamps;
      lamp.position.set(a[0], a[1] - 0.12, a[2]);
      far.position.set(b[0], b[1] - 0.12, b[2]);
      moonlight.intensity = 0;
      fill.intensity = 0.16;
      scene.fog.color.set('#0b0c0d');
      scene.fog.density = 0.05;
      wetness.value = 0;
    },
    // the brightest lamp and how much mist there is to catch its light
    lamp,
    get mist() { return within ? [0.05, 0.004] : { fog: [0.2, 0.02], rain: [0.13, 0.014], storm: [0.14, 0.014], clear: [0.07, 0.008] }[weather]; },
    get raining() { return rain.visible; },
    get within() { return within?.name || null; },
    brightness(value) {
      daylight = value;
      if (inRoom) fill.intensity = 0.35 + value * 2.6;
    },
    dress(name) {
      weather = name;
      look = SKIES[name];
      sky.material.uniforms.near.value.set(look.near);
      sky.material.uniforms.high.value.set(look.high);
      sky.material.uniforms.moon.value = look.moon;
      const falling = name === 'rain' || name === 'storm';
      rain.visible = falling && !inRoom;
      wetness.value = falling ? 1 : name === 'fog' ? 0.35 : 0;
      api.dawn(0);
      mirrors[name] ||= reflections(renderer, sky, look);
      scene.environment = mirrors[name].texture;
    },
    dawn(amount) {
      dawn = amount;
      sky.material.uniforms.dawn.value = amount;
      fogColour.set(look.fog).lerp(dawnFog, amount);
      scene.fog.color.copy(fogColour);
      scene.fog.density = look.density * (1 - amount * 0.35);
      moonlight.color.set('#8fb2dd').lerp(new THREE.Color('#ffb27a'), amount);
      moonlight.intensity = look.moon * 2.6 + amount * 3;
      fill.intensity = inRoom ? 0.35 + daylight * 2.6 : 0.3 + amount * 1.5;
      if (inRoom) scene.fog.density = 0.004;
    },
    rooms: () => Promise.all(Object.keys(ROOMS).map(async (name) => {
      if (rooms[name]) return;
      const group = (rooms[name] = new THREE.Group());
      group.visible = within?.name === name;
      scene.add(group);
      await build(await place(`room-${name}`), group);
      for (const m of group.children) m.castShadow = m.material !== made.plaster;
    })),
    // the roughness of brick, wood and tar: worth having, not worth waiting for
    town: async () => {
      await build(await place('town'));
      const north = await place('quarter');
      layGround(north.filter(({ name }) => ['asphalt', 'grass', 'stone'].includes(name)).map(({ geometry }) => ({ position: geometry.attributes.position.array, index: geometry.index.array })));
      await build(north, quarter);
      moonlight.shadow.needsUpdate = moonlight.castShadow;
    },
    // under a roof the rain is only a sound
    sheltered(yes) { rain.visible = !yes && !inRoom && !within && (weather === 'rain' || weather === 'storm'); },
    // keeps the sky and the rain round somebody who walks
    follow(x, z) {
      sky.position.set(x, 0, z);
      rain.position.set(x, 0, z + 8);
      // from your own porch the houses hide it
      quarter.visible = z < -5;
      const next = z > -26 ? 0 : x < 1 ? 1 : 2;
      if (next !== part && !within) near(next);
    },
    detail: () => Promise.all(bumps.map(async ([name, material]) => {
      material.normalMap = await picture(`s-${name}-n`, { data: true, repeat: true });
      material.needsUpdate = true;
    })),
    // returns true on the frame lightning strikes
    tick(time, step) {
      clock.value = time;
      const buzz = api.lampOn && !(Math.sin(time * 1.7) > 0.93 && Math.sin(time * 47) > -0.2) ? 1 : 0.06;
      lamp.intensity = 60 * buzz * (1 - dawn * 0.8);
      far.intensity = api.lampOn ? 40 * (1 - dawn * 0.8) : 0;
      if (within) {
        // one lamp holds, the other is on its way out
        const weak = Math.sin(time * 2.3) > 0.2 && Math.sin(time * 31) > -0.5 ? 1 : 0.25;
        lamp.intensity = within.lit ? 5.5 : 0;
        far.intensity = within.lit ? 4.5 * weak : 0;
        blink.intensity = 0;
        scene.environmentIntensity = within.lit ? 0.35 : 0.16;
        bulbGlow.color.set('#ffcf8a').multiplyScalar(within.lit ? 6 : 0.05);
        specks.material.uniforms.time.value = time;
        return false;
      }
      cone.material.uniforms.strength.value = buzz * (1 - dawn);
      scene.environmentIntensity = inRoom ? 0.5 : api.lampOn ? 1 + dawn * 0.4 : 0.3;
      specks.material.uniforms.time.value = time;
      bulbGlow.color.set('#ffcf8a').multiplyScalar(0.04 + buzz ** 1.6 * 9);
      const on = time % 1.1 < 0.55 && api.lampOn;
      blinkers.color.set(on ? '#ff8a1e' : '#3a1503').multiplyScalar(on ? 5 : 1);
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
      if (flash > 0) moonlight.intensity = look.moon * 2.6 + pulse * 9;
      return struck;
    },
  };
  api.dress('fog');
  return api;
}
