// The rules of a street shared by several players: the living against the dead. No pictures and no network in here,
// so the tests can play whole rounds. Everybody answers for themselves; one player, the host, also moves the ones
// nobody plays, keeps the clock and lays out what can be picked up. If the host leaves, somebody else takes over.
export const SEATS = 4, ROUND = 150, REST = 9, BITE = 34, HITS = 3, RISE = 4;
const SILENT = 5, TALK = 0.25, QUIET = 1.2, ABOUT = 3;
const between = (a, b) => Math.hypot(a.x - b.x, a.z - b.z);
const turned = (a) => Math.atan2(Math.sin(a), Math.cos(a));
const tidy = (n) => Math.round(n * 100) / 100;
const number = (n, low, high) => (Number.isFinite(n) ? Math.max(low, Math.min(high, n)) : 0);
const words = (text, long) => String(text ?? '').replace(/[^\p{L}\p{N} ._'-]/gu, '').slice(0, long);

// how many the computer plays, so that nobody hunts or hides alone
export function company(living, dead) {
  const hunted = dead >= living;
  return { living: Math.max(0, (hunted ? 4 : 2) - living), dead: Math.max(0, (hunted ? 2 : 4) - dead) };
}

// me: { id, name, who, face, frame, side }; place: { arrive, loot, home, free(p), slide(p), clear(a, b), edge }
export function createArena({ me: mine, place, send, random = Math.random, on = {} }) {
  let clock = 0, host = null, heard = 0, spoke = -9, told = -9, still = '', lone = 0;
  const peers = new Map();
  const me = { ...mine, x: 0, z: 0, f: 0, p: 0, s: mine.side, hp: 100, down: 0, n: 0, r: 0 };
  const state = { n: 0, left: 0, phase: 'wait', won: null, bots: [], crates: [], next: 1 };
  const pick = (list) => list[Math.floor(random() * list.length)];
  const hosting = () => host === me.id;
  const alive = (one) => !one.down;

  const others = () => [...peers.values(), ...state.bots];
  const everyone = () => [me, ...others()];
  const count = (side) => everyone().filter((one) => one.s === side).length;

  // where somebody gets up: the living near the houses, the dead at the edges, away from the living
  function start(one) {
    const from = one.s === 'h' ? place.home : place.arrive, foes = everyone().filter((o) => o !== one && o.s !== one.s && o.hp > 0);
    const far = [...from].sort(() => random() - 0.5).sort((a, b) => Math.min(20, ...foes.map((o) => between(o, b))) - Math.min(20, ...foes.map((o) => between(o, a))));
    const at = far[Math.floor(random() * Math.min(3, far.length))];
    Object.assign(one, { r: 0, x: at.x + random() - 0.5, z: at.z + random() - 0.5, f: random() * 6, p: 0, hp: one.s === 'h' ? 100 : HITS, down: 0 });
    place.slide(one);
  }

  // ---------- the host's part ----------
  function begin() {
    const people = [me, ...peers.values()], wants = (side) => people.filter((one) => (one.side || one.s) === side).length;
    const extra = company(wants('h'), wants('z'));
    state.bots = [];
    for (const [side, many] of [['h', extra.living], ['z', extra.dead]]) for (let i = 0; i < many; i++) {
      const bot = { id: `b${state.next++}`, bot: true, n: 0, s: side, look: Math.floor(random() * 90), goal: null, bored: 0, bite: 0 };
      state.bots.push(bot);
      start(bot);
    }
    state.crates = [...place.loot].sort(() => random() - 0.5).slice(0, 4).map(({ x, z }) => ({ id: state.next++, x, z }));
    Object.assign(state, { n: state.n + 1, left: ROUND, phase: 'play', won: null });
    fresh();
  }
  // a new round, for whoever hears of it
  function fresh() {
    me.s = me.side;
    start(me);
    spoke = told = -9;
    on.round?.(state.n);
  }
  function finish(won) {
    Object.assign(state, { phase: 'rest', left: REST, won });
    on.over?.(won);
  }
  function direct(step) {
    state.left -= step;
    if (state.phase !== 'play') return void (state.left <= 0 && begin());
    if (!count('h')) return finish('z');
    if (state.left <= 0) return finish('h');
    for (const bot of state.bots) (bot.s === 'h' ? flee : hunt)(bot, step);
  }
  function walk(bot, to, speed, step) {
    const turn = turned(Math.atan2(to.x - bot.x, to.z - bot.z) - bot.f);
    bot.f = turned(bot.f + turn * Math.min(1, step * 4));
    const pace = speed * step * Math.max(0.15, 1 - Math.abs(turn) * 0.5);
    bot.x += Math.sin(bot.f) * pace;
    bot.z += Math.cos(bot.f) * pace;
    place.slide(bot);
    bot.p = speed;
  }
  const nearest = (bot, side) => everyone().filter((one) => one.s === side && one !== bot && !one.r && alive(one) && one.hp > 0).map((one) => [between(one, bot), one]).sort((a, b) => a[0] - b[0])[0] || [99, null];
  function stroll(bot, speed, step) {
    if (!bot.goal || between(bot, bot.goal) < 0.8 || clock > bot.bored) {
      bot.goal = pick([...place.loot, ...place.home]);
      bot.bored = clock + 9;
    }
    walk(bot, bot.goal, speed, step);
  }
  function flee(bot, step) {
    const [away, foe] = nearest(bot, 'z');
    if (away > 6.5 || !place.clear(bot, foe)) return stroll(bot, 1.1, step);
    // away from it, but round whatever is in the way
    const back = Math.atan2(bot.x - foe.x, bot.z - foe.z);
    let best = null;
    for (const off of [0, 0.7, -0.7, 1.4, -1.4]) {
      const to = { x: bot.x + Math.sin(back + off) * 2.5, z: bot.z + Math.cos(back + off) * 2.5 };
      if (place.free(to) && place.clear(bot, to)) { best = to; break; }
    }
    walk(bot, best || pick(place.loot), 2.1, step);
  }
  function hunt(bot, step) {
    if (bot.down) {
      if (clock > bot.down) start(bot);
      return;
    }
    const [away, prey] = nearest(bot, 'h');
    bot.bite = Math.max(0, bot.bite - step);
    if (away > 13 || !place.clear(bot, prey)) return stroll(bot, 0.8, step);
    if (away > 1.1) return walk(bot, prey, 1.5, step);
    bot.p = 0;
    if (bot.bite) return;
    bot.bite = 1.7;
    bot.n++;
    strike(prey, BITE * 0.6, bot.id);
  }

  // ---------- being hurt ----------
  // whoever is hit works it out for themselves; the host does so for the ones nobody plays
  function strike(one, amount, from) {
    if (one === me) return suffer(amount, from);
    if (!one.bot) return send({ t: 'hit', to: one.id, d: tidy(amount), i: from });
    if (hosting()) return wound(one, amount, from);
    return send({ t: 'hit', to: one.id, d: tidy(amount), i: from });
  }
  function wound(bot, amount, from) {
    if (bot.down || bot.hp <= 0) return;
    bot.hp -= amount;
    if (bot.hp > 0) return;
    if (bot.s === 'h') {
      leave(bot);
      Object.assign(bot, { s: 'z', hp: HITS, down: clock + 1.6, risen: true });
      if (from === me.id) on.scored?.('turned');
      else if (peers.has(from)) send({ t: 'won', to: from, k: 'turned' });
    } else {
      bot.down = clock + RISE;
      if (from === me.id) on.scored?.('down');
      else if (peers.has(from)) send({ t: 'won', to: from, k: 'down' });
    }
  }
  function suffer(amount, from) {
    if (state.phase !== 'play' || me.down || me.hp <= 0) return;
    me.hp -= amount;
    on.hurt?.(amount, from);
    if (me.hp > 0) return;
    if (me.s === 'h') {
      leave(me);
      me.s = 'z';
      me.hp = HITS;
      on.turned?.();
    } else {
      me.down = clock + RISE;
      on.fell?.();
    }
    if (from !== me.id && peers.has(from)) send({ t: 'won', to: from, k: me.s === 'z' && !me.down ? 'turned' : 'down' });
    spoke = -9;
  }
  // what somebody carried stays where they fell, for anybody living
  function leave(one) {
    // in a house, it lies at the door
    const { x, z } = one.r ? place.door(one.r) : one;
    if (hosting()) state.crates.push({ id: state.next++, x: tidy(x), z: tidy(z), dropped: true });
    else send({ t: 'drop', x: tidy(x), z: tidy(z), i: me.id });
  }

  // ---------- talking ----------
  // n counts shots or bites, so the others see and hear them without a note for each
  const pack = (one) => [one.id, one.s, tidy(one.x), tidy(one.z), tidy(one.f), tidy(one.p), tidy(one.hp), one.down ? 1 : 0, one.n % 1000, one.r || 0];
  function unpack(list) {
    const [id, s, x, z, f, p, hp, down, n, r] = list;
    return { id: words(id, 24), s: s === 'z' ? 'z' : 'h', x: number(x, -30, 30), z: number(z, -30, 15), f: number(f, -7, 7), p: number(p, 0, 4), hp: number(hp, 0, 100), down: down ? clock + 99 : 0, n: number(n, 0, 999), r: Math.floor(number(r, 0, 20)) };
  }
  function speak() {
    const now = JSON.stringify(pack(me)), idle = now === still && !hosting();
    if (clock - spoke < (idle ? QUIET : TALK)) return;
    spoke = clock;
    still = now;
    const note = { t: 'm', m: pack(me) };
    if (clock - told > ABOUT) {
      told = clock;
      note.a = [me.name, me.who, me.face, me.frame, me.side];
    }
    if (hosting()) note.h = { n: state.n, l: tidy(state.left), p: state.phase, w: state.won, b: state.bots.map((bot) => [...pack(bot), bot.look]), c: state.crates.map((c) => [c.id, c.x, c.z, c.dropped ? 1 : 0]) };
    send(note);
  }
  function hear(note) {
    if (!note || typeof note !== 'object') return;
    if (note.t === 'm' && Array.isArray(note.m)) return news(note);
    if (note.t === 'bye') return void leaves(words(note.i, 24));
    if (note.t === 'hit') {
      const from = everyone().find((one) => one.id === note.i), amount = number(note.d, 0, 40);
      if (!from || !amount) return;
      if (note.to === me.id) return from.s !== me.s && (from.r || 0) === me.r && between(from, me) < 32 ? suffer(amount, from.id) : undefined;
      const bot = hosting() && state.bots.find((one) => one.id === note.to);
      if (bot && bot.s !== from.s) wound(bot, amount, from.id);
      return;
    }
    if (note.t === 'won' && note.to === me.id) return void on.scored?.(note.k === 'turned' ? 'turned' : 'down');
    if (!hosting()) return;
    if (note.t === 'take') state.crates = state.crates.filter((c) => c.id !== note.c);
    if (note.t === 'drop' && peers.has(note.i) && state.crates.length < 12) state.crates.push({ id: state.next++, x: number(note.x, -30, 30), z: number(note.z, -30, 15), dropped: true });
  }
  function news(note) {
    const now = unpack(note.m);
    if (!now.id || now.id === me.id) return;
    // more than the street holds: the first ones stay
    if (!peers.has(now.id) && peers.size >= SEATS + 1) return;
    const one = peers.get(now.id) || { name: 'A pioneer', who: 'neighbour', face: 'face-neighbour', frame: 'frame-plain' };
    Object.assign(one, now, { seen: clock });
    if (Array.isArray(note.a)) Object.assign(one, { name: words(note.a[0], 20) || 'A pioneer', who: words(note.a[1], 16), face: words(note.a[2], 24), frame: words(note.a[3], 24), side: note.a[4] === 'z' ? 'z' : 'h' });
    peers.set(now.id, one);
    if (note.h && typeof note.h === 'object') follow(now.id, note.h);
  }
  function follow(id, h) {
    // two hosts at once: the lower name stays one
    if (hosting() && id > me.id) return;
    host = id;
    heard = clock;
    const was = state.n, before = state.phase, old = new Map(state.bots.map((bot) => [bot.id, bot]));
    Object.assign(state, { n: number(h.n, 0, 1e6), left: number(h.l, -5, ROUND), phase: h.p === 'rest' ? 'rest' : 'play', won: h.w === 'z' ? 'z' : h.w === 'h' ? 'h' : null });
    state.bots = (Array.isArray(h.b) ? h.b : []).slice(0, 8).filter(Array.isArray).map((list) => ({ goal: null, bored: 0, bite: 0, ...old.get(list[0]), ...unpack(list), bot: true, look: number(list[10], 0, 99) }));
    state.crates = (Array.isArray(h.c) ? h.c : []).slice(0, 14).filter(Array.isArray).map(([cid, x, z, dropped]) => ({ id: number(cid, 0, 1e9), x: number(x, -30, 30), z: number(z, -30, 15), dropped: Boolean(dropped) }));
    state.next = Math.max(state.next, ...state.crates.map((c) => c.id + 1), ...state.bots.map((bot) => Number(bot.id.slice(1)) + 1 || 1));
    if (state.n !== was) fresh();
    else if (state.phase === 'rest' && before === 'play') on.over?.(state.won);
  }
  function leaves(id) {
    if (!peers.delete(id)) return;
    if (host === id) heard = -99;
  }

  return {
    me, state, others, everyone, hear, count,
    get hosting() { return hosting(); },
    get peers() { return peers.size; },
    get clock() { return clock; },
    // you shot or bit somebody. power: how much of three hits it was worth, or of a hundred for the living
    strike(id, amount) {
      const one = others().find((o) => o.id === id);
      if (one && one.s !== me.s && !one.down && state.phase === 'play' && me.hp > 0 && !me.down) strike(one, amount, me.id);
    },
    take(id) {
      const crate = state.crates.find((c) => c.id === id);
      if (!crate || me.s !== 'h') return null;
      state.crates = state.crates.filter((c) => c !== crate);
      if (!hosting()) send({ t: 'take', c: id });
      return crate;
    },
    tick(step) {
      clock += step;
      for (const [id, one] of peers) if (clock - one.seen > SILENT) leaves(id);
      // nobody keeps the clock: after a moment of listening, the first in line does
      if (!hosting() && clock - heard > (host ? 1.5 : 0) + 1.6) {
        lone += step;
        if ([...peers.keys()].every((id) => me.id < id) || lone > 3) {
          host = me.id;
          lone = 0;
          if (state.phase === 'wait') begin();
        }
      } else lone = 0;
      if (hosting()) direct(step);
      if (me.down && clock > me.down) {
        start(me);
        on.rose?.();
      }
      if (state.phase !== 'wait') speak();
    },
    // the phone was asleep: somebody else may keep the clock by now, so listen before doing it again
    woke() {
      host = null;
      heard = clock;
    },
    bye() { send({ t: 'bye', i: me.id }); },
  };
}
