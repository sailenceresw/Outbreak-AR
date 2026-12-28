// A preview that runs anywhere: the real game and the real server code inside the page, a pretend Pi, and made-up
// players. Built by preview/build.js. It is never part of the live site, so nobody can pay with pretend Pi there.
import { createApp } from '../server/app.js';
import { memoryStore } from '../server/store-memory.js';
import { FACES, FRAMES, LAST_WORDS, SURVIVORS, dice, nightNumber } from '../public/js/rules.js';

const KEY = 'knocks.preview';
let saved;
try { saved = JSON.parse(localStorage.getItem(KEY)) || undefined; } catch { /* starts empty */ }
const store = memoryStore(saved);
const keep = () => { try { localStorage.setItem(KEY, JSON.stringify(store.data)); } catch { /* not kept */ } };

const NAMES = ['maya_np', 'kofi88', 'linh.t', 'rosa_v', 'dayo', 'Pradeep21', 'minji_k', 'tomasz', 'amara_o', 'yusuf.d', 'bea', 'hoang_q', 'sunita_r', 'jairo', 'elif77', 'nneka'];
function people() {
  const night = nightNumber(Date.now());
  if (Object.values(store.data.runs).some((run) => run.night === night)) return;
  const roll = dice(night + 5);
  NAMES.forEach((name, i) => {
    const survived = i % 3 === 0, hour = survived ? 5 : 1 + Math.floor(roll() * 4), uid = `sample-${i}`;
    store.data.runs[`${night}/${uid}`] = { uid, night, name, hour, survived, score: hour * 190 + Math.floor(roll() * 260) + (survived ? 380 : 0) };
    const looks = Object.keys(SURVIVORS), who = looks[(i * 3) % looks.length], face = i % 3 ? `face-${who}` : Object.keys(FACES)[(i * 5) % 18], frame = Object.keys(FRAMES)[i % 5];
    store.data.players[uid] = { uid, rev: 1, name, nights: 0, best: 0, who, face, frame, owned: [who, face, frame], code: `SAMPLE${String(i).padStart(2, '0')}`, friends: ['you'], night, last: survived ? night : 0, streak: survived ? 1 + (i % 5) : 0, fallenId: survived || i % 4 === 1 ? null : `${night}-${i}` };
    if (!survived) store.data.fallen[`${night}-${i}`] = { id: `${night}-${i}`, night, uid, name, hour, words: roll.pick(LAST_WORDS), curedBy: i % 4 === 1 ? 'sample-0' : null };
  });
}

const payments = {};
const pi = {
  me: async () => ({ uid: 'you', username: 'you' }),
  getPayment: async (id) => structuredClone(payments[id]),
  approve: async (id) => { payments[id].status.developer_approved = true; },
  complete: async (id, txid) => {
    payments[id].transaction = { txid };
    Object.assign(payments[id].status, { transaction_verified: true, developer_completed: true });
    return structuredClone(payments[id]);
  },
  adStatus: async () => null,
  notify: async (list) => console.info('Pi would now show:', list.map((one) => `${one.title}. ${one.body}`)),
};
const handle = createApp({ store, pi, secret: 'preview-only-not-a-secret', live: { url: 'nearby', key: '' } });
window.outbreakCall = async (method, path, body, token) => {
  people();
  const answer = await handle({ method, path, body, token });
  keep();
  return structuredClone(answer);
};
window.outbreakNote = 'Preview. The names are made up and no Pi moves.';

window.Pi = {
  init: async () => {},
  authenticate: async () => ({ accessToken: 'preview', user: { uid: 'you', username: 'you' } }),
  nativeFeaturesList: async () => [],
  createPayment({ amount, memo, metadata }, callbacks) {
    const id = crypto.randomUUID();
    payments[id] = { identifier: id, user_uid: 'you', amount, memo, metadata, direction: 'user_to_app', status: {}, transaction: null };
    const box = document.createElement('div');
    box.style.cssText = 'position:fixed;inset:0;display:grid;place-items:end center;background:#000b;z-index:9;padding:22px';
    box.innerHTML = '<div style="max-width:440px;width:100%;display:grid;gap:11px;background:#1d1512;padding:22px"><h2></h2><p style="margin:0">In Pi Browser, Pi\'s own payment screen opens here. This is a stand-in and nothing is charged.</p><button class="slab">Pretend to pay</button><button class="slab dim">Cancel</button></div>';
    box.querySelector('h2').textContent = `${memo}, ${amount} π`;
    const [pay, cancel] = box.querySelectorAll('button');
    cancel.onclick = () => { box.remove(); callbacks.onCancel(id); };
    pay.onclick = async () => {
      pay.disabled = true;
      await callbacks.onReadyForServerApproval(id);
      await callbacks.onReadyForServerCompletion(id, `preview-${id}`);
      box.remove();
    };
    document.body.append(box);
  },
};
