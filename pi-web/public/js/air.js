// What lies between the camera and things: soft shade where surfaces meet, and light caught by the mist. Both come from
// how deep the picture is at each dot, at half size, and are blurred a little before the lens lays them over the street.
import * as THREE from 'three';
import { NOISE } from './surface.js';

export const AIR = `
  uniform highp sampler2D depth; uniform vec2 lens, ends, px; uniform mat4 stand;
  uniform vec3 torchAt, torchTo, lampAt, moist; uniform vec2 torchPower; uniform float lampPower, time;
  ${NOISE}
  float deep(vec2 p){ return ends.x * ends.y / (ends.y - texture2D(depth, p).r * (ends.y - ends.x)); }
  vec3 spot(vec2 p, float z){ return vec3((p * 2. - 1.) / lens * z, -z); }
  void main(){
    float z = deep(at); vec3 here = spot(at, z);
    float wild = fract(52.9829189 * fract(dot(gl_FragCoord.xy, vec2(.06711056, .00583715))));
    float shade = 1.;
    if (z < 17.) {
      // which way the surface looks, from whichever neighbours lie on it
      vec3 r = spot(at + vec2(px.x, 0.), deep(at + vec2(px.x, 0.))) - here, l = here - spot(at - vec2(px.x, 0.), deep(at - vec2(px.x, 0.)));
      vec3 u = spot(at + vec2(0., px.y), deep(at + vec2(0., px.y))) - here, d = here - spot(at - vec2(0., px.y), deep(at - vec2(0., px.y)));
      vec3 n = normalize(cross(abs(r.z) < abs(l.z) ? r : l, abs(u.z) < abs(d.z) ? u : d));
      float wide = min(.42 * lens.y * .5 / z, .16), hidden = 0.;
      for (int i = 0; i < 8; i++) {
        float k = (float(i) + .5 + wild * .5) / 8.5, a = (float(i) * 2.4 + wild * 6.283);
        vec2 p = at + vec2(cos(a) * lens.x / lens.y, sin(a)) * wide * k;
        vec3 to = spot(p, deep(p)) - here; float far = dot(to, to);
        hidden += max(0., dot(n, to) / sqrt(far + 1e-5) - .12) * smoothstep(.3, .0, far);
      }
      shade = mix(clamp(1. - hidden * .46, .15, 1.), 1., max(smoothstep(9., 17., z), smoothstep(1.1, .7, z)));
    }
    // the torch, seen from the side in moving mist
    vec3 way = normalize(spot(at, 1.)), light = vec3(0.); float end = min(length(here), 13.), leap = end / 7., caught = 0.;
    for (int i = 0; i < 7; i++) {
      vec3 p = way * (float(i) + wild) * leap, off = p - torchAt; float away = length(off);
      float beam = smoothstep(torchPower.y, 1., dot(off / away, torchTo)) * smoothstep(.2, 1.2, away);
      vec3 w = (stand * vec4(p, 1.)).xyz;
      float mist = sNoise(w.xz * .9 + vec2(time * .22, w.y * 1.1)) * .6 + sNoise(w.xy * 2.1 - vec2(time * .3, w.z)) * .4;
      caught += beam * mist * mist / (1. + away * away * .16);
    }
    light += vec3(1., .86, .66) * caught * leap * torchPower.x * moist.x;
    // a lamp's halo, worked out exactly along the line of sight and cut off by whatever stands in front
    float b = dot(lampAt, way), h = sqrt(max(.04, dot(lampAt, lampAt) - b * b));
    light += vec3(1., .6, .27) * lampPower * moist.y * (atan((min(length(here), 40.) - b) / h) + atan(b / h)) / h;
    gl_FragColor = vec4(light, shade);
  }`;
export const SOFTEN = `uniform sampler2D from; uniform vec2 px;
  void main(){ gl_FragColor = (texture2D(from, at + px * vec2(-1.5, -.5)) + texture2D(from, at + px * vec2(.5, -1.5)) + texture2D(from, at + px * vec2(1.5, .5)) + texture2D(from, at + px * vec2(-.5, 1.5))) * .25; }`;

export const airUniforms = () => ({
  depth: { value: null }, lens: { value: new THREE.Vector2(1, 1) }, ends: { value: new THREE.Vector2(0.04, 90) }, px: { value: new THREE.Vector2() }, stand: { value: new THREE.Matrix4() },
  torchAt: { value: new THREE.Vector3() }, torchTo: { value: new THREE.Vector3(0, 0, -1) }, torchPower: { value: new THREE.Vector2() }, lampAt: { value: new THREE.Vector3() }, lampPower: { value: 0 }, moist: { value: new THREE.Vector3() }, time: { value: 0 },
});
