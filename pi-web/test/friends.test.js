import assert from 'node:assert/strict';
import test from 'node:test';
import { world } from './world.js';
import { cleanCode, inviteLink, readLink } from '../public/js/links.js';
import { piPlatform } from '../server/pi-platform.js';
import { DAY_MS } from '../public/js/rules.js';

async function pair() {
  const w = world();
  const [ana, ben] = [await w.join('ana'), await w.join('ben')];
  const code = (await w.me(ana)).code;
  return { w, ana, ben, code };
}
const post = (w, path, body, token) => w.call('POST', path, body, token);

test('an address opens a screen or carries an invitation', () => {
  assert.deepEqual(readLink('https://x.pinet.com/with/abcd2345'), { code: 'ABCD2345' });
  assert.deepEqual(readLink('https://x.pinet.com/?with=ABCD-2345'), { code: 'ABCD2345' });
  assert.deepEqual(readLink('https://x.pinet.com/fallen'), { screen: 'fallen' });
  assert.deepEqual(readLink('https://x.pinet.com/anything'), {});
  assert.equal(cleanCode('short'), null);
  assert.deepEqual(readLink(inviteLink('https://x.pinet.com', 'ABCD2345')), { code: 'ABCD2345' });
});

test('an invitation joins two players, and both see each other', async () => {
  const { w, ana, ben, code } = await pair();
  assert.equal((await post(w, 'friend/look', { code }, ben)).json.name, 'ana');
  assert.equal((await post(w, 'friend/join', { code }, ben)).json.joined, 'ana');
  assert.deepEqual((await w.me(ana)).friends.map((f) => [f.name, f.state]), [['ben', 'waiting']]);
  assert.deepEqual((await w.me(ben)).friends.map((f) => f.name), ['ana']);
  await post(w, 'friend/join', { code }, ben);
  assert.equal((await w.me(ana)).friends.length, 1, 'joining twice changes nothing');
  assert.equal((await post(w, 'friend/join', { code }, ana)).status, 400, 'nobody is their own friend');
  assert.equal((await post(w, 'friend/look', { code }, null)).status, 401, 'names are for signed-in players');
});

test('either side can end it for both', async () => {
  const { w, ana, ben, code } = await pair();
  await post(w, 'friend/join', { code }, ben);
  await post(w, 'friend/leave', { code }, ben);
  assert.equal((await w.me(ana)).friends.length, 0);
  assert.equal((await w.me(ben)).friends.length, 0);
});

test('a newcomer’s first counted night gives both an antidote, once', async () => {
  const { w, ana, ben, code } = await pair();
  await post(w, 'friend/join', { code }, ben);
  const { json } = await w.night(ben, { lives: false });
  assert.equal(json.gifts.friend, true);
  assert.deepEqual([(await w.me(ana)).antidotes, (await w.me(ben)).antidotes], [2, 2]);
  w.wait(DAY_MS);
  assert.equal((await w.night(await w.join('ben'))).json.gifts.friend, false);
});

test('somebody who already plays is a friend but not a newcomer', async () => {
  const { w, ana, ben, code } = await pair();
  await w.night(ben);
  await post(w, 'friend/join', { code }, ben);
  w.wait(DAY_MS);
  await w.night(await w.join('ben'));
  assert.equal((await w.me(await w.join('ana'))).antidotes, 1);
  void ana;
});

test('a friend’s fall is told only to those who asked, and shown first under their own name', async () => {
  const { w, ana, ben, code } = await pair();
  await post(w, 'friend/join', { code }, ben);
  await w.night(ben, { lives: false });
  assert.equal(w.pi.told.length, 0);
  w.wait(DAY_MS);
  const [ana2, ben2] = [await w.join('ana'), await w.join('ben')];
  await post(w, 'settings', { notify: true }, ana2);
  await w.night(ben2, { lives: false });
  assert.deepEqual(w.pi.told.map((n) => [n.user_uid, n.title, n.subroute]), [['ana', 'ben fell at 1 AM', '/fallen']]);
  const { fallen, me } = (await w.call('GET', 'tonight', {}, ana2)).json;
  assert.deepEqual([fallen[0].name, fallen[0].friend], ['ben', true]);
  assert.equal((await w.call('GET', 'tonight')).json.fallen[0].name, 'A pioneer', 'strangers do not see it');
  await post(w, 'settings', { notify: true }, ben2);
  await post(w, 'cure', { id: me.friends[0].fallenId }, ana2);
  assert.equal(w.pi.told.at(-1).title, 'ana brought you back');
  void ana;
});

test('a message that fails never costs anybody their night', async () => {
  const { w, ana, ben, code } = await pair();
  await post(w, 'friend/join', { code }, ben);
  await post(w, 'settings', { notify: true }, ana);
  w.pi.broken = true;
  assert.equal((await w.night(ben, { lives: false })).status, 200);
});

test('one reminder a day, late, and only with a streak to lose', async () => {
  const w = world();
  const ana = await w.join('ana');
  await w.join('ben');
  await post(w, 'settings', { notify: true }, ana);
  await w.night(ana);
  w.wait(DAY_MS - 200000);
  await w.call('GET', 'remind');
  assert.equal(w.pi.told.length, 0, 'the night is young');
  w.wait(18 * 3600e3);
  await w.call('GET', 'remind');
  await w.call('GET', 'remind');
  assert.deepEqual(w.pi.told.map((n) => n.user_uid), ['ana']);
});

test('buying anything ends the adverts between nights', async () => {
  const w = world();
  const ana = await w.join('ana');
  assert.equal((await w.me(ana)).noAds, false);
  w.pay('p1', 'ana', 'antidote', 1);
  await post(w, 'pay/approve', { paymentId: 'p1' }, ana);
  await post(w, 'pay/complete', { paymentId: 'p1', txid: 't1' }, ana);
  assert.equal((await w.me(ana)).noAds, true);
});

test('Pi gets its messages the way its documentation asks, 256 at a time', async () => {
  const sent = [];
  const pi = piPlatform({ apiKey: 'k', fetch: async (url, options) => { sent.push([url, options.headers.authorization, JSON.parse(options.body).notifications.length]); return { ok: true, status: 201, json: async () => ({}) }; } });
  await pi.notify(Array.from({ length: 300 }, () => ({ user_uid: 'u', title: 't', body: 'b', subroute: '/' })));
  assert.deepEqual(sent, [['https://api.minepi.com/v2/in_app_notifications/notify', 'Key k', 256], ['https://api.minepi.com/v2/in_app_notifications/notify', 'Key k', 44]]);
});
