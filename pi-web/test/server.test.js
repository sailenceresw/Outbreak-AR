import assert from 'node:assert/strict';
import test from 'node:test';
import { createApp } from '../server/app.js';
import { memoryStore } from '../server/store-memory.js';
import { DAY_MS, GUNS, NIGHT_ONE, PRODUCTS, apart, buildNight, keeps } from '../public/js/rules.js';

// a small world: a clock we can move, and a Pi that remembers payments
function world() {
  let time = NIGHT_ONE + 1000;
  const store = memoryStore();
  const payments = {};
  const pi = {
    calls: [],
    async me(token) { return token.startsWith('ok-') ? { uid: token.slice(3), username: token.slice(3) } : null; },
    async getPayment(id) { return structuredClone(payments[id]); },
    async approve(id) { pi.calls.push(`approve ${id}`); payments[id].status.developer_approved = true; return payments[id]; },
    async complete(id, txid) {
      pi.calls.push(`complete ${id}`);
      payments[id].transaction = { txid };
      payments[id].status.transaction_verified = txid !== 'fake';
      payments[id].status.developer_completed = txid !== 'fake';
      return structuredClone(payments[id]);
    },
    async adStatus(id) { return { mediator_ack_status: id === 'seen' ? 'granted' : null }; },
  };
  const handle = createApp({ store, pi, secret: 'a-test-secret-of-some-length', now: () => time });
  const w = {
    store, pi, payments,
    wait(ms) { time += ms; },
    call: (method, path, body, token) => handle({ method, path, body, token }),
    async join(name) { return (await w.call('POST', 'login', { accessToken: `ok-${name}` })).json.token; },
    async night(token, { lives = true, words = 1 } = {}) {
      const { run, night } = (await w.call('POST', 'run/start', {}, token)).json;
      w.wait(200000);
      const kills = {};
      if (lives) for (const dead of buildNight(night).hours.flat()) kills[dead.kind] = (kills[dead.kind] || 0) + 1;
      const result = { hour: lives ? 5 : 1, survived: lives, health: lives ? 40 : 0, knocks: 1, heads: 0, kills };
      return w.call('POST', 'run/finish', { run, result, words }, token);
    },
    async me(token) { return (await w.call('GET', 'tonight', {}, token)).json.me; },
    pay(id, uid, product, amount, target) {
      payments[id] = { identifier: id, user_uid: uid, amount, direction: 'user_to_app', metadata: { product, target }, status: {}, transaction: null };
    },
  };
  return w;
}

test('only Pi decides who you are', async () => {
  const w = world();
  assert.equal((await w.call('POST', 'login', { accessToken: 'forged' })).status, 401);
  assert.equal((await w.call('POST', 'cure', { id: 'x' })).status, 401);
  assert.equal((await w.call('GET', 'tonight', {}, 'not.a-ticket')).status, 401);
  assert.equal((await w.me(await w.join('ana'))).name, 'ana');
});

test('a guest can look and practise but is never counted', async () => {
  const w = world();
  assert.equal((await w.call('GET', 'tonight')).json.me, null);
  const start = (await w.call('POST', 'run/start')).json;
  assert.equal(start.run, null);
  assert.equal(start.counts, false);
});

test('surviving builds a streak, and every third night brings an antidote', async () => {
  const w = world();
  for (let night = 1; night <= 3; night++) {
    const ana = await w.join('ana');
    const { json } = await w.night(ana);
    assert.equal(json.tonight.me.streak, night);
    assert.equal(json.gifts.antidote, night === 3);
    w.wait(DAY_MS - 200000);
  }
  let ana = await w.join('ana');
  assert.deepEqual([(await w.me(ana)).streak, (await w.me(ana)).antidotes], [3, 2]);
  w.wait(DAY_MS);
  ana = await w.join('ana');
  assert.equal((await w.me(ana)).streak, 0, 'a missed night ends it');
});

test('one night counts once', async () => {
  const w = world();
  const ana = await w.join('ana');
  assert.equal((await w.night(ana)).status, 200);
  assert.equal((await w.me(ana)).counts, false);
  assert.equal((await w.call('POST', 'run/start', {}, ana)).json.run, null);
});

