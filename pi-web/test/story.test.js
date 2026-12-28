import assert from 'node:assert/strict';
import { existsSync } from 'node:fs';
import { join } from 'node:path';
import test from 'node:test';
import { SAID } from '../public/js/said.js';
import { BEAT_COUNT, CHAPTERS, ENDING_NAMES, PLACES, TALES, advance, advanceTale, beatFor, everyLine, finished, newStory, nextFor, readStory, taleFor, talesOf, waiting } from '../public/js/story.js';
import { ARRIVE, ARRIVE_NORTH, DOORS, LOOT, LOOT_NORTH, OUTSIDE, clear, isFree, slide } from '../public/js/town.js';

// plays the whole story with these answers, one chapter a night
function tell(answers) {
  let story = newStory(), ending = null, night = 1;
  const asked = [];
  while (!finished(story)) {
    if (waiting(story, night)) {
      assert.equal(beatFor(story, night), null);
      night++;
    }
    const beat = beatFor(story, night);
    assert.ok(beat.goal && beat.take && beat.at && beat.call.length && beat.found.length);
    for (const line of [...beat.call, ...beat.found]) assert.ok(line.black || (line.length === 2 && line[1].length > 2));
    let choice = null;
    if (beat.choice) {
      asked.push(beat.choice.id);
      choice = answers[beat.choice.id];
    }
    ({ story, ending } = advance(story, choice, night));
  }
  return { story, ending, night, asked };
}

test('every way through the story ends, and every ending can be reached', () => {
  const ids = tell({}).asked, found = new Set();
  for (let bits = 0; bits < 2 ** ids.length; bits++) {
    const { ending, night } = tell(Object.fromEntries(ids.map((id, i) => [id, bits & (1 << i) ? 'yes' : 'no'])));
    assert.equal(night, CHAPTERS.length);
    assert.equal(ending.lines.length, 3);
    found.add(ending.name);
  }
  assert.deepEqual([...found].sort(), [...ENDING_NAMES].sort());
});

test('a damaged save starts again, a good one is kept', () => {
  for (const bad of [null, '', '{', '{"beat":99,"chosen":{}}', '{"beat":-1,"chosen":{}}', '{"beat":2}', '[]', 'null']) assert.deepEqual(readStory(bad), newStory());
  const good = { beat: BEAT_COUNT, chosen: { blood: 'yes' }, night: 5, endings: ['The Donor'] };
  assert.deepEqual(readStory(JSON.stringify(good)), good);
});

test('everything in the street can be walked to from the door', () => {
  const key = (x, z) => `${Math.round(x * 4)},${Math.round(z * 4)}`, seen = new Set([key(0, -2.5)]), next = [[0, -2.5]];
  while (next.length) {
    const [x, z] = next.pop();
    for (const [a, b] of [[x + 0.25, z], [x - 0.25, z], [x, z + 0.25], [x, z - 0.25]]) {
      if (seen.has(key(a, b)) || !isFree({ x: a, z: b })) continue;
      seen.add(key(a, b));
      next.push([a, b]);
    }
  }
  const reached = [...seen].map((k) => k.split(',').map((n) => n / 4));
  for (const at of [...Object.values(PLACES), ...LOOT, ...ARRIVE, ...LOOT_NORTH, ...ARRIVE_NORTH, ...DOORS]) assert.ok(reached.some(([x, z]) => Math.hypot(x - at.x, z - at.z) < 0.6), JSON.stringify(at));
});

test('walls stop feet and eyes, and nobody leaves the street', () => {
  assert.equal(clear({ x: -10.5, z: 2 }, { x: -16, z: 2 }), false);
  assert.equal(clear({ x: 0, z: -4 }, { x: 0, z: -12 }), true);
  const p = slide({ x: 900, z: -900 }, 0.3);
  assert.ok(p.x < 35 && p.z > -57);
  // the first street has no way out at its ends, only through the lanes behind the houses
  assert.ok(slide({ x: 25.5, z: -11 }, 0.3).x < 24 && slide({ x: -25, z: -11 }, 0.3).x > -23.6);
  assert.equal(isFree({ x: 30, z: -37 }), true);
  for (const [name, x, z] of OUTSIDE) assert.ok(Math.hypot(slide({ x, z }, 0.3).x - x, slide({ x, z }, 0.3).z - z) < 1.2, `${name} can be reached`);
});

test('every line of the story has a voice', () => {
  for (const [who, words] of everyLine()) {
    const name = SAID[`${who}|${words}`];
    assert.ok(name, words);
    assert.ok(existsSync(join(import.meta.dirname, `../public/voice/${name}.mp3`)), name);
  }
});

test('one tale a night, only when the main story rests, and all of them can be heard', () => {
  let story = newStory(), night = 1;
  assert.equal(taleFor(story, night), null);
  while (beatFor(story, night)) ({ story } = advance(story, 'yes', night));
  const heard = [];
  for (; night <= TALES.length; night++) {
    while (beatFor(story, night)) ({ story } = advance(story, 'no', night));
    for (let i = 0; i < 3; i++) {
      const beat = nextFor(story, night);
      assert.ok(beat.tale && beat.goal && beat.take && beat.at && beat.call.length && beat.found.length);
      assert.equal(beat.opens, i === 0);
      if (i === 0) heard.push(beat.title);
      ({ story } = advanceTale(story, beat.choice ? 'yes' : null, night));
    }
    assert.equal(taleFor(story, night), null, 'the next one waits for tomorrow');
  }
  assert.deepEqual(heard, TALES.map((t) => t.name));
  assert.equal(Object.keys(talesOf(story).chosen).length, TALES.length);
  assert.deepEqual(readStory(JSON.stringify(story)), story);
  assert.equal(readStory('{"beat":2,"chosen":{},"tales":{"at":77}}').tales, undefined);
});
