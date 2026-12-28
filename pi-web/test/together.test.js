import assert from 'node:assert/strict';
import test from 'node:test';
import { createApp } from '../server/app.js';
import { memoryStore } from '../server/store-memory.js';
import { DAY_MS, PIECES, TERMS_VERSION } from '../public/js/rules.js';
import { world } from './world.js';

const post = (w, path, body, token) => w.call('POST', path, body, token);
const yes = { version: TERMS_VERSION, adult: true, accept: true };

test('nobody plays with others before accepting the terms, all of them', async () => {
  const w = world(), ana = await w.join('ana');
  assert.equal((await post(w, 'online/join', {}, null)).status, 401);
  assert.equal((await post(w, 'online/join', {}, ana)).status, 403);
  for (const half of [{}, { ...yes, adult: false }, { ...yes, accept: undefined }, { ...yes, accept: 'true' }, { ...yes, version: 'old' }]) assert.equal((await post(w, 'terms', half, ana)).status, 400);
  assert.equal((await w.me(ana)).agreed, false);
  assert.equal((await post(w, 'terms', yes, ana)).json.tonight.me.agreed, true);
  assert.equal((await post(w, 'online/join', {}, ana)).status, 200);
  const kept = (await w.store.getPlayer('ana')).terms;
  assert.equal(kept.version, TERMS_VERSION);
  assert.ok(kept.at);
});

test('terms that have changed are asked for again', async () => {
  const w = world(), ana = await w.join('ana');
  await post(w, 'terms', yes, ana);
  const player = await w.store.getPlayer('ana');
  player.terms.version = '2020-01-01';
  await w.store.savePlayer(player);
  assert.equal((await post(w, 'online/join', {}, ana)).status, 403);
});

test('a Pi name goes out only with its owner’s yes, and the Pi id never does', async () => {
  const w = world(), ana = await w.join('ana');
  await post(w, 'terms', yes, ana);
  const first = (await post(w, 'online/join', {}, ana)).json;
  assert.equal(first.name, 'A pioneer');
  assert.ok(!JSON.stringify({ ...first, visit: null }).includes('ana'));
  await post(w, 'settings', { hidden: false }, ana);
  assert.equal((await post(w, 'online/join', {}, ana)).json.name, 'ana');
});

test('everybody meets on the open street; a friend’s street is for friends', async () => {
  const w = world(), [ana, ben, cy] = [await w.join('ana'), await w.join('ben'), await w.join('cy')];
  for (const t of [ana, ben, cy]) await post(w, 'terms', yes, t);
  const room = async (t, code) => (await post(w, 'online/join', { code }, t)).json.room;
  assert.equal(await room(ana), await room(ben));
  const { code } = await w.me(ana);
  await post(w, 'friend/join', { code }, ben);
  assert.equal(await room(ana, code), await room(ben, code));
  assert.notEqual(await room(ana, code), await room(ana));
  assert.equal((await post(w, 'online/join', { code }, cy)).status, 403);
  assert.equal((await post(w, 'online/join', { code: { a: 1 } }, cy)).status, 403);
});

test('a whole round gives one piece a night, and three make an antidote', async () => {
  const w = world(), ana = await w.join('ana'), before = (await w.me(ana)).antidotes;
  await post(w, 'terms', yes, ana);
  let token = ana;
  for (let night = 1; night <= PIECES; night++) {
    const { visit } = (await post(w, 'online/join', {}, token)).json;
    assert.equal((await post(w, 'online/done', { visit }, token)).status, 422, 'too soon');
    w.wait(150000);
    assert.equal((await post(w, 'online/done', { visit }, token)).json.piece, true);
    assert.equal((await post(w, 'online/done', { visit }, token)).json.piece, undefined, 'once a night');
    assert.equal((await w.me(token)).pieces, night % PIECES);
    if (night < PIECES) {
      w.wait(DAY_MS);
      token = await w.join('ana');
    }
  }
  assert.equal((await w.me(token)).antidotes, before + 1);
});

test('a visit belongs to whoever began it', async () => {
  const w = world(), [ana, ben] = [await w.join('ana'), await w.join('ben')];
  await post(w, 'terms', yes, ana);
  const { visit } = (await post(w, 'online/join', {}, ana)).json;
  w.wait(150000);
  assert.equal((await post(w, 'online/done', { visit }, ben)).status, 400);
  assert.equal((await post(w, 'online/done', { visit: 'made up' }, ana)).status, 400);
});

test('without its key online play says it is off', async () => {
  const handle = createApp({ store: memoryStore(), pi: { me: async () => ({ uid: 'ana', username: 'ana' }) }, secret: 'a-test-secret-of-some-length' });
  const { token } = (await handle({ method: 'POST', path: 'login', body: { accessToken: 'x' } })).json;
  await handle({ method: 'POST', path: 'terms', body: yes, token });
  assert.equal((await handle({ method: 'POST', path: 'online/join', body: {}, token })).status, 503);
});
