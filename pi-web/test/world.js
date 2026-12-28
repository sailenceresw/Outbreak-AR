// Shared by the server tests.
import { createApp } from '../server/app.js';
import { memoryStore } from '../server/store-memory.js';
import { NIGHT_ONE, buildNight } from '../public/js/rules.js';

// a small world: a clock we can move, and a Pi that remembers payments
export function world() {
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
    told: [],
    async notify(list) { if (pi.broken) throw new Error('down'); pi.told.push(...list); },
    async adStatus(id) { return { mediator_ack_status: id === 'seen' ? 'granted' : null }; },
  };
  const handle = createApp({ store, pi, secret: 'a-test-secret-of-some-length', live: { url: 'https://x.supabase.co', key: 'public' }, now: () => time });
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