test('one run cannot be handed in twice, or by somebody else', async () => {
  const w = world();
  const [ana, ben] = [await w.join('ana'), await w.join('ben')];
  const { run } = (await w.call('POST', 'run/start', {}, ana)).json;
  w.wait(60000);
  const result = { hour: 1, survived: false, health: 0, knocks: 0, heads: 0, kills: { walker: 3 } };
  assert.equal((await w.call('POST', 'run/finish', { run, result }, ben)).status, 400);
  assert.equal((await w.call('POST', 'run/finish', { run, result }, ana)).status, 200);
  assert.equal((await w.call('POST', 'run/finish', { run, result }, ana)).status, 409);
});

test('quitting to escape a bad night runs out', async () => {
  const w = world();
  const ana = await w.join('ana');
  const starts = [];
  for (let i = 0; i < 4; i++) starts.push((await w.call('POST', 'run/start', {}, ana)).json.counts);
  assert.deepEqual(starts, [true, true, true, false]);
});

test('a run finished just after midnight counts for its own night only', async () => {
  const w = world();
  const ana = await w.join('ana');
  w.wait(DAY_MS - 100000);
  const { json, status } = await w.night(await w.join('ana'));
  assert.equal(status, 200);
  assert.equal(json.tonight.night, 2);
  assert.equal(json.tonight.me.streak, 1);
  assert.equal(json.tonight.me.counts, true, 'the new night is still to play');
  assert.ok(ana);
});

test('the fallen walk other games until someone cures them, and get the night back', async () => {
  const w = world();
  const [ana, ben] = [await w.join('ana'), await w.join('ben')];
  await w.call('POST', 'settings', { hidden: false }, ana);
  await w.night(ana, { lives: false, words: 2 });
  const [row] = (await w.call('GET', 'tonight', {}, ben)).json.fallen;
  assert.deepEqual([row.name, row.words, row.mine], ['ana', 'Tell them I nearly made it.', false]);
  assert.equal((await w.me(ana)).fallen, true);
  const cured = await w.call('POST', 'cure', { id: row.id }, ben);
  assert.equal(cured.json.cured, 'ana');
  assert.deepEqual([cured.json.tonight.me.antidotes, cured.json.tonight.me.cured], [0, 1]);
  const back = await w.me(ana);
  assert.deepEqual([back.fallen, back.counts, back.savedBy], [false, true, 'A pioneer'], 'ben has not agreed to be named');
  assert.equal((await w.night(ana)).json.tonight.me.streak, 1);
});

test('two people curing at once: one antidote is used, the other comes back', async () => {
  const w = world();
  const [ana, ben, cat] = [await w.join('ana'), await w.join('ben'), await w.join('cat')];
  await w.night(ana, { lives: false });
  const [{ id }] = (await w.call('GET', 'tonight')).json.fallen;
  const answers = await Promise.all([w.call('POST', 'cure', { id }, ben), w.call('POST', 'cure', { id }, cat)]);
  assert.deepEqual(answers.map((a) => a.status).sort(), [200, 409]);
  assert.equal((await w.me(ben)).antidotes + (await w.me(cat)).antidotes, 1);
});

test('double-tapping cure never spends below zero', async () => {
  const w = world();
  const [ana, ben, cat] = [await w.join('ana'), await w.join('ben'), await w.join('cat')];
  await w.night(ana, { lives: false });
  await w.night(ben, { lives: false });
  const rows = (await w.call('GET', 'tonight')).json.fallen;
  const answers = await Promise.all(rows.map((row) => w.call('POST', 'cure', { id: row.id }, cat)));
  assert.deepEqual(answers.map((a) => a.status).sort(), [200, 402]);
  assert.equal((await w.me(cat)).antidotes, 0);
});

test('a paid antidote cures its target; paying twice for one delivery is impossible', async () => {
  const w = world();
  const [ana, ben] = [await w.join('ana'), await w.join('ben')];
  await w.call('POST', 'settings', { hidden: false }, ana);
  await w.night(ana, { lives: false });
  const [{ id }] = (await w.call('GET', 'tonight')).json.fallen;
  w.pay('p1', 'ben', 'antidote', 1, id);
  assert.equal((await w.call('POST', 'pay/approve', { paymentId: 'p1' }, ben)).status, 200);
  const done = await w.call('POST', 'pay/complete', { paymentId: 'p1', txid: 'tx1' }, ben);
  assert.equal(done.json.cured, 'ana');
  assert.equal(done.json.tonight.me.antidotes, 1, 'the free one is untouched');
  const again = await w.call('POST', 'pay/complete', { paymentId: 'p1', txid: 'tx1' }, ben);
  assert.equal(again.json.tonight.me.antidotes, 1);
  assert.equal(w.pi.calls.filter((c) => c === 'complete p1').length, 1);
});

