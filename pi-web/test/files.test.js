import assert from 'node:assert/strict';
import { readFileSync, readdirSync } from 'node:fs';
import { join } from 'node:path';
import test from 'node:test';
import { gunzipSync, gzipSync } from 'node:zlib';
import { inflate } from '../public/js/inflate.js';
import { SIZES } from '../public/js/sizes.js';

const models = join(import.meta.dirname, '../public/models');

test('the size list matches the files, so the loading bar ends at 100%', () => {
  const real = Object.fromEntries(readdirSync(models).sort().map((name) => [name, readFileSync(join(models, name)).length]));
  assert.deepEqual(SIZES, real);
});

test('every model unpacks to exactly what was packed', () => {
  for (const name of readdirSync(models).filter((n) => n.endsWith('.bin'))) {
    const packed = readFileSync(join(models, name));
    assert.ok(Buffer.from(inflate(packed)).equals(gunzipSync(packed)), name);
  }
});

test('unpacks stored, fixed and empty blocks, passes plain files through and refuses damaged ones', () => {
  const noise = Buffer.from(Array.from({ length: 70000 }, (_, i) => (i * 7919 + (i >> 3) * 104729) & 255));
  for (const data of [Buffer.alloc(0), Buffer.from('knock knock knock'), noise]) {
    for (const options of [{ level: 0 }, { level: 9 }, { strategy: 4 }]) assert.ok(Buffer.from(inflate(gzipSync(data, options))).equals(data));
  }
  assert.equal(inflate(noise), noise);
  const cut = gzipSync(noise, { level: 9 });
  assert.throws(() => inflate(Buffer.concat([cut.subarray(0, cut.length >> 1), cut.subarray(-4)])));
});
