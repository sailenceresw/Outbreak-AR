// What a fight leaves behind: holes where bullets went in, and blood where it fell. The oldest makes room for the newest.
import * as THREE from 'three';
import { FINISH, NOISE } from './surface.js';

const MOST = 90;
export function createMarks(scene) {
  const plate = new THREE.PlaneGeometry(1, 1);
  const about = new THREE.InstancedBufferAttribute(new Float32Array(MOST * 3), 3);
  plate.setAttribute('about', about);
  const look = new THREE.ShaderMaterial({
    transparent: true, depthWrite: false, polygonOffset: true, polygonOffsetFactor: -4, polygonOffsetUnits: -4, uniforms: { now: { value: 0 } },
    vertexShader: 'attribute vec3 about; varying vec3 what; varying vec2 at; void main(){ what = about; at = uv * 2. - 1.; gl_Position = projectionMatrix * modelViewMatrix * instanceMatrix * vec4(position, 1.); }',
    // about: 1 for blood, a number of its own, and when it was made
    fragmentShader: `varying vec3 what; varying vec2 at; uniform float now; ${NOISE}
      void main(){
        float d = length(at), turn = atan(at.y, at.x), a; vec3 c;
        if (what.x > .5) {
          float edge = sNoise(vec2(turn * 1.6 + what.y * 9., what.y * 50.)) * .5 + sNoise(at * 5. + what.y * 70.) * .5;
          float grown = min(1., .35 + (now - what.z) * .5);
          a = smoothstep(.12, .0, d / grown - .35 - edge * .5) * .86;
          c = vec3(.028, .0016, .001) * (.6 + edge);
        } else {
          float chips = sNoise(vec2(turn * 2.4, what.y * 80.));
          a = max(smoothstep(.3, .16, d), smoothstep(.35 + chips * .6, .1 + chips * .3, d) * .55);
          c = mix(vec3(.03, .027, .024), vec3(.002), smoothstep(.4, .2, d));
        }
        if (a < .01) discard;
        gl_FragColor = vec4(c, a);${FINISH}
      }`,
  });
  const all = new THREE.InstancedMesh(plate, look, MOST);
  all.count = 0;
  all.frustumCulled = false;
  all.renderOrder = 1;
  scene.add(all);
  const matrix = new THREE.Matrix4(), turn = new THREE.Quaternion(), spin = new THREE.Quaternion(), out = new THREE.Vector3(0, 0, 1), size = new THREE.Vector3(), place = new THREE.Vector3();
  let next = 0;
  function leave(blood, at, face, wide) {
    turn.setFromUnitVectors(out, face).multiply(spin.setFromAxisAngle(out, Math.random() * 6.283));
    all.setMatrixAt(next, matrix.compose(place.copy(at).addScaledVector(face, 0.006 + next * 0.00004), turn, size.setScalar(wide)));
    about.setXYZ(next, blood ? 1 : 0, Math.random(), look.uniforms.now.value);
    all.instanceMatrix.needsUpdate = about.needsUpdate = true;
    next = (next + 1) % MOST;
    all.count = Math.min(MOST, Math.max(all.count, next || MOST));
  }
  return {
    hole: (at, face, wide = 0.09) => leave(false, at, face, wide),
    blood: (at, face, wide = 0.4) => leave(true, at, face, wide),
    clear() { all.count = next = 0; },
    set shown(yes) { all.visible = yes; },
    tick(time) { look.uniforms.now.value = time; },
  };
}
