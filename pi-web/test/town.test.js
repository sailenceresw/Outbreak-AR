import assert from 'node:assert/strict';
import test from 'node:test';
import { ground, isFree, strikeAt } from '../public/js/town.js';

test('a bullet stops at the ground, at a wall, or not at all', () => {
  const eye = { x: 0, y: 1.6, z: -10 };
  const down = strikeAt(eye, { x: 0, y: -1, z: 0 });
  assert.deepEqual([down.at.y, down.face.y], [ground(down.at), 1]);
  const wall = strikeAt(eye, { x: 0, y: 0, z: -1 });
  assert.ok(wall.face.z > 0.9 && !wall.low, 'the house over the road looks back at you');
  assert.ok(wall.at.z < -18 && wall.at.z > -21);
  assert.equal(strikeAt(eye, { x: 0, y: 1, z: 0 }), null);
});

test('a hole lies on the surface, with air in front of it', () => {
  for (let i = 0; i < 24; i++) {
    const turn = (i / 24) * Math.PI * 2, hit = strikeAt({ x: 1, y: 1.3, z: -11 }, { x: Math.sin(turn), y: -0.02, z: Math.cos(turn) });
    if (!hit || hit.face.y) continue;
    assert.ok(Math.abs(Math.hypot(hit.face.x, hit.face.z) - 1) < 1e-6);
    assert.ok(isFree({ x: hit.at.x + hit.face.x * 0.05, z: hit.at.z + hit.face.z * 0.05 }, 0.01), `direction ${i}`);
  }
});

test('the ground is as high as it was modelled, and walls are not ground', async () => {
  const { layGround, ground, underfoot } = await import('../public/js/town.js');
  const square = (y0, y1) => ({ position: [-2, y0, -6, 2, y1, -6, 2, y1, -4, -2, y0, -4], index: [0, 2, 1, 0, 3, 2] });
  layGround([square(0, 0.2), { position: [-2, 0, -5, 2, 0, -5, 2, 3, -5], index: [0, 1, 2] }]);
  assert.ok(Math.abs(ground({ x: 0, z: -5 }) - 0.1) < 0.01);
  assert.ok(Math.abs(ground({ x: 1, z: -5.1 }) - 0.15) < 0.01);
  assert.equal(ground({ x: 5, z: -10 }), 0, 'where nothing was modelled the old level holds');
  assert.equal(underfoot({ x: 5, z: -10 }), 'road');
});