test('if the target was already cured, the buyer keeps the antidote', async () => {
  const w = world();
  const [ana, ben, cat] = [await w.join('ana'), await w.join('ben'), await w.join('cat')];
  await w.night(ana, { lives: false });
  const [{ id }] = (await w.call('GET', 'tonight')).json.fallen;
  await w.call('POST', 'cure', { id }, cat);
  w.pay('p1', 'ben', 'antidote', 1, id);
  const done = await w.call('POST', 'pay/complete', { paymentId: 'p1', txid: 'tx1' }, ben);
  assert.equal(done.json.cured, null);
  assert.equal(done.json.tonight.me.antidotes, 2);
});

test('wrong price, wrong payer, unknown goods and unconfirmed payments get nothing', async () => {
  const w = world();
  const ben = await w.join('ben');
  w.pay('cheap', 'ben', 'ember', 0.01);
  w.pay('theirs', 'ana', 'ember', 5);
  w.pay('odd', 'ben', 'constructor', 5);
  w.pay('unsent', 'ben', 'ember', 5);
  for (const [id, status] of [['cheap', 400], ['theirs', 403], ['odd', 400]]) {
    assert.equal((await w.call('POST', 'pay/approve', { paymentId: id }, ben)).status, status, id);
    assert.equal((await w.call('POST', 'pay/complete', { paymentId: id, txid: 't' }, ben)).status, status, id);
  }
  assert.equal((await w.call('POST', 'pay/complete', { paymentId: 'unsent', txid: 'fake' }, ben)).status, 402);
  assert.equal((await w.call('POST', 'pay/approve', { paymentId: '../me' }, ben)).status, 400);
  assert.equal((await w.me(ben)).owned.includes('ember'), false);
});

test('a finish is bought once, worn, and only by its owner', async () => {
  const w = world();
  const ben = await w.join('ben');
  assert.equal((await w.call('POST', 'settings', { finish: 'ember' }, ben)).status, 403);
  w.pay('p1', 'ben', 'ember', 5);
  await w.call('POST', 'pay/complete', { paymentId: 'p1', txid: 't' }, ben);
  assert.equal((await w.me(ben)).finish, 'ember');
  w.pay('p2', 'ben', 'ember', 5);
  assert.equal((await w.call('POST', 'pay/approve', { paymentId: 'p2' }, ben)).status, 409);
});

test('an advert pays once a night, and only when Pi says it was watched', async () => {
  const w = world();
  const ben = await w.join('ben');
  assert.equal((await w.call('POST', 'ad', { adId: 'skipped' }, ben)).status, 402);
  assert.equal((await w.call('POST', 'ad', { adId: 'seen' }, ben)).json.tonight.me.antidotes, 2);
  assert.equal((await w.call('POST', 'ad', { adId: 'seen' }, ben)).status, 409);
});

test('a name is shown only after a yes, hiding it hides it everywhere, and forgetting removes you', async () => {
  const w = world();
  const ana = await w.join('ana');
  await w.night(ana, { lives: false });
  const names = async () => {
    const { fallen, board } = (await w.call('GET', 'tonight')).json;
    return [fallen[0].name, board[0].name];
  };
  // private until the player says yes, and private again after a no
  assert.equal((await w.me(ana)).asked, false);
  assert.deepEqual(await names(), ['A pioneer', 'A pioneer']);
  await w.call('POST', 'settings', { hidden: false }, ana);
  assert.equal((await w.me(ana)).asked, true);
  assert.deepEqual(await names(), ['ana', 'ana']);
  await w.call('POST', 'settings', { hidden: true }, ana);
  const seen = (await w.call('GET', 'tonight')).json;
  assert.equal(seen.fallen[0].name, 'A pioneer');
  assert.equal(seen.board[0].name, 'A pioneer');
  await w.call('POST', 'forget', {}, ana);
  const after = (await w.call('GET', 'tonight')).json;
  assert.deepEqual([after.fallen.length, after.board.length], [0, 0]);
  assert.equal(JSON.stringify(after).includes('ana'), false);
});

