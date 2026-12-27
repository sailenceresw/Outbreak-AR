import assert from 'node:assert/strict';
import test from 'node:test';
import { ENDS, LEFT, NEED, bite, endOf, fade, newSelf, readEnds, remember, sees, shot, slips } from '../public/js/afterwards.js';
import { isFree } from '../public/js/town.js';

test('all four endings can be reached, and only by what they say', () => {
  const careful = newSelf();
  for (let i = 0; i < NEED; i++) fade(remember(careful), 30);
  assert.equal(slips(careful), 0, 'three memories make a steady hand');
  assert.equal(endOf(careful, 3), 'heard');
  for (const wrong of [1, 2, 4, 7]) assert.equal(endOf(careful, wrong), 'count');
  const hunted = newSelf();
  for (let i = 0; i < 9; i++) shot(hunted, 6);
  assert.equal(endOf(hunted), 'shot');
  const lost = newSelf();
  fade(lost, 600);
  assert.equal(endOf(lost), 'them');
  assert.equal(endOf(newSelf()), null);
});

test('a walk is long enough to finish and too short to dawdle', () => {
  const idle = newSelf();
  let seconds = 0;
  while (idle.mind > 0) { fade(idle, 1); seconds++; }
  assert.ok(seconds > 150 && seconds < 240, String(seconds));
});

test('biting mends the body and loosens the hand', () => {
  const self = shot(shot(newSelf(), 2), 2);
  bite(bite(self));
  assert.equal(self.body, 1);
  assert.ok(slips(self) >= 0.7);
});

test('a torch sees what is in front of it, near and in the open', () => {
  assert.ok(sees({ away: 5, off: 0.2, open: true }));
  for (const hidden of [{ away: 5, off: 0.2, open: false }, { away: 5, off: 1, open: true }, { away: 9, off: 0, open: true }, { away: 1.4, off: 2.6, open: true }]) assert.equal(sees(hidden), false);
});

test('everything left behind lies where feet can go, and a damaged save starts again', () => {
  for (const thing of LEFT) assert.ok(isFree(thing), thing.id);
  assert.deepEqual(readEnds('["heard","heard","nonsense","constructor"]'), ['heard']);
  for (const bad of [null, '{', '{}', '7']) assert.deepEqual(readEnds(bad), []);
  assert.ok(Object.values(ENDS).every((e) => e.lines.length === 3));
});
