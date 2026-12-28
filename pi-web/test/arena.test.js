import assert from 'node:assert/strict';
import test from 'node:test';
import { HITS, REST, ROUND, SEATS, company, createArena } from '../public/js/arena.js';
import { realtime } from '../public/js/wire.js';
import { ARRIVE, LOOT, clear, isFree, slide } from '../public/js/town.js';
import { dice } from '../public/js/rules.js';

const place = { arrive: ARRIVE, loot: LOOT, home: [{ x: 0, z: -4.6 }, { x: 3, z: -6 }, { x: -3, z: -6 }], free: (p) => isFree(p, 0.3), slide: (p) => slide(p, 0.3), clear, door: () => ({ x: 1, z: -18 }) };

// several phones on one street, with every note delivered at once
function street(seed = 5) {
  const phones = [], roll = dice(seed);
  const s = {
    phones,
    join(id, side) {
      const seen = { rounds: 0, over: [], scored: [], turned: 0, fell: 0, rose: 0 };
      const phone = createArena({
        me: { id, name: id, who: 'neighbour', side }, place, random: () => roll(),
        send: (note) => { const text = JSON.stringify(note); for (const other of phones) if (other !== phone && !other.gone) other.hear(JSON.parse(text)); },
        on: { round: () => seen.rounds++, over: (won) => seen.over.push(won), scored: (what) => seen.scored.push(what), turned: () => seen.turned++, fell: () => seen.fell++, rose: () => seen.rose++ },
      });
      phone.seen = seen;
      phones.push(phone);
      return phone;
    },
    run(seconds, each = () => {}) { for (let t = 0; t < seconds; t += 0.1) { for (const p of phones) if (!p.gone) p.tick(0.1); each(); } },
  };
  return s;
}

test('nobody hunts or hides alone', () => {
  assert.deepEqual(company(1, 0), { living: 1, dead: 4 });
  assert.deepEqual(company(0, 1), { living: 4, dead: 1 });
  assert.deepEqual(company(2, 2), { living: 2, dead: 0 });
});

test('one player gets a whole street, and the round ends', () => {
  const s = street(), ana = s.join('ana', 'h');
  s.run(4);
  assert.ok(ana.hosting);
  assert.equal(ana.state.phase, 'play');
  assert.equal(ana.everyone().length, 6);
  s.run(ROUND + REST + 4);
  assert.equal(ana.seen.over.length, 1);
  assert.equal(ana.seen.rounds, 2);
});

test('two phones see the same street, with one host', () => {
  const s = street(), ana = s.join('ana', 'h');
  s.run(4);
  const ben = s.join('ben', 'z');
  s.run(4);
  assert.deepEqual([ana.hosting, ben.hosting], [true, false]);
  assert.deepEqual(ben.state.bots.map((b) => b.id), ana.state.bots.map((b) => b.id));
  assert.equal(ben.others().find((o) => o.id === 'ana').name, 'ana');
  assert.ok(Math.abs(ben.state.left - ana.state.left) < 0.6);
  assert.deepEqual([ben.me.s, ben.seen.rounds], ['z', 1]);
});

test('the living turn when bitten enough, drop what they had, and the biter scores', () => {
  const s = street(), ana = s.join('ana', 'h');
  s.run(4);
  const ben = s.join('ben', 'z');
  s.run(1);
  const crates = ana.state.crates.length;
  for (let i = 0; i < 4 && ana.me.s === 'h'; i++) ben.strike('ana', 34);
  s.run(1);
  assert.deepEqual([ana.me.s, ana.seen.turned], ['z', 1]);
  assert.equal(ana.state.crates.length, crates + 1);
  assert.ok(ben.seen.scored.includes('turned'));
});

test('the dead fall after three hits and get up again', () => {
  const s = street(), ana = s.join('ana', 'h');
  s.run(4);
  const ben = s.join('ben', 'z');
  s.run(1);
  ana.strike('ben', HITS);
  assert.equal(ben.seen.fell, 1);
  assert.ok(ana.seen.scored.includes('down'));
  ana.strike('ben', HITS);
  assert.equal(ben.seen.fell, 1, 'not while it is down');
  s.run(5);
  assert.equal(ben.seen.rose, 1);
});