test('nobody is shown another player\'s Pi id', async () => {
  const w = world();
  await w.night(await w.join('ana'), { lives: false });
  const answer = (await w.call('GET', 'tonight')).json;
  assert.ok(answer.fallen.every((row) => !('uid' in row)) && answer.board.every((row) => !('uid' in row)));
});

const buy = async (w, token, uid, id, product) => {
  w.pay(id, uid, product, PRODUCTS[product].price);
  const yes = await w.call('POST', 'pay/approve', { paymentId: id }, token);
  return yes.status === 200 ? w.call('POST', 'pay/complete', { paymentId: id, txid: `tx-${id}` }, token) : yes;
};

test('guns are bought or earned, and only then carried', async () => {
  const w = world();
  let ana = await w.join('ana');
  assert.deepEqual((await w.me(ana)).guns, ['pistol']);
  assert.equal((await w.call('POST', 'settings', { gun: 'rifle' }, ana)).status, 403);
  assert.equal((await w.call('POST', 'settings', { gun: 'constructor' }, ana)).status, 403);
  assert.equal((await buy(w, ana, 'ana', 'p1', 'rifle')).json.tonight.me.gun, 'rifle');
  assert.equal((await buy(w, ana, 'ana', 'p2', 'rifle')).status, 409);
  for (let i = 0; i < GUNS.revolver.dawns; i++) {
    await w.night(ana);
    w.wait(DAY_MS);
    ana = await w.join('ana');
  }
  assert.deepEqual((await w.me(ana)).guns, ['pistol', 'revolver', 'rifle']);
  assert.equal((await w.call('POST', 'settings', { gun: 'revolver' }, ana)).json.tonight.me.gun, 'revolver');
});

test('a bag gives everything in it once, and is refused when nothing in it is new', async () => {
  const w = world();
  const ana = await w.join('ana');
  const { me } = (await buy(w, ana, 'ana', 'p1', 'porch')).json.tonight;
  assert.deepEqual([me.guns, me.owned, me.antidotes], [['pistol', 'shotgun', 'smg'], ['steel', 'ember'], 3]);
  await w.call('POST', 'pay/complete', { paymentId: 'p1', txid: 'tx-p1' }, ana);
  assert.equal((await w.me(ana)).antidotes, 3);
  assert.equal((await buy(w, ana, 'ana', 'p2', 'porch')).status, 409);
  assert.equal((await buy(w, ana, 'ana', 'p3', 'antidotes5')).json.tonight.me.antidotes, 8);
});

test('every bag is cheaper than its parts, and holds only things on sale', () => {
  for (const [id, p] of Object.entries(PRODUCTS)) {
    for (const thing of keeps(id)) assert.ok(PRODUCTS[thing], thing);
    if (p.kind === 'bag') assert.ok(p.price < apart(id), id);
  }
});

test('the night watch brings one antidote a night, adds up, and ends', async () => {
  const w = world();
  let ana = await w.join('ana');
  const first = (await buy(w, ana, 'ana', 'p1', 'pass')).json.tonight.me;
  assert.deepEqual([first.antidotes, first.watch, first.finish], [2, 30, 'marigold']);
  w.wait(DAY_MS);
  ana = await w.join('ana');
  assert.equal((await w.me(ana)).antidotes, 3);
  assert.equal((await w.me(ana)).antidotes, 3, 'looking twice brings nothing');
  assert.equal((await buy(w, ana, 'ana', 'p2', 'pass')).json.tonight.me.watch, 59);
  w.wait(DAY_MS * 60);
  ana = await w.join('ana');
  const after = await w.me(ana);
  assert.deepEqual([after.watch, after.antidotes], [0, 3]);
});

test('one more night counts once a night, for those still standing', async () => {
  const w = world();
  const ana = await w.join('ana');
  await buy(w, ana, 'ana', 'p1', 'again');
  assert.equal((await w.call('POST', 'again', {}, ana)).status, 409, 'tonight is still to play');
  await w.night(ana);
  assert.equal((await w.call('POST', 'again', {}, ana)).json.tonight.me.counts, true);
  assert.equal((await w.night(ana)).status, 200);
  assert.deepEqual([(await w.me(ana)).nights, (await w.me(ana)).agains], [1, 0], 'one dawn a night');
  await buy(w, ana, 'ana', 'p2', 'again');
  assert.equal((await w.call('POST', 'again', {}, ana)).status, 409);
  const ben = await w.join('ben');
  await w.night(ben);
  assert.equal((await w.call('POST', 'again', {}, ben)).status, 402);
});

