// What the night does to every surface: grime and drips across whole walls, puddles on the road, mist near
// the ground, and an edge of moonlight round the dead. These are small additions to three.js's own shaders.
import * as THREE from 'three';

// for shaders that write a colour themselves: the same tone and colour space as everything else
export const FINISH = '\n#include <tonemapping_fragment>\n#include <colorspace_fragment>\n';

// Mist lies in patches near the ground, on top of the usual fog.
const chunk = THREE.ShaderChunk;
chunk.fog_pars_vertex = '#ifdef USE_FOG\n varying float vFogDepth; varying vec3 vFogAt;\n#endif';
chunk.fog_vertex = '#ifdef USE_FOG\n vFogDepth = -mvPosition.z; vFogAt = mvPosition.xyz * mat3(viewMatrix) + cameraPosition;\n#endif';
chunk.fog_pars_fragment = '#ifdef USE_FOG\n uniform vec3 fogColor; varying float vFogDepth; varying vec3 vFogAt;\n #ifdef FOG_EXP2\n uniform float fogDensity;\n #else\n uniform float fogNear; uniform float fogFar;\n #endif\n float mHash(vec2 p){ p = fract(p * vec2(.1031, .1137)); p += dot(p, p.yx + 33.33); return fract((p.x + p.y) * p.x * 7.13); }\n float mNoise(vec2 p){ vec2 i = floor(p), f = fract(p); f = f * f * (3. - 2. * f); return mix(mix(mHash(i), mHash(i + vec2(1, 0)), f.x), mix(mHash(i + vec2(0, 1)), mHash(i + vec2(1, 1)), f.x), f.y); }\n#endif';
chunk.fog_fragment = `#ifdef USE_FOG
  #ifdef FOG_EXP2
    float fogFactor = 1. - exp(-fogDensity * fogDensity * vFogDepth * vFogDepth);
    vec2 drift = vFogAt.xz * .31;
    #ifdef COARSE
    float patches = .55 + .25 * sin(drift.x + 1.7 * sin(drift.y * .8)) + .2 * sin(drift.y * 1.9 - drift.x * .7);
    #else
    float patches = .25 + mNoise(drift * 1.6 + 7.) * .75 + mNoise(drift * 4.3) * .35;
    #endif
    float mist = 1. - exp(-max(0., vFogDepth - 1.5) * fogDensity * 1.15 * patches * exp(-max(vFogAt.y, 0.) * 1.5));
    gl_FragColor.rgb = mix(gl_FragColor.rgb, fogColor * 1.5, mist);
  #else
    float fogFactor = smoothstep(fogNear, fogFar, vFogDepth);
  #endif
  gl_FragColor.rgb = mix(gl_FragColor.rgb, fogColor, fogFactor);
#endif`;

export const NOISE = `
  float sHash(vec2 p){ p = fract(p * vec2(.1031, .1137)); p += dot(p, p.yx + 33.33); return fract((p.x + p.y) * p.x * 7.13); }
  float sNoise(vec2 p){ vec2 i = floor(p), f = fract(p); f = f*f*(3.-2.*f); return mix(mix(sHash(i), sHash(i+vec2(1,0)), f.x), mix(sHash(i+vec2(0,1)), sHash(i+vec2(1,1)), f.x), f.y); }`;

// how wet the street is, shared by every surface: 0 is damp, 1 is raining
export const wetness = { value: 0 };
export const clock = { value: 0 };

// Roughness, from the picture itself: what is darker than its surroundings is a crack, which holds dirt and shade; what is
// lighter is worn smooth. Broad noise breaks up the rest, so no wall has one shine all over. GRAIN is set for each kind.
const RELIEF = `
#ifdef USE_MAP
  float tone = dot(sampledDiffuseColor.rgb, vec3(.3, .59, .11)), about = dot(texture2D(map, vMapUv, 4.).rgb, vec3(.3, .59, .11));
  float relief = (tone - about) / (about + .05), crack = smoothstep(-.05, -.6, relief);
  roughnessFactor += crack * .2 - clamp(relief, 0., 1.) * .26 * GRAIN + (sNoise(vAt.xz * 1.9 + vAt.y * 2.3) + sNoise(vAt.xy * 7.1 + vAt.z * 5.) * .5 - .75) * .3 * GRAIN;
  diffuseColor.rgb *= 1. - .34 * crack;
#endif`;
// rain on what stands outside: darker, and it shines, most of all where it faces the sky
const WET = `
  float soaked = wetness * (.3 + .7 * smoothstep(-.1, .8, dot(normalize(vNormal), (viewMatrix * vec4(0., 1., 0., 0.)).xyz)));
  roughnessFactor *= 1. - .42 * soaked;
  diffuseColor.rgb *= 1. - .22 * soaked;`;
