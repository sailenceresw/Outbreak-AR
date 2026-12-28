// Everything the game asks of its server, kept apart from any web framework so tests can call it directly.
// The browser is never trusted: who you are comes from Pi, prices come from here, and scores are worked out again.
import {
  ANTIDOTE_EVERY, DOG, FACES, FRAMES, FREE_FINISHES, GUNS, LAST_WORDS, PIECES, PRODUCTS, SURVIVORS, TERMS_VERSION,
  keeps, nextNightAt, nightNumber, scoreOf, whyImpossible,
} from '../public/js/rules.js';
import { createFriends, newCode } from './friends.js';

const SESSION_MS = 12 * 3600e3;
const RUN_MS = 3600e3;
const TOGETHER_MS = 3 * 3600e3, WHOLE_ROUND = 140e3;
const STARTS_PER_NIGHT = 3;

export class Refused extends Error {
  constructor(status, message) {
    super(message);
    this.status = status;
  }
}

export function createApp({ store, pi, secret, now = Date.now, validationKey = '', site = {}, live = null }) {
  if (!secret || secret.length < 16) throw new Error('SESSION_SECRET must be at least 16 characters');
  const tickets = createTickets(secret, now);

  const fresh = (uid, name) => ({
    uid, rev: 0, name, hidden: true, asked: false, streak: 0, best: 0, nights: 0, last: 0,
    night: 0, starts: 0, tries: 0, fallenId: null, savedBy: null,
    antidotes: 1, agains: 0, pass: 0, cured: 0, gun: 'pistol', finish: 'steel', who: 'neighbour', face: 'face-neighbour', frame: 'frame-plain', owned: [], paid: [], ads: [], adNight: 0,
    code: newCode(), friends: [], notify: false, terms: null, pieces: 0, pieceNight: 0,
  });

  // a new night gives everyone one try that counts
  function rollOver(player, night) {
    if (player.night !== night) {
      Object.assign(player, { night, starts: 0, tries: 1, fallenId: null, savedBy: null, againNight: 0 });
      // the night watch brings an antidote for every night its owner turns up
      if ((player.pass || 0) >= night) player.antidotes++;
    }
    if (player.last < night - 1) player.streak = 0;
    return player;
  }

  // read, change and save one player; try again if somebody else saved in between
  async function change(uid, edit) {
    for (let attempt = 0; attempt < 6; attempt++) {
      const player = await store.getPlayer(uid);
      if (!player) throw new Refused(401, 'Sign in again.');
      rollOver(player, nightNumber(now()));
      const answer = await edit(player);
      if (await store.savePlayer(player)) return answer === undefined ? player : answer;
    }
    throw new Refused(409, 'Busy. Try again.');
  }

  // bought, or earned by surviving
  const guns = (player) => Object.keys(GUNS).filter((id) => player.nights >= GUNS[id].dawns || player.owned.includes(id));
  const finishes = (player) => [...Object.keys(FREE_FINISHES).filter((id) => player.best >= FREE_FINISHES[id].streak), ...player.owned.filter((id) => PRODUCTS[id]?.kind === 'finish')];
  const survivors = (player) => Object.keys(SURVIVORS).filter((id) => player.nights >= SURVIVORS[id].dawns || player.owned.includes(id));
  const hasDog = (player) => player.nights >= DOG.dawns || player.owned.includes('sheru');
  const faces = (player) => {
    const known = [...survivors(player), hasDog(player) && 'sheru'];
    return Object.keys(FACES).filter((id) => player.owned.includes(id) || known.includes(FACES[id].of) || player.nights >= FACES[id].dawns);
  };
  const frames = (player) => Object.keys(FRAMES).filter((id) => player.owned.includes(id) || player.best >= FRAMES[id].streak);
  // everything a player can wear or carry: where it is kept, and what they may put there
  const WORN = { finish: finishes, gun: guns, who: survivors, face: faces, frame: frames };
  const has = (player, id) => (id === 'sheru' ? hasDog(player) : Object.values(WORN).some((mine) => mine(player).includes(id)));
  // players from before a thing existed, or who no longer have it, wear the first one
  const worn = (player, slot, plain) => (WORN[slot](player).includes(player[slot]) ? player[slot] : plain);
  const looks = (player) => ({ who: worn(player, 'who', 'neighbour'), face: worn(player, 'face', 'face-neighbour'), frame: worn(player, 'frame', 'frame-plain') });

  const friends = createFriends({ store, pi, now, change, looks, Refused });

  const shownName = (player) => (player.hidden ? 'A pioneer' : player.name);

  // tonight is already counted, they are still standing, and this is the first extra try tonight
  const canPlayAgain = (player) => player.tries < 1 && !player.fallenId && player.againNight !== player.night;

  const publicSelf = (player) => ({
    name: player.name, hidden: player.hidden, asked: Boolean(player.asked), streak: player.streak, best: player.best, nights: player.nights,
    counts: player.tries > 0 && player.starts < STARTS_PER_NIGHT, fallen: Boolean(player.fallenId),
    savedBy: player.savedBy, antidotes: player.antidotes, cured: player.cured, finish: player.finish,
    owned: finishes(player), guns: guns(player), gun: worn(player, 'gun', 'pistol'),
    ...looks(player), survivors: survivors(player), faces: faces(player), frames: frames(player), sheru: hasDog(player), dog: hasDog(player) && !player.dogStays,
    agains: player.agains || 0, again: canPlayAgain(player), watch: Math.max(0, (player.pass || 0) - player.night + 1),
    adReady: player.adNight !== player.night,
    // whoever has paid for anything never sees an advert they did not ask for
    noAds: player.paid.length > 0, notify: Boolean(player.notify), code: player.code || null,
    agreed: player.terms?.version === TERMS_VERSION, pieces: player.pieces || 0, pieceReady: player.pieceNight !== player.night,
  });

  async function tonight(uid) {
    const night = nightNumber(now());
    const [fallen, board, counts] = await Promise.all([store.fallen(night, 40), store.board(night, 20), store.counts(night)]);
    let me = null, known = new Map();
    if (uid) {
      const player = await store.getPlayer(uid);
      if (player) {
        me = { ...publicSelf(rollOver(player, night)), friends: await friends.listFor(player, night) };
        known = new Map(me.friends.filter((one) => one.fallenId).map((one) => [one.fallenId, one.name]));
      }
    }
    const mine = (row) => uid !== null && row.uid === uid;
    // how they look now, asked for in one go; a stranger without a record is a neighbour
    const seen = new Map((await store.players([...new Set([...fallen, ...board].map((row) => row.uid))])).map((player) => [player.uid, looks(player)]));
    const look = (row) => seen.get(row.uid) || { who: 'neighbour', face: 'face-neighbour', frame: 'frame-plain' };
    return {
      night, endsAt: nextNightAt(now()), me, counts, home: site.home || site.url || null,
      // friends first, by the name you know them by
      fallen: [...fallen].sort((a, b) => known.has(b.id) - known.has(a.id)).map((row) => ({ id: row.id, name: known.get(row.id) || row.name, friend: known.has(row.id), hour: row.hour, words: row.words, mine: mine(row), ...look(row) })),
      board: board.map((row) => ({ name: row.name, score: row.score, hour: row.hour, survived: row.survived, mine: mine(row), face: look(row).face, frame: look(row).frame })),
    };
  }

  // An antidote is spent before the cure, and handed back if someone else got there first.
  async function cure(uid, fallenId) {
    const night = nightNumber(now());
    const row = await store.getFallen(String(fallenId));
    if (!row || row.night !== night) throw new Refused(404, 'Dawn came. They are gone.');
    if (row.curedBy) throw new Refused(409, 'Somebody already brought them back.');
    const saver = await change(uid, (player) => {
      if (player.antidotes < 1) throw new Refused(402, 'You have no antidote.');
      player.antidotes--;
    });
    if (!(await store.cureFallen(row.id, uid))) {
      await change(uid, (player) => { player.antidotes++; });
      throw new Refused(409, 'Somebody already brought them back. You keep your antidote.');
    }
    // somebody who has deleted their data since has nothing to get back
    if (await store.getPlayer(row.uid)) await change(row.uid, (player) => {
      if (player.night !== night || player.fallenId !== row.id) return;
      Object.assign(player, { fallenId: null, tries: 1, starts: 0, savedBy: row.uid === uid ? null : shownName(saver) });
    });
    if (row.uid !== uid) {
      await change(uid, (player) => { player.cured++; });
      const back = await store.getPlayer(row.uid);
      if (back) await friends.tell([back], `${back.friends?.includes(uid) ? saver.name : shownName(saver)} brought you back`, 'Tonight is yours again. Hold the door before midnight UTC.', '/');
    }
    return { cured: row.name };
  }

  // Does this Pi payment buy something we sell, from this player, at our price?
  function checkPayment(payment, uid) {
    const product = Object.hasOwn(PRODUCTS, payment.metadata?.product ?? '') ? PRODUCTS[payment.metadata.product] : null;
    if (!product) throw new Refused(400, 'Unknown product.');
    if (payment.user_uid !== uid) throw new Refused(403, 'This payment belongs to someone else.');
    if (payment.direction && payment.direction !== 'user_to_app') throw new Refused(400, 'Wrong direction.');
    if (Number(payment.amount) !== product.price) throw new Refused(400, 'Wrong amount.');
    if (payment.status?.cancelled || payment.status?.user_cancelled) throw new Refused(400, 'This payment was cancelled.');
    return { id: payment.metadata.product, ...product };
  }

  async function approve(uid, paymentId) {
    const payment = await pi.getPayment(paymentId);
    const product = checkPayment(payment, uid);
    const player = await change(uid, () => {});
    // nobody pays for a bag with nothing new in it
    const kept = keeps(product.id);
    if (kept.length && !product.nights && kept.every((id) => has(player, id))) throw new Refused(409, 'You already own this.');
    await store.savePayment({ id: paymentId, uid, product: product.id, amount: product.price, status: 'approved', txid: null });
    if (!payment.status?.developer_approved) await pi.approve(paymentId);
    return { ok: true };
  }

  async function complete(uid, paymentId, txid) {
    let payment = await pi.getPayment(paymentId);
    const product = checkPayment(payment, uid);
    if (!payment.status?.developer_completed) {
      const sent = payment.transaction?.txid || txid;
      if (!sent) throw new Refused(400, 'No transaction yet.');
      payment = await pi.complete(paymentId, sent);
    }
    if (!payment.status?.developer_completed || !payment.status?.transaction_verified) throw new Refused(402, 'Pi has not confirmed this payment.');
    // the payment id is kept with the goods in one save, so a repeated call can't hand them over twice
    const first = await change(uid, (player) => {
      if (player.paid.includes(paymentId)) return false;
      player.paid.push(paymentId);
      for (const id of keeps(product.id)) {
        if (!player.owned.includes(id)) player.owned.push(id);
        // straight into the hand, so the player sees what they bought
        const slot = { gun: 'gun', finish: 'finish', survivor: 'who', face: 'face', frame: 'frame' }[PRODUCTS[id].kind];
        if (slot) player[slot] = id;
        if (slot === 'who') player.face = `face-${id}`;
        if (id === 'sheru') player.dogStays = false;
      }
      player.antidotes += product.antidotes || 0;
      player.agains = (player.agains || 0) + (product.agains || 0);
      if (product.nights) {
        // bought again before it ends, the nights add up; tonight's antidote comes with it
        if ((player.pass || 0) < player.night) { player.pass = player.night - 1; player.antidotes++; }
        player.pass += product.nights;
      }
      return true;
    });
    await store.savePayment({ id: paymentId, uid, product: product.id, amount: product.price, status: 'delivered', txid: payment.transaction?.txid || txid || null });
    let cured = null;
    if (first && product.id === 'antidote' && payment.metadata.target) {
      try {
        cured = (await cure(uid, payment.metadata.target)).cured;
      } catch (error) {
        // too late for this one: the antidote stays in the player's bag
        if (!(error instanceof Refused)) throw error;
      }
    }
    return { ok: true, product: product.id, cured };
  }

  const routes = {
    'GET tonight': ({ uid }) => tonight(uid),

    'POST login': async ({ body }) => {
      const user = await pi.me(String(body.accessToken || ''));
      if (!user?.uid) throw new Refused(401, 'Pi did not recognise this sign-in.');
      const name = String(user.username || 'Pioneer').slice(0, 40);
      if (!(await store.getPlayer(user.uid))) await store.savePlayer(fresh(user.uid, name));
      await change(user.uid, (player) => { player.name = name; player.code ||= newCode(); });
      return { token: await tickets.write({ uid: user.uid }, SESSION_MS), tonight: await tonight(user.uid) };
    },

    'POST run/start': async ({ uid }) => {
      const seed = crypto.getRandomValues(new Uint32Array(1))[0];
      const night = nightNumber(now());
      let counts = false;
      if (uid) {
        counts = await change(uid, (player) => {
          if (player.tries < 1 || player.starts >= STARTS_PER_NIGHT) return false;
          player.starts++;
          return true;
        });
      }
      return { seed, night, counts, run: counts ? await tickets.write({ run: uid, night, begun: now() }, RUN_MS) : null };
    },

    'POST run/finish': async ({ uid, body }) => {
      signedIn(uid);
      const run = await tickets.read(body.run);
      if (!run || run.run !== uid) throw new Refused(400, 'This run has ended.');
      const { night } = run;
      const today = nightNumber(now());
      const wrong = whyImpossible(body.result, night, (now() - run.begun) / 1000);
      if (wrong) throw new Refused(422, `That night does not add up (${wrong}).`);
      const result = body.result;
      const score = scoreOf(result);
      const words = LAST_WORDS[body.words] || LAST_WORDS[0];
      const fallenId = result.survived ? null : crypto.randomUUID();
      const gifts = { antidote: false };
      const player = await change(uid, (p) => {
        // a night begun before midnight still counts for the night it began in
        if (night !== today && night !== today - 1) throw new Refused(410, 'That night is over.');
        if (p.runs?.includes(run.begun)) throw new Refused(409, 'This run is already counted.');
        if (night === today && p.tries < 1) throw new Refused(409, 'Tonight is already counted.');
        p.runs = [...(p.runs || []), run.begun].slice(-6);
        if (night === today) p.tries = 0;
        if (result.survived && p.last < night) {
          p.streak = p.last === night - 1 ? p.streak + 1 : 1;
          p.last = night;
          p.nights++;
          p.best = Math.max(p.best, p.streak);
          gifts.antidote = p.streak % ANTIDOTE_EVERY === 0;
          if (gifts.antidote) p.antidotes++;
        }
        if (!result.survived && night === today) p.fallenId = fallenId;
      });
      await store.saveRun({ uid, night, name: shownName(player), score, hour: result.hour, survived: result.survived });
      if (fallenId && night === today) {
        await store.addFallen({ id: fallenId, night, uid, name: shownName(player), hour: result.hour, words, curedBy: null });
        await friends.fell(player, result.hour);
      }
      gifts.friend = await friends.thank(player);
      return { score, gifts, tonight: await tonight(uid) };
    },

    // a night kept in the bag: tonight can be counted once more, and the best run stands
    'POST again': async ({ uid }) => {
      await change(signedIn(uid), (player) => {
        if (!canPlayAgain(player)) throw new Refused(409, 'Not tonight.');
        if (!player.agains) throw new Refused(402, 'You have no extra night.');
        Object.assign(player, { agains: player.agains - 1, againNight: player.night, tries: 1, starts: 0 });
      });
      return { tonight: await tonight(uid) };
    },

    'POST cure': async ({ uid, body }) => ({ ...(await cure(signedIn(uid), body.id)), tonight: await tonight(uid) }),
    'POST pay/approve': ({ uid, body }) => approve(signedIn(uid), idOf(body.paymentId)),
    'POST pay/complete': async ({ uid, body }) => ({
      ...(await complete(signedIn(uid), idOf(body.paymentId), body.txid ? idOf(body.txid) : null)),
      tonight: await tonight(uid),
    }),

    // one antidote a night for watching an advert, once Pi's ad network says it was really watched
    'POST ad': async ({ uid, body }) => {
      signedIn(uid);
      const adId = idOf(body.adId);
      const ad = await pi.adStatus(adId);
      if (ad?.mediator_ack_status !== 'granted') throw new Refused(402, 'Pi has not confirmed the advert.');
      await change(uid, (player) => {
        if (player.ads.includes(adId) || player.adNight === player.night) throw new Refused(409, 'One a night.');
        player.ads = [...player.ads, adId].slice(-30);
        player.adNight = player.night;
        player.antidotes++;
      });
      return { tonight: await tonight(uid) };
    },

    'POST friend/look': async ({ uid, body }) => friends.look(signedIn(uid) && body.code),
    'POST friend/join': async ({ uid, body }) => ({ ...(await friends.join(signedIn(uid), body.code)), tonight: await tonight(uid) }),
    'POST friend/leave': async ({ uid, body }) => {
      await friends.leave(signedIn(uid), body.code);
      return { tonight: await tonight(uid) };
    },
    // read and accepted by the player, never for them; the day is kept with the version
    'POST terms': async ({ uid, body }) => {
      signedIn(uid);
      if (body.version !== TERMS_VERSION || body.adult !== true || body.accept !== true) throw new Refused(400, 'Please read the terms and tick both lines.');
      await change(uid, (player) => { player.terms = { version: TERMS_VERSION, at: new Date(now()).toISOString() }; });
      return { tonight: await tonight(uid) };
    },

    // a place on a shared street: with anyone, or on a friend's street by their code
    'POST online/join': async ({ uid, body }) => {
      const player = await change(signedIn(uid), () => {});
      if (player.terms?.version !== TERMS_VERSION) throw new Refused(403, 'Please accept the terms first.');
      if (!live) throw new Refused(503, 'Online play is not switched on yet.');
      const { code } = body, night = player.night;
      if (code && code !== player.code && !(await friends.listFor(player, night)).some((one) => one.code === code)) throw new Refused(403, 'You are not on that street.');
      return {
        live, only: Boolean(code), night, name: shownName(player), ...looks(player),
        // nobody can guess the name of a street, so nobody can listen to it without signing in
        room: await tickets.name(code ? `street ${code} ${night}` : `open ${night}`),
        visit: await tickets.write({ visit: uid, night, begun: now() }, TOGETHER_MS),
      };
    },
    'POST online/done': async ({ uid, body }) => {
      signedIn(uid);
      const visit = await tickets.read(body.visit);
      if (!visit || visit.visit !== uid) throw new Refused(400, 'This visit has ended.');
      if (now() - visit.begun < WHOLE_ROUND) throw new Refused(422, 'That was not a whole round.');
      // for being there, whoever won: there is nothing to win and nothing to lose
      const got = await change(uid, (player) => {
        if (player.pieceNight === player.night) return {};
        player.pieceNight = player.night;
        player.pieces = (player.pieces || 0) + 1;
        if (player.pieces < PIECES) return { piece: true };
        player.pieces = 0;
        player.antidotes++;
        return { piece: true, antidote: true };
      });
      return { ...got, tonight: await tonight(uid) };
    },
    // called once a day by the host. It decides by itself whether anybody is due
    'GET remind': () => friends.remind(),

    'POST settings': async ({ uid, body }) => {
      const player = await change(signedIn(uid), (p) => {
        // nobody's Pi name is shown to other players until they have said yes
        if (typeof body.hidden === 'boolean') Object.assign(p, { hidden: body.hidden, asked: true });
        for (const slot in WORN) {
          if (body[slot] === undefined) continue;
          if (!WORN[slot](p).includes(body[slot])) throw new Refused(403, 'You do not own this.');
          p[slot] = body[slot];
        }
        if (typeof body.notify === 'boolean') p.notify = body.notify;
        if (typeof body.dog === 'boolean') {
          if (!hasDog(p)) throw new Refused(403, 'He is not yours yet.');
          p.dogStays = !body.dog;
        }
      });
      if (typeof body.hidden === 'boolean') await store.rename(uid, shownName(player));
      return { tonight: await tonight(uid) };
    },

    'POST forget': async ({ uid }) => {
      await store.forget(signedIn(uid));
      return { ok: true };
    },
  };

  const signedIn = (uid) => {
    if (!uid) throw new Refused(401, 'Sign in with Pi first.');
    return uid;
  };
  // ids go into web addresses, so only plain ones pass
  const idOf = (value) => {
    if (typeof value !== 'string' || !/^[\w-]{1,128}$/.test(value)) throw new Refused(400, 'Bad id.');
    return value;
  };

  return async function handle({ method, path, body, token }) {
    try {
      if (path === 'validation-key.txt') return { status: validationKey ? 200 : 404, text: validationKey };
      if (path === 'pinet/meta') return { status: 200, json: preview(site) };
      const route = Object.hasOwn(routes, `${method} ${path}`) ? routes[`${method} ${path}`] : null;
      if (!route) return { status: 404, json: { error: 'Nothing here.' } };
      const session = token ? await tickets.read(token) : null;
      if (token && !session?.uid) throw new Refused(401, 'Sign in again.');
      return { status: 200, json: await route({ uid: session?.uid || null, body: body && typeof body === 'object' ? body : {} }) };
    } catch (error) {
      if (error instanceof Refused) return { status: error.status, json: { error: error.message } };
      console.error(error);
      return { status: 502, json: { error: 'Something broke on our side. Try again.' } };
    }
  };
}