test('survivors, faces and frames are bought or earned, and others see them', async () => {
  const w = world();
  const [ana, ben] = [await w.join('ana'), await w.join('ben')];
  let me = await w.me(ana);
  assert.deepEqual([me.who, me.face, me.frame, me.survivors, me.faces, me.frames, me.sheru], ['neighbour', 'face-neighbour', 'frame-plain', ['neighbour'], ['face-neighbour'], ['frame-plain'], false]);
  for (const wish of [{ who: 'fire' }, { who: 'constructor' }, { face: 'face-brute' }, { frame: 'frame-gold' }, { dog: true }]) assert.equal((await w.call('POST', 'settings', wish, ana)).status, 403, JSON.stringify(wish));
  me = (await buy(w, ana, 'ana', 'p1', 'fire')).json.tonight.me;
  assert.deepEqual([me.who, me.face, me.faces], ['fire', 'face-fire', ['face-neighbour', 'face-fire']]);
  me = (await buy(w, ana, 'ana', 'p2', 'frame-ember')).json.tonight.me;
  assert.equal(me.frame, 'frame-ember');
  await w.night(ana, { lives: false });
  const seen = (await w.call('GET', 'tonight', {}, ben)).json;
  assert.deepEqual([seen.fallen[0].who, seen.fallen[0].face, seen.board[0].face, seen.board[0].frame], ['fire', 'face-fire', 'face-fire', 'frame-ember']);
  assert.equal((await w.call('POST', 'settings', { who: 'neighbour' }, ana)).json.tonight.me.who, 'neighbour');
});

test('the dog comes along until he is told to stay, and the whole street is sold once', async () => {
  const w = world();
  const ana = await w.join('ana');
  let me = (await buy(w, ana, 'ana', 'p1', 'street')).json.tonight.me;
  assert.deepEqual([me.dog, me.survivors.length, me.antidotes, me.faces.includes('face-sheru')], [true, 7, 4, true]);
  assert.equal((await w.call('POST', 'settings', { dog: false }, ana)).json.tonight.me.dog, false);
  assert.equal((await buy(w, ana, 'ana', 'p2', 'sheru')).status, 409);
  assert.equal((await buy(w, ana, 'ana', 'p3', 'medic')).status, 409);
  assert.equal((await buy(w, ana, 'ana', 'p4', 'album')).status, 200);
});

test('a player from before there were survivors is a neighbour', async () => {
  const w = world();
  const ana = await w.join('ana');
  for (const part of ['who', 'face', 'frame']) delete w.store.data.players.ana[part];
  const me = await w.me(ana);
  assert.deepEqual([me.who, me.face, me.frame], ['neighbour', 'face-neighbour', 'frame-plain']);
});

test('looks are asked of the database in one go', async () => {
  const { supabaseStore } = await import('../server/store-supabase.js');
  let asked;
  const fetch = async (url) => { asked = decodeURIComponent(url); return { ok: true, text: async () => '[{"uid":"a","who":"fire"}]' }; };
  const store = supabaseStore({ url: 'https://x', key: 'k', fetch });
  assert.deepEqual(await store.players([]), []);
  assert.equal(asked, undefined);
  assert.deepEqual(await store.players(['a', 'b"c']), [{ uid: 'a', who: 'fire', nights: 0, best: 0, owned: [] }]);
  assert.ok(asked.includes('uid=in.("a","b\\"c")') && !asked.includes('paid'), asked);
});

test('the Mainnet game asks for its own tables', async () => {
  const { supabaseStore } = await import('../server/store-supabase.js');
  const seen = [];
  const fetch = async (url, { headers }) => { seen.push([headers['accept-profile'], headers['content-profile']]); return { ok: true, text: async () => '[]' }; };
  await supabaseStore({ url: 'https://x', key: 'k', schema: 'mainnet', fetch }).getPlayer('ana');
  await supabaseStore({ url: 'https://x', key: 'k', fetch }).getPlayer('ana');
  assert.deepEqual(seen, [['mainnet', 'mainnet'], ['public', 'public']]);
});
