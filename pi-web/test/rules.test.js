import assert from 'node:assert/strict';
import test from 'node:test';
import { HOURS, KNOCK_AFTER, NIGHT_ONE, buildNight, buildVisitors, nextNightAt, nightNumber, scoreOf, whyImpossible } from '../public/js/rules.js';

const whole = (night) => {
  const kills = {};
  for (const dead of buildNight(night).hours.flat()) kills[dead.kind] = (kills[dead.kind] || 0) + 1;
  return { hour: HOURS, survived: true, health: 60, knocks: 3, heads: 10, kills };
};

test('nights change at midnight UTC and start at one', () => {
  assert.equal(nightNumber(NIGHT_ONE), 1);
  assert.equal(nightNumber(NIGHT_ONE + 86399999), 1);
  assert.equal(nightNumber(NIGHT_ONE + 86400000), 2);
  assert.equal(nextNightAt(NIGHT_ONE + 5), NIGHT_ONE + 86400000);
});

test('everybody gets the same night, and tomorrow is different', () => {
  assert.deepEqual(buildNight(4), buildNight(4));
  assert.notDeepEqual(buildNight(4), buildNight(5));
});

test('every night climbs, and stays inside the street', () => {
  for (let night = 1; night < 200; night++) {
    const { hours } = buildNight(night);
    assert.equal(hours.length, HOURS);
    for (let i = 1; i < HOURS; i++) assert.ok(hours[i].length > hours[i - 1].length);
    assert.ok(hours[0].every((dead) => dead.kind === 'walker'));
    assert.ok(hours[4].some((dead) => dead.kind === 'brute'));
    assert.equal(hours[4].at(-1).kind, 'boss');
    assert.equal(hours.flat().filter((dead) => dead.kind === 'boss').length, 1);
    assert.ok(hours.flat().every((dead) => Math.abs(dead.angle) < 1.05 && dead.at < 28));
  }
});

test('visitors: always one living and one dead, and the dead always give themselves away', () => {
  for (let seed = 0; seed < 3000; seed++) {
    const visitors = buildVisitors(seed);
    assert.equal(visitors.length, KNOCK_AFTER.length);
    assert.ok(visitors.some((v) => v.alive) && visitors.some((v) => !v.alive));
    for (const v of visitors) assert.equal(v.alive, v.knocks === 3 && v.breath);
    // the first dead visitor miscounts, which teaches the rule
    assert.notEqual(visitors.find((v) => !v.alive).knocks, 3);
  }
});

test('an honest night passes and its score adds up', () => {
  assert.equal(whyImpossible(whole(3), 3, 240), null);
  assert.equal(scoreOf({ hour: 5, survived: true, health: 50, knocks: 1, heads: 2, kills: { walker: 3, brute: 1 } }), 30 + 40 + 10 + 100 + 250 + 300 + 100);
});

test('made-up nights are refused', () => {
  const bad = [
    [{ kills: { ...whole(3).kills, brute: 9 } }, 240], [{ heads: 9999 }, 240], [{ knocks: 4 }, 240], [{ health: 101 }, 240],
    [{ hour: 6 }, 240], [{ hour: 2 }, 240], [{ kills: null }, 240], [{ kills: { walker: 1.5 } }, 240], [{ health: -1 }, 240], [{}, 20],
  ];
  for (const [change, seconds] of bad) assert.ok(whyImpossible({ ...whole(3), ...change }, 3, seconds), JSON.stringify(change));
  assert.ok(whyImpossible(null, 3, 240));
});
