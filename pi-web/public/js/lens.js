// The camera between the street and the player's eye: glow round bright things, film colour, grain and a dark rim.
// The street is drawn into a deep-colour picture first, then finished in one pass. A phone without room for that
// skips it and draws straight to the screen.
import * as THREE from 'three';
import { AIR, SOFTEN, airUniforms } from './air.js';

const VERTEX = 'varying vec2 at; void main(){ at = position.xy * .5 + .5; gl_Position = vec4(position.xy, 0., 1.); }';
const pass = (fragmentShader, uniforms, blending = THREE.NoBlending) =>
  new THREE.ShaderMaterial({ vertexShader: VERTEX, fragmentShader: `varying vec2 at; ${fragmentShader}`, uniforms, blending, depthTest: false, depthWrite: false, toneMapped: false, transparent: blending !== THREE.NoBlending });

const DEPTH = 5;

export function createLens(renderer) {
  const able = renderer.extensions.has('EXT_color_buffer_float') || renderer.extensions.has('EXT_color_buffer_half_float');
  const flat = new THREE.OrthographicCamera(-1, 1, 1, -1, 0, 1);
  const page = new THREE.Mesh(new THREE.BufferGeometry().setAttribute('position', new THREE.Float32BufferAttribute([-1, -1, 0, 3, -1, 0, -1, 3, 0], 3)));
  page.frustumCulled = false;
  const texel = () => ({ value: new THREE.Vector2() });
  // the first step down keeps only what is bright, and holds back single sparkling dots
  const first = pass(`uniform sampler2D from; uniform vec2 px;
    vec3 take(vec2 o){ vec3 c = min(texture2D(from, at + o * px).rgb, vec3(24.)); float l = max(c.r, max(c.g, c.b)); return c * smoothstep(.75, 2.2, l) / (1. + l * .22); }
    void main(){ gl_FragColor = vec4((take(vec2(-1.)) + take(vec2(1.,-1.)) + take(vec2(-1.,1.)) + take(vec2(1.))) * .25, 1.); }`, { from: { value: null }, px: texel() });
  const down = pass(`uniform sampler2D from; uniform vec2 px;
    void main(){ gl_FragColor = vec4((texture2D(from, at).rgb * 4. + texture2D(from, at + px).rgb + texture2D(from, at - px).rgb + texture2D(from, at + vec2(px.x,-px.y)).rgb + texture2D(from, at + vec2(-px.x,px.y)).rgb) / 8., 1.); }`, { from: { value: null }, px: texel() });
  const up = pass(`uniform sampler2D from; uniform vec2 px; uniform float power;
    void main(){ vec2 h = px * .5; vec3 c = texture2D(from, at + vec2(px.x,0.)).rgb + texture2D(from, at - vec2(px.x,0.)).rgb + texture2D(from, at + vec2(0.,px.y)).rgb + texture2D(from, at - vec2(0.,px.y)).rgb;
      c += 2. * (texture2D(from, at + h).rgb + texture2D(from, at - h).rgb + texture2D(from, at + vec2(h.x,-h.y)).rgb + texture2D(from, at + vec2(-h.x,h.y)).rgb);
      gl_FragColor = vec4(c / 12. * power, 1.); }`, { from: { value: null }, px: texel(), power: { value: 0.85 } }, THREE.AdditiveBlending);
  const air = pass(AIR, airUniforms()), soften = pass(SOFTEN, { from: { value: null }, px: texel() });
  const last = pass(`uniform sampler2D street, glow, mist; uniform float exposure, time, hurt, through, airy; uniform vec2 size;
    vec3 film(vec3 x){ // the ACES curve, fitted by Stephen Hill, as three.js has it
      const mat3 a = mat3(.59719,.07600,.02840, .35458,.90834,.13383, .04823,.01566,.83777), b = mat3(1.60475,-.10208,-.00327, -.53108,1.10813,-.07276, -.07367,-.00605,1.07602);
      x = a * x; x = (x * (x + .0245786) - .000090537) / (x * (.983729 * x + .4329510) + .238081); return clamp(b * x, 0., 1.); }
    void main(){
      vec2 mid = at - .5; float off = dot(mid, mid);
      vec4 seen = texture2D(street, at);
      vec3 c = seen.rgb;
      // shade lies on surfaces, never on what shines by itself
      if (airy > .5) { vec4 a = texture2D(mist, at); c = c * mix(a.a, 1., smoothstep(.6, 2.4, max(c.r, max(c.g, c.b)))) + a.rgb; }
      c += texture2D(glow, at).rgb * .55;
      c = film(c * exposure / .6);
      float l = dot(c, vec3(.2126,.7152,.0722));
      c = mix(vec3(l), c, .92 - hurt * .5);
      c += (1. - smoothstep(0., .22, l)) * vec3(-.004, .0015, .0075);
      c *= mix(vec3(1.), vec3(1.05, 1.0, .93), smoothstep(.1, .7, l));
      c *= 1. - smoothstep(.12, .62, off) * .62 * (1. - through);
      c = mix(c * 12.92, 1.055 * pow(max(c, vec3(1e-5)), vec3(1. / 2.4)) - .055, step(.0031308, c));
      vec2 g = floor(at * size) + fract(time) * vec2(517., 311.);
      float grain = fract(sin(dot(mod(g, 1021.), vec2(12.9898, 78.233))) * 43758.5453) - .5;
      // in the player's own room the camera picture lies behind, so only what is there may cover it
      float solid = mix(1., clamp(max(seen.a, l), 0., 1.), through);
      gl_FragColor = vec4(c + grain * (.034 - .02 * l) * solid, solid);
    }`, { street: { value: null }, glow: { value: null }, mist: { value: null }, airy: { value: 0 }, exposure: { value: 1 }, time: { value: 0 }, hurt: { value: 0 }, through: { value: 0 }, size: texel() });

  let street = null, steps = [], haze = [], proven = false, refused = false;
  const gl = renderer.getContext();
  const draw = (material, to) => {
    page.material = material;
    renderer.setRenderTarget(to);
    renderer.render(page, flat);
  };
  function clear() {
    street?.dispose();
    street?.depthTexture?.dispose();
    for (const s of [...steps, ...haze]) s.dispose();
    street = null;
    steps = [];
    haze = [];
  }
  return {
    able,
    // sides: how many times each edge is sampled to smooth it; none turns the lens off
    // deep: whether shade and lit mist are worked out as well
    size(width, height, samples, deep = false) {
      clear();
      if (!able || !samples) return;
      street = new THREE.WebGLRenderTarget(width, height, { type: THREE.HalfFloatType, samples });
      let w = width >> 1, h = height >> 1;
      if (deep && !refused) {
        street.depthTexture = new THREE.DepthTexture(width, height, THREE.UnsignedIntType);
        haze = [0, 1].map(() => new THREE.WebGLRenderTarget(w, h, { type: THREE.HalfFloatType, depthBuffer: false }));
      }
      for (let i = 0; i < DEPTH && Math.min(w, h) > 6; i++, w >>= 1, h >>= 1) steps.push(new THREE.WebGLRenderTarget(Math.max(1, w >> 1), Math.max(1, h >> 1), { type: THREE.HalfFloatType, depthBuffer: false }));
      last.uniforms.size.value.set(width, height);
    },
    draw(scene, camera, { time = 0, hurt = 0, through = false, light = null } = {}) {
      if (!street) {
        renderer.setRenderTarget(null);
        return renderer.render(scene, camera);
      }
      renderer.setRenderTarget(street);
      renderer.render(scene, camera);
      // some phones will not hand over how deep the picture is. Asked once, and then done without
      if (haze.length && !proven) {
        const sound = gl.checkFramebufferStatus(gl.FRAMEBUFFER) === gl.FRAMEBUFFER_COMPLETE;
        renderer.setRenderTarget(null);
        proven = true;
        if (!sound || gl.getError() !== gl.NO_ERROR) {
          refused = true;
          this.size(street.width, street.height, street.samples);
          return this.draw(scene, camera, { time, hurt, through });
        }
      }
      const { calls, triangles } = renderer.info.render, auto = renderer.autoClear;
      renderer.autoClear = false;
      let from = street;
      steps.forEach((to, i) => {
        const m = i ? down : first;
        m.uniforms.from.value = from.texture;
        m.uniforms.px.value.set(1 / from.width, 1 / from.height);
        draw(m, to);
        from = to;
      });
      for (let i = steps.length - 1; i > 0; i--) {
        up.uniforms.from.value = steps[i].texture;
        up.uniforms.px.value.set(1 / steps[i].width, 1 / steps[i].height);
        draw(up, steps[i - 1]);
      }
      const airy = haze.length > 0 && Boolean(light) && !through;
      if (airy) {
        const a = air.uniforms, p = camera.projectionMatrix.elements;
        a.depth.value = street.depthTexture;
        a.lens.value.set(p[0], p[5]);
        a.ends.value.set(camera.near, camera.far);
        a.px.value.set(2 / street.width, 2 / street.height);
        a.stand.value.copy(camera.matrixWorld);
        a.time.value = time;
        light(a, camera);
        draw(air, haze[0]);
        soften.uniforms.from.value = haze[0].texture;
        soften.uniforms.px.value.set(1 / haze[0].width, 1 / haze[0].height);
        draw(soften, haze[1]);
        last.uniforms.mist.value = haze[1].texture;
      }
      last.uniforms.airy.value = airy ? 1 : 0;
      last.uniforms.street.value = street.texture;
      last.uniforms.through.value = through ? 1 : 0;
      last.uniforms.glow.value = steps[0].texture;
      last.uniforms.exposure.value = renderer.toneMappingExposure;
      last.uniforms.time.value = time % 7;
      last.uniforms.hurt.value = hurt;
      draw(last, null);
      renderer.autoClear = auto;
      Object.assign(renderer.info.render, { calls, triangles });
    },
  };
}
