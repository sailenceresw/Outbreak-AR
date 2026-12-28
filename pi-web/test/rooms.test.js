import assert from 'node:assert/strict';
import test from 'node:test';
import { ROOMS } from '../public/js/rooms.js';
import { DOORS, enterRoom, isFree, slide } from '../public/js/town.js';

// walks in small steps over the floor, the way feet do, and returns every place that can be stood on
function walkable(from, half) {
  const seen = new Set(), queue = [from], step = 0.2, key = (x, z) => `${Math.round(x / step)},${Math.round(z / step)}`;
  while (queue.length) {
    const [x, z] = queue.pop();
    if (seen.has(key(x, z)) || Math.abs(x) > half[0] || Math.abs(z) > half[1] || !isFree({ x, z })) continue;
    seen.add(key(x, z));
    queue.push([x + step, z], [x - step, z], [x, z + step], [x, z - step]);
  }
  return [...seen].map((k) => k.split(',').map((n) => n * step));
}

test('from the front door every thing in a room can be reached and searched', () => {
  for (const [name, room] of Object.entries(ROOMS)) {
    enterRoom(room);
    const floor = walkable([0, Math.round((room.deep / 2 - 0.75) * 5) / 5], [room.wide / 2, room.deep / 2]);
    assert.ok(floor.length > 200, `${name}: only ${floor.length} steps of floor`);
    for (const [label, x, z] of room.search) assert.ok(floor.some(([a, b]) => Math.hypot(a - x, b - z) < 1.1), `${name}: ${label}`);
    for (const [x, z] of room.spawn) assert.ok(floor.some(([a, b]) => Math.hypot(a - x, b - z) < 0.6), `${name}: spawn ${x},${z}`);
    enterRoom(null);
  }
});

test('every door that opens can be walked up to, and leads to a room', () => {
  for (const door of DOORS) {
    assert.ok(ROOMS[door.room]);
    const at = slide({ x: door.x, z: door.z }, 0.3);
    assert.ok(Math.hypot(at.x - door.x, at.z - door.z) < 0.9, `${door.x},${door.z}`);
  }
});
