import assert from 'node:assert/strict';
import { existsSync, readFileSync } from 'node:fs';
import { join } from 'node:path';
import test from 'node:test';
import { DOG, FACES, FRAMES, PLAIN, PRODUCTS, SURVIVORS, skillsOf, turnedFace } from '../public/js/rules.js';
import { SIZES } from '../public/js/sizes.js';

const site = join(import.meta.dirname, '../public');

test('nobody can only be bought: every survivor and the dog can be earned, and each has a weakness', () => {
  for (const [id, one] of Object.entries({ ...SURVIVORS, sheru: DOG })) {
    assert.ok(Number.isInteger(one.dawns), id);
    if (id === 'neighbour') continue;
    assert.ok(one.dawns > 0 && PRODUCTS[id], id);
    if (id === 'sheru') continue;
    // which way is better, for each thing a survivor can be good at
    const better = { bites: -1, hush: -1, pace: 1, reload: -1, spare: 1, strike: 1, heal: 1, boards: 1, grenades: 1 };
    const signs = Object.keys(PLAIN).map((skill) => Math.sign(skillsOf(id)[skill] - PLAIN[skill]) * better[skill]);
    assert.ok(signs.includes(1) && signs.includes(-1), id);
  }
  assert.deepEqual(skillsOf('nobody'), PLAIN);
  assert.deepEqual(skillsOf('neighbour').bites, 1);
});

test('dearer survivors take longer to earn', () => {
  const line = Object.entries(SURVIVORS).filter(([id]) => PRODUCTS[id]).map(([id, one]) => [one.dawns, PRODUCTS[id].price]);
  for (let i = 1; i < line.length; i++) assert.ok(line[i][0] > line[i - 1][0] && line[i][1] >= line[i - 1][1]);
});

test('every face can be had somehow, and has a picture small enough for a list', () => {
  for (const [id, face] of Object.entries(FACES)) {
    assert.ok(PRODUCTS[id] || face.of || face.dawns, id);
    assert.ok(readFileSync(join(site, `img/faces/${id}.webp`)).length < 20000, id);
  }
  for (const [id, frame] of Object.entries(FRAMES)) assert.ok(PRODUCTS[id] || 'streak' in frame, id);
});

test('every survivor has a body, a turned body and hands', () => {
  for (const id of Object.keys(SURVIVORS)) {
    const files = id === 'neighbour' ? ['seven.bin', 'seven.webp', 'seven-n.webp', 'jogger.bin', 'jogger.webp'] : [`${id}.bin`, `${id}.webp`, `${id}-n.webp`, `${id}-dead.webp`];
    for (const file of [...files, `hands-${id}.webp`]) assert.ok(SIZES[file] && existsSync(join(site, 'models', file)), file);
  }
  assert.ok(SIZES['dog.bin'] && SIZES['dog.webp']);
});

test('a fallen player is shown turned, unless their face already is', () => {
  assert.equal(turnedFace('face-fire'), 'face-fire-dead');
  for (const id of ['face-fire-dead', 'face-sheru', 'face-brute', 'constructor']) assert.equal(turnedFace(id), id);
});