// what PiNet shows when somebody shares the game
export const preview = ({ url = '', name = 'Outbreak: Three Knocks' }) => {
  const title = name;
  const description = 'A zombie survival story. Hold your door until dawn, walk the street, and decide who to let in. The living knock three times.';
  const images = url ? [{ url: `${url}/img/share.jpg`, width: 1200, height: 630, alt: name }] : [];
  return {
    title, description, keywords: ['game', 'zombie', 'survival', 'story', 'horror'], creator: '#7 CO', category: 'games',
    openGraph: { type: 'website', title, description, siteName: name, images },
    twitter: { card: 'summary_large_image', title, description, images: images.map((image) => image.url) },
    icons: url ? `${url}/img/icon-192.png` : null,
  };
};

// Signed notes the browser carries but can't change: who is signed in, and when a run began.
function createTickets(secret, now) {
  const text = new TextEncoder();
  const key = crypto.subtle.importKey('raw', text.encode(secret), { name: 'HMAC', hash: 'SHA-256' }, false, ['sign', 'verify']);
  const pack = (bytes) => btoa(String.fromCharCode(...new Uint8Array(bytes))).replaceAll('+', '-').replaceAll('/', '_').replaceAll('=', '');
  const unpack = (value) => Uint8Array.from(atob(value.replaceAll('-', '+').replaceAll('_', '/')), (c) => c.charCodeAt(0));
  return {
    // a name only this server can work out
    async name(what) { return pack(await crypto.subtle.sign('HMAC', await key, text.encode(`name ${what}`))).slice(0, 24); },
    async write(data, life) {
      const body = pack(text.encode(JSON.stringify({ ...data, until: now() + life })));
      return `${body}.${pack(await crypto.subtle.sign('HMAC', await key, text.encode(body)))}`;
    },
    async read(ticket) {
      try {
        const [body, mark] = String(ticket).split('.');
        if (!(await crypto.subtle.verify('HMAC', await key, unpack(mark), text.encode(body)))) return null;
        const data = JSON.parse(new TextDecoder().decode(unpack(body)));
        return data.until > now() ? data : null;
      } catch {
        return null;
      }
    },
  };
}