// rings where drops fall into a puddle
const RIPPLE = `
  if (wetness > .6 && pool > .1) {
    vec2 push = vec2(0.);
    for (int i = 0; i < 2; i++) {
      vec2 q = vAt.xz * 3.4 + float(i) * 17.3, cell = floor(q); float when = fract(clock * 1.25 + sHash(cell + float(i) * 9.));
      vec2 o = fract(q) - .5 - (vec2(sHash(cell + 3.), sHash(cell + 8.)) - .5) * .5; float r = length(o);
      push += o / max(r, .02) * sin((r - when * .45) * 48.) * smoothstep(.06, .0, abs(r - when * .45)) * (1. - when);
    }
    normal = normalize(normal + (viewMatrix * vec4(push.x, 0., push.y, 0.)).xyz * .16 * pool);
  }`;
// a slow phone gets its surfaces without the fine work. Changing this builds every surface anew, so it is done rarely
let fine = true;
const everything = new Set();
export function fineSurfaces(yes) {
  if (yes === fine) return;
  fine = yes;
  for (const material of everything) material.needsUpdate = true;
}
const GRAINS = { wall: 1, ground: 0.8, inner: 0.7, car: 0.5, skin: 0.5, living: 0.45, haired: 0.45, bare: 1 };

const WALL = `
  float along = vAt.x + vAt.z * 1.03;
  float broad = sNoise(vec2(along * .42, vAt.y * .5 + 9.));
  diffuseColor.rgb *= mix(.68, 1.12, broad);
  float run = sNoise(vec2(along * 3.1, vAt.y * .22 + 3.)) * .65 + sNoise(vec2(along * 9.7, vAt.y * .4)) * .35;
  diffuseColor.rgb *= 1. - .6 * smoothstep(.52, .82, run) * (.35 + .65 * broad);
  float foot = smoothstep(1.5, .1, vAt.y + (sNoise(vec2(along * 2.3, 1.)) - .5) * .9);
  diffuseColor.rgb = mix(diffuseColor.rgb, vec3(.045, .04, .03), foot * .62);`;
const INNER = `
  float side = vAt.x + vAt.z * 1.03;
  float damp = sNoise(vec2(side * .7, vAt.y * .8 + 4.)) * .6 + sNoise(vec2(side * 2.9, vAt.y * 1.7)) * .4;
  diffuseColor.rgb *= mix(1.08, .5, smoothstep(.5, .8, damp));
  diffuseColor.rgb *= mix(.55, 1., smoothstep(.0, .7, vAt.y + sNoise(vec2(side * 3., 2.)) * .3));`;
const GROUND = `
  float lie = sNoise(vAt.xz * .33 + 4.) * .62 + sNoise(vAt.xz * 1.1) * .27 + sNoise(vAt.xz * 4.7) * .11;
  float pool = smoothstep(.60 - wetness * .16, .71 - wetness * .13, lie) * poolDepth;
  float damp = max(pool, smoothstep(.42 - wetness * .4, .64 - wetness * .2, lie) * .6);
  diffuseColor.rgb *= mix(.78, 1.15, sNoise(vAt.xz * .21)) * (1. - .55 * damp);`;

// rust in a few bad places, dull dirty paint everywhere else
const CAR = `
  vec3 rusty = diffuseColor.rgb;
  float bad = smoothstep(.58, .74, sNoise(vAt.xy * 1.3 + vAt.z * 1.1) * .7 + sNoise(vAt.zy * 5.3) * .3);
  diffuseColor.rgb = mix(diffuse * vec3(.44, .43, .41), rusty, bad);
  diffuseColor.rgb *= mix(.55, 1., smoothstep(.3, 1.3, vAt.y + sNoise(vAt.xz * 3.) * .4));`;

