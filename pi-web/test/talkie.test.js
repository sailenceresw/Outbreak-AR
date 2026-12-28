import assert from 'node:assert/strict';
import test from 'node:test';
import { Face, MOODS, SOUNDS, moodOf } from '../public/js/face.js';
import { LIPS } from '../public/js/lips.js';
import { REACH, turnTo } from '../public/js/radar.js';
import { SAID } from '../public/js/said.js';
import { CUTS } from '../public/js/scenes.js';
import { PLACES, TALES, advance, beatFor, everyLine, newStory, waiting } from '../public/js/story.js';
import { actors, direct } from '../public/js/talkie.js';

// every piece of the story, as it is staged
function pieces() {
  const all = TALES.flatMap((t) => t.beats.map((b) => ({ ...b, at: PLACES[b.place] })));
  let story = newStory();
  for (let night = 1; ; night++) {
    for (let beat = beatFor(story, night); beat; beat = beatFor(story, night)) {
      all.push(beat);
      ({ story } = advance(story, 'yes', night));
    }
    if (!waiting(story, night)) return all;
  }
}
const people = new Set(['mira', 'suraj', 'asha', 'town1', 'town2', 'town4', 'dinesh', 'karki', 'seven', 'jogger', 'girl', 'neighbour', 'shopkeeper', 'student']);
const real = (list) => list.every((v) => Number.isFinite(v));

test('every line of the story can be filmed, with or without you in the picture', () => {
  let count = 0;
  for (const beat of pieces()) for (const you of ['seven', null]) {
    const me = { x: beat.at.x + 0.3, z: beat.at.z + 1.2 }, person = beat.who ? { who: beat.who, name: beat.name || (beat.who === 'dinesh' ? 'Dinesh' : 'Kamala'), x: beat.at.x, z: beat.at.z } : null;
    const thing = beat.thing && !person ? { x: beat.at.x, y: 0.9, z: beat.at.z } : null;
    const plan = [...direct(beat.call.map((l) => l.line || l), { you, me: { x: 0, z: -2.5 }, goal: beat.at }), ...direct(beat.found, { you, me, person, thing }), ...Object.values(beat.choice?.after || {}).flatMap((lines) => direct(lines, { you, me, person }))];
    for (const take of plan) {
      if (take.black) continue;
      assert.ok(take.shots.length, take.words);
      for (const shot of take.shots) {
        count++;
        assert.ok(['street', 'home', 'store', 'ward', 'lab'].includes(shot.place), shot.place);
        assert.ok(real([...shot.from, ...(shot.to || []), ...shot.look, shot.fov, ...shot.light[2]]), take.words);
        assert.ok(Math.hypot(...shot.from.map((v, i) => v - shot.look[i])) > 0.3, 'the camera is not inside what it looks at');
      }
    }
    for (const who of actors(plan)) assert.ok(people.has(who), who);
    if (!you) assert.ok(!actors(plan).includes('you'));
  }
  assert.ok(count > 200);
});

test('whoever speaks is seen speaking', () => {
  const [take] = direct([['Mira', 'You picked up! How’s the night shift?']], { you: 'seven', me: { x: 0, z: -2.5 } });
  assert.equal(take.far, true);
  assert.deepEqual(take.shots[0].cast.filter(([, part]) => part.talks).map(([who]) => who), ['mira']);
  const [near] = direct([['Kamala', 'They got Hari.']], { you: 'seven', me: { x: -9.5, z: 1 }, person: { who: 'town1', name: 'Kamala', x: -9.6, z: 2.6 } });
  assert.equal(near.far, false);
  assert.ok(near.shots[0].cast.some(([who, part]) => who === 'town1' && part.talks));
});

test('pictures of their own belong to lines that are still in the story', () => {
  const said = new Set(everyLine().flat());
  for (const words of Object.keys(CUTS)) assert.ok(said.has(words), words);
});

test('there are lips for every voice that has a face, in shapes a face can make', () => {
  for (const [line, name] of Object.entries(SAID)) {
    if (line.startsWith('|')) continue;
    assert.ok(LIPS[name]?.length > 5, line);
    for (const c of LIPS[name]) assert.ok(SOUNDS[c], c);
  }
});

test('a face opens for a vowel, closes for a P, blinks, and settles', () => {
  let shapes = {};
  const body = { shapes: (now) => { shapes = { ...now }; }, bend() {} }, face = new Face(body, () => 0.5);
  const run = (sound, seconds) => { for (let i = 0; i < seconds * 60; i++) face.tick(1 / 60, sound, 1); };
  run('a', 0.3);
  assert.ok(shapes.aa > 0.7);
  run('P', 0.15);
  assert.ok(shapes.PP > 0.8 && shapes.aa < 0.2);
  let shut = 0;
  for (let i = 0; i < 600; i++) { face.tick(1 / 60); shut = Math.max(shut, shapes.blink); }
  assert.ok(shut > 0.9);
  assert.ok(shapes.aa < 0.01 && shapes.PP < 0.01);
  assert.ok(MOODS[moodOf('They died.')] && moodOf('Come closer') === 'plain');
});

test('the radar turns with you', () => {
  const me = { x: 3, z: -5 }, close = (a, b) => Math.abs(a.x - b.x) < 1e-9 && Math.abs(a.y - b.y) < 1e-9;
  assert.ok(close(turnTo(me, 0, { x: 3, z: -9 }), { x: 0, y: -4 }), 'ahead is up');
  assert.ok(close(turnTo(me, 0, { x: 7, z: -5 }), { x: 4, y: 0 }), 'right is right');
  assert.ok(close(turnTo(me, Math.PI / 2, { x: -1, z: -5 }), { x: 0, y: -4 }), 'after a quarter turn left, west is up');
  assert.ok(REACH > 12);
});