test('friends cannot hurt each other, and forged notes do nothing', () => {
  const s = street(), ana = s.join('ana', 'h'), bo = s.join('bo', 'h');
  s.run(5);
  const before = bo.me.hp;
  bo.hear({ t: 'hit', to: 'bo', d: 40, i: 'ana' });
  bo.hear({ t: 'hit', to: 'bo', d: 40, i: 'nobody' });
  assert.equal(bo.me.hp, before);
  for (const rubbish of [null, 7, {}, { t: 'm' }, { t: 'm', m: [] }, { t: 'm', m: ['x', 'h', NaN, 'q'], h: { b: 'no', c: [1] }, a: ['<b>x</b>'] }]) bo.hear(rubbish);
  assert.ok(bo.others().every((o) => Number.isFinite(o.x) && !/[<>]/.test(o.name || '')));
  void ana;
});

test('behind a door nobody outside can reach you', () => {
  const s = street(), ana = s.join('ana', 'h');
  s.run(4);
  const ben = s.join('ben', 'z');
  s.run(1);
  ana.me.r = 2;
  s.run(1);
  const { hp } = ana.me;
  ben.strike('ana', 34);
  s.run(12);
  assert.equal(ana.me.hp, hp);
  ben.me.r = 2;
  s.run(1);
  ben.strike('ana', 34);
  assert.equal(ana.me.hp, hp - 34);
});

test('when the host leaves, the next one carries the round on', () => {
  const s = street(), ana = s.join('ana', 'h');
  s.run(4);
  const ben = s.join('ben', 'z');
  s.run(10);
  const { n, left } = ben.state;
  ana.bye();
  ana.gone = true;
  s.run(8);
  assert.ok(ben.hosting);
  assert.equal(ben.state.n, n);
  assert.ok(ben.state.left < left);
  assert.equal(ben.peers, 0);
});

test('a crate goes to whoever takes it first', () => {
  const s = street(), ana = s.join('ana', 'h');
  s.run(4);
  const bo = s.join('bo', 'h');
  s.run(2);
  const { id } = bo.state.crates[0];
  assert.ok(bo.take(id));
  assert.equal(ana.take(id), null);
});

test('it stays small: a full street sends few notes', () => {
  const s = street();
  let notes = 0;
  for (const id of ['a', 'b', 'c', 'd'].slice(0, SEATS)) { const p = s.join(id, id < 'c' ? 'h' : 'z'), hear = p.hear; void hear; }
  s.run(5);
  const first = s.phones[0], was = first.hear;
  s.phones[0].hear = (note) => { notes++; was(note); };
  s.run(10, () => { for (const p of s.phones) p.me.x += 0.02; });
  assert.ok(notes / 10 < 14, `${notes / 10} a second`);
});

test('the wire joins a room, passes notes on and comes back after a break', async () => {
  const made = [], heard = [], states = [];
  class Socket {
    constructor(url) { this.url = url; this.readyState = 1; this.sent = []; made.push(this); setTimeout(() => this.onopen()); }
    send(text) { this.sent.push(JSON.parse(text)); }
    close() { this.readyState = 3; this.onclose?.(); }
  }
  const wire = realtime({ url: 'https://x.supabase.co', key: 'k', room: 'r', hear: (n) => heard.push(n), state: (s) => states.push(s), Socket });
  await new Promise((r) => setTimeout(r, 5));
  const [one] = made;
  assert.equal(one.url, 'wss://x.supabase.co/realtime/v1/websocket?apikey=k&vsn=1.0.0');
  assert.deepEqual([one.sent[0].topic, one.sent[0].event], ['realtime:r', 'phx_join']);
  wire.send({ a: 1 });
  assert.equal(one.sent.length, 1, 'nothing before it is in');
  one.onmessage({ data: JSON.stringify({ topic: 'realtime:r', event: 'phx_reply', payload: { status: 'ok' }, ref: '1' }) });
  wire.send({ a: 1 });
  assert.deepEqual(one.sent[1].payload, { type: 'broadcast', event: 'n', payload: { a: 1 } });
  one.onmessage({ data: JSON.stringify({ topic: 'realtime:r', event: 'broadcast', payload: { type: 'broadcast', event: 'n', payload: { b: 2 } } }) });
  assert.deepEqual(heard, [{ b: 2 }]);
  one.close();
  await new Promise((r) => setTimeout(r, 700));
  assert.equal(made.length, 2);
  wire.close();
  assert.deepEqual(states, ['open', 'again']);
});