// kind: 'wall' streaks and grime, 'ground' puddles, 'car' rust, 'skin' a moonlit edge and wet blood, 'bare' and 'roof' nothing of their own,
// 'living' the edge alone, 'haired' the
// same, except on the hair: strips that stand on edge would each get a pale line of light
export function weathered(material, kind, { depth = 1 } = {}) {
  everything.add(material);
  material.addEventListener('dispose', () => everything.delete(material));
  material.onBeforeCompile = (shader) => {
    shader.uniforms.wetness = wetness;
    shader.uniforms.clock = clock;
    shader.uniforms.poolDepth = { value: depth };
    shader.vertexShader = shader.vertexShader
      .replace('#include <common>', '#include <common>\nvarying vec3 vAt;')
      .replace('#include <fog_vertex>', '#include <fog_vertex>\nvAt = (modelMatrix * vec4(transformed, 1.)).xyz;');
    let f = shader.fragmentShader.replace('#include <common>', `#include <common>\nvarying vec3 vAt; uniform float wetness, poolDepth, clock;${NOISE}`);
    const wet = fine && ['wall', 'car', 'skin', 'living', 'haired', 'roof'].includes(kind) ? WET : '';
    f = f.replace('#include <roughnessmap_fragment>', `#include <roughnessmap_fragment>${fine ? RELIEF.replaceAll('GRAIN', (GRAINS[kind] ?? 1).toFixed(2)) : ''}${wet}\n  /*more*/\n  roughnessFactor = clamp(roughnessFactor, .04, 1.);`);
    if (kind === 'wall') f = f.replace('#include <map_fragment>', `#include <map_fragment>${WALL}`);
    if (kind === 'inner') f = f.replace('#include <map_fragment>', `#include <map_fragment>${INNER}`);
    if (kind === 'car') f = f.replace('#include <map_fragment>', `#include <map_fragment>${CAR}`);
    if (kind === 'ground') {
      f = f
        .replace('#include <map_fragment>', `#include <map_fragment>${GROUND}`)
        .replace('/*more*/', 'roughnessFactor = mix(mix(roughnessFactor, .42, damp), .035, pool);')
        .replace('#include <normal_fragment_maps>', '#include <normal_fragment_maps>\nnormal = normalize(mix(normal, nonPerturbedNormal, pool * .96));' + (fine ? RIPPLE : ''));
    }
    if (kind === 'skin' || kind === 'living' || kind === 'haired') {
      // cloth stays cloth on the living: only the dead have blood on them
      if (kind === 'skin') f = f.replace('/*more*/', '/*more*/\nfloat gore = smoothstep(.05, .22, diffuseColor.r - max(diffuseColor.g, diffuseColor.b) * 1.7);\nroughnessFactor = mix(roughnessFactor, .24, gore);');
      // bare skin is smoother than cloth, and warmer than any red shirt
      if (fine) f = f.replace('/*more*/', 'float flesh = smoothstep(.01, .05, diffuseColor.r - diffuseColor.g) * smoothstep(.0, .025, diffuseColor.g - diffuseColor.b) * smoothstep(.5, .3, diffuseColor.r - diffuseColor.b) * smoothstep(.06, .16, diffuseColor.r);\n  roughnessFactor = mix(roughnessFactor, .5 * (1. - .3 * soaked), flesh * .8);');
      if (kind === 'haired') f = f.replace('#include <normal_fragment_maps>', '#include <normal_fragment_maps>\nif (vMapUv.x > .5 && vMapUv.y < .44) normal = normalize(vNormal);');
      f = f.replace('#include <opaque_fragment>', `float rim = pow(1. - clamp(dot(normal, normalize(vViewPosition)), 0., 1.), 3.2);
          ${kind === 'haired' ? 'if (vMapUv.x > .5 && vMapUv.y < .44) { rim = 0.; outgoingLight -= reflectedLight.directSpecular + reflectedLight.indirectSpecular; }' : ''}
          outgoingLight += rim * vec3(.13, .2, .31) * (.35 + .65 * smoothstep(.0, 1.6, vAt.y)) * (diffuseColor.rgb * 1.6 + .1);
          #include <opaque_fragment>`);
    }
    shader.fragmentShader = fine ? f : `#define COARSE\n${f}`;
  };
  material.customProgramCacheKey = () => `${kind}${fine ? '' : ' coarse'}`;
  return material;
}

// What shiny things reflect: this sky, dark houses round about, and the street lamps. Drawn once for each kind of weather.
export function reflections(renderer, sky, look) {
  const small = new THREE.Scene(), box = new THREE.BoxGeometry(1, 1, 1);
  const dome = new THREE.Mesh(sky.geometry, sky.material);
  small.add(dome);
  const put = (colour, power, size, at) => {
    const m = new THREE.Mesh(box, new THREE.MeshBasicMaterial({ color: new THREE.Color(colour).multiplyScalar(power) }));
    m.scale.set(...size);
    m.position.set(...at);
    small.add(m);
  };
  put(look.fog, 0.35, [80, 0.2, 80], [0, -1.7, 0]);
  [[-13, 5, 6], [-5, 4, 6], [3, 6.5, 7], [12, 6, 6], [-9, 5, -6], [9, 5, -6]].forEach(([x, h, z], i) => put(look.fog, 0.28, [6.4, h, 5], [x, h / 2 - 1.6, i < 4 ? -z - 8 : -z + 8]));
  put('#ffb463', 16, [0.7, 0.35, 0.7], [-3.8, 4, -6]);
  put('#ffb463', 16, [0.7, 0.35, 0.7], [13.9, 4, -6]);
  put('#ff9a4a', 2.2, [1, 1.1, 0.2], [4.6, 1.9, -12.3]);
  put('#ffd9a8', 1.4, [2.6, 0.7, 0.2], [0.5, 3.4, 9]);
  const maker = new THREE.PMREMGenerator(renderer), made = maker.fromScene(small, 0.012, 0.1, 100);
  maker.dispose();
  small.traverse((m) => m !== dome && m.material?.dispose());
  box.dispose();
  return made;
}
