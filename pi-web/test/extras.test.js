import assert from 'node:assert/strict';
import test from 'node:test';
import { KEEPSAKES, MEDALS, SUPPLIES, TORCHES, TWISTS, addKeepsake, addNight, finds, goalsFor, newFacts, newKit, readRecord, searchResult, take, twistOf } from '../public/js/extras.js';

const night = (more) => ({ hour: 1, survived: false, health: 0, knocks: 0, heads: 0, kills: {}, ...more });

test('everybody is offered the same three finds, never one they already carry', () => {
  for (let n = 1; n < 60; n++) {
    for (let hour = 0; hour < 5; hour++) {
      const offered = finds(n, hour, [], false);
      assert.deepEqual(offered, finds(n, hour, [], false));
      assert.equal(new Set(offered).size, 3);
      const later = finds(n, hour, ['magazine', 'hands', 'hollow', 'wire', 'nerve'], true);
      assert.deepEqual([...later].sort(), ['boards', 'grenades', 'rounds']);
      assert.ok(finds(n, hour, [], false, true).includes('rounds'));
    }
  }
});

test('health is not offered to somebody who is not hurt', () => {
  for (let n = 1; n < 40; n++) assert.ok(!finds(n, 1, [], true).includes('dressing'));
});

test('supplies change the kit and are remembered', () => {
  const kit = newKit();
  for (const id of Object.keys(SUPPLIES)) take(kit, id);
  assert.deepEqual(kit.taken, Object.keys(SUPPLIES));
  assert.equal(kit.magazine, 18);
  assert.equal(kit.boards, 3);
  assert.equal(kit.pace, 0.8);
});

test('five nights in a row have five different twists', () => {
  for (let round = 0; round < 12; round++) assert.equal(new Set([1, 2, 3, 4, 5].map((n) => twistOf(round * 5 + n).id)).size, TWISTS.length);
  assert.equal(twistOf(1).id, 'plain');
  assert.ok(twistOf(-3).id);
});

test('a night adds its goals once, however often it is played', () => {
  const best = night({ hour: 5, survived: true, health: 100, knocks: 3, heads: 40, kills: { walker: 40, boss: 1 } });
  const facts = { ...newFacts(), shots: 50, hits: 50, chain: 12, blast: 4 };
  const first = addNight(readRecord(null), 3, best, facts);
  assert.deepEqual(first.goals.map((g) => g.id), goalsFor(3).map((g) => g.id));
  const again = addNight(first.record, 3, best, facts);
  assert.equal(again.goals.length, 0);
  assert.equal(again.record.goals, 3);
  assert.equal(addNight(again.record, 4, best, facts).goals.length, 3);
  assert.ok(first.medals.some((m) => m.id === 'boss'));
  assert.ok(!again.medals.some((m) => m.id === 'boss'));
});

test('a poor night meets no hard goal', () => {
  for (let n = 1; n < 30; n++) assert.equal(addNight(readRecord(null), n, night({ hour: 0 }), { ...newFacts(), shots: 3, bitten: 2 }).goals.length, 0);
});

test('a damaged record starts again instead of failing', () => {
  for (const text of [null, '', '{', '7', '{"kills":"many","met":4,"medals":[1,"dawn"]}']) {
    const record = readRecord(text);
    assert.equal(record.kills, 0);
    assert.ok(Array.isArray(record.met));
  }
  assert.deepEqual(readRecord('{"medals":[1,"dawn"]}').medals, ['dawn']);
});

test('every torch can be earned', () => {
  for (const torch of Object.values(TORCHES)) assert.ok(torch.medals <= MEDALS.length);
});

test('a search finds each keepsake once, and boards only when there is a door to mend', () => {
  let found = [];
  for (let i = 0; i < 400; i++) {
    const what = searchResult((i * 0.61803) % 1, found, false);
    assert.notEqual(what.kind, 'boards');
    if (what.kind === 'keepsake') { assert.ok(!found.includes(what.keepsake.id)); found = [...found, what.keepsake.id]; }
  }
  assert.equal(found.length, KEEPSAKES.length);
  assert.ok([...Array(100).keys()].some((i) => searchResult(i / 100, found, true).kind === 'boards'));
});

test('keepsakes are kept once and earn a medal', () => {
  let record = readRecord(null), medals = [];
  for (const k of KEEPSAKES.slice(0, 8)) ({ record, medals } = addKeepsake(record, k.id));
  assert.ok(medals.some((m) => m.id === 'keeps'));
  assert.equal(addKeepsake(record, KEEPSAKES[0].id).record.keeps.length, 8);
  assert.equal(addKeepsake(record, 'nonsense').record.keeps.length, 8);
});
